# RabbitMQ Messages

How Client.Web and Admin.Web talk to each other. Both apps must follow this document exactly. The C# classes in `Shared.Contracts` (UNI-10) are written from it.

**Related:** UNI-56 / [DEC-001](decisions-log.md) (order statuses), UNI-10 (contracts), UNI-54/55 (ERDs)

## Overview

| Message | Sent by | Received by | When |
|---|---|---|---|
| `OrderPlaced` | Client | Admin | Customer places an order |
| `PaymentCompleted` | Client | Admin | An online payment succeeds |
| `OrderCancelled` | Client | Admin | Customer cancels an order that is still `Placed` |
| `DishRated` | Client | Admin | Customer rates a dish from a delivered order |
| `OrderStatusChanged` | Admin | Client | Staff change an order's status |
| `MenuItemUpdated` | Admin | Client | Staff create, edit or delete a menu item |

## Exchange, routing keys and queues (UNI-11)

All messages go through **one durable topic exchange: `food.events`**. The publisher sends each message to the exchange with its routing key. The exchange copies it into every queue bound to that key. Why topic: see [DEC-002](decisions-log.md).

| Message | Direction | Routing key | Queue (durable) | Error queue (UNI-17) | Consumed by |
|---|---|---|---|---|---|
| `OrderPlaced` | Client → Admin | `order.placed` | `admin.order-placed` | `admin.order-placed.error` | Admin |
| `PaymentCompleted` | Client → Admin | `payment.completed` | `admin.payment-completed` | `admin.payment-completed.error` | Admin |
| `OrderCancelled` | Client → Admin | `order.cancelled` | `admin.order-cancelled` | `admin.order-cancelled.error` | Admin |
| `DishRated` | Client → Admin | `dish.rated` | `admin.dish-rated` | `admin.dish-rated.error` | Admin |
| `OrderStatusChanged` | Admin → Client | `order.status.changed` | `client.order-status-changed` | `client.order-status-changed.error` | Client |
| `MenuItemUpdated` | Admin → Client | `menu.item.updated` | `client.menu-item-updated` | `client.menu-item-updated.error` | Client |

- **Naming:** routing keys are `<subject>.<event>` with dots (dots are what topic wildcards split on). Queues are `<receiving app>.<message>`, so the prefix shows who reads it.
- **In code:** never type these names by hand. Use `RoutingKeys` and `QueueNames` in `Shared.Contracts/Messaging`, and `RabbitMqTopology.Bindings` in `Shared.Messaging`. `RabbitMqTopology.RoutingKeyFor(typeof(OrderPlaced))` gives the key for a message.
- **Setup:** both apps call `builder.Services.AddRabbitMq(...)`, which runs `RabbitMqTopology.DeclareAsync` at startup. It creates the dead-letter exchange `food.dlx` with the 6 `.error` queues, then the exchange, the 6 queues and their bindings. Declaring something that already exists with the same settings does nothing, so it is safe to run every time and in both apps. If RabbitMQ is not reachable yet, it retries `RabbitMq:RetryCount` times (2s, 4s, 8s) before the app stops.
- **Durable** exchange and queues survive a RabbitMQ restart. Messages also survive when they are published as persistent (UNI-12).
- **Dead letters:** every main queue has a dead-letter exchange and its own `.error` queue. See [Dead-letter queues](#dead-letter-queues-uni-17) below.
- **Check it:** http://localhost:15672 → **Exchanges** → `food.events` → **Bindings**.

## Rules for every message

### Base class: `MessageBase`

Every message inherits these three fields.

| Field | Type | Rule |
|---|---|---|
| `messageId` | Guid | A new Guid for **every** message, even when the same thing is sent again. The receiver uses it to skip duplicates. |
| `createdAt` | DateTime (UTC) | When the message was created. |
| `correlationId` | Guid? | The `OrderId` for all order messages. `null` for `MenuItemUpdated`. For `DishRated` it is the `OrderId` of the rated order. |

### JSON rules

- **Serializer:** `System.Text.Json` only.
- **Property names:** camelCase (`orderId`, not `OrderId`).
- **Enums:** written as strings, exactly as named in C# (`"Delivery"`, `"OutForDelivery"`), never as numbers.
- **Dates:** ISO 8601 in **UTC**, ending in `Z` (`"2026-11-18T12:30:00Z"`).
- **Money:** JSON number, C# `decimal`, 2 decimal places (`12.50`).
- **Ids:** Guid strings.
- **Empty values:** written as `null`, not left out. Empty lists are written as `[]`.
- **One shared options object:** `Shared.Contracts` has a `JsonOptions` class with these settings. Both apps use it for sending and receiving, and never create their own `JsonSerializerOptions`.

### Message type

The message type goes in RabbitMQ's **`BasicProperties.Type`** field, set to the class name (`"OrderPlaced"`, `"OrderStatusChanged"`, ...). The consumer reads `Type` first, then deserializes the body into that class. The JSON body itself has no type field.

Other `BasicProperties`:

| Property | Value |
|---|---|
| `Type` | Message class name |
| `MessageId` | Same as `messageId` in the body |
| `CorrelationId` | Same as `correlationId` in the body (empty when `null`) |
| `ContentType` | `application/json` |
| `Persistent` | `true`, so messages survive a RabbitMQ restart |

A message with an unknown `Type`, or a body that can't be deserialized, is logged and rejected (not requeued), so it can't block the queue.

### Shared enums

From `Shared.Contracts.Enums` (UNI-56): `OrderStatus`, `PaymentStatus`, `DeliveryType`, `PaymentMethod`.

One new enum is needed for UNI-10: **`MenuItemAction`**, with the values `Created`, `Updated` and `Deleted`.

## Idempotent consumers (UNI-18)

RabbitMQ delivers a message **at least once**, so the same message can arrive twice: the app crashes after saving but before the ack, or the outbox sends a row again (DEC-004). Handling a message a second time must change nothing.

### What happens to every message

`RabbitMqConsumerBase` does this for every message, inside the DI scope it creates for that message:

1. Reads `messageId` from the body. It is the same value as `BasicProperties.MessageId`; the body is used because the outbox row and the `ProcessedMessages` row are keyed on it. A body without `messageId` gets a new random one when it is read, so it can never be recognised as a duplicate: always send it.
2. **If `ProcessedMessages` already has this `MessageId`:** logs `Duplicate skipped` (Information), acks and stops. `HandleAsync` is not called.
3. Otherwise it adds a `ProcessedMessage` row (`MessageId`, `Type`, `ProcessedAt`) to the scoped `DbContext` **without saving**, then calls `HandleAsync`.
4. The handler's normal `SaveChangesAsync` saves its change **and** the `ProcessedMessage` row in one transaction: both or neither. If the save fails, no row exists and the message can be tried again.
5. If the handler returns without saving (unknown order, an older status), the row is not saved either, so a later copy or a retry is handled normally.
6. Acks.

A handler must therefore save once, with the scoped `DbContext`, and never ack or catch the save error itself.

**Code:** the interface `IProcessedMessageStore` is in `Shared.Messaging` (no EF Core there). `ProcessedMessageStore<TContext, TProcessedMessage>` in `Shared.Persistence/ProcessedMessages/` implements it with EF Core, and each app registers it next to the outbox with `builder.Services.AddProcessedMessages<AdminDbContext, ProcessedMessage>()`. Each app keeps its own `ProcessedMessage` entity, which implements `IProcessedMessage`, so the tables and migrations did not change. `MessageId` alone is the key because each message type has exactly one consumer per app.

### Two copies at the same moment

Two copies can both pass step 2 before either has saved. Then PostgreSQL decides: the second save waits for the first, and when the first commits, the second fails with a unique violation (`23505`).

- **Clash on `PK_ProcessedMessages`:** `IsDuplicate` recognises it, so the consumer logs `Duplicate skipped` and acks. Only a `DbUpdateException` whose inner `PostgresException` has SqlState `23505` **on the `ProcessedMessages` primary key** counts. Any other unique violation, for example `Ratings (OrderId, MenuItemId)`, is a real error.
- **Clash on a business row first:** EF Core inserts `Orders` before `ProcessedMessages`, so a second `OrderPlaced` fails on `PK_Orders`, and a second `OrderStatusChanged` fails the `xmin` check (`DbUpdateConcurrencyException`). These are not treated as duplicates: the message fails and is retried (UNI-16), and the retry's step 2 finds the `MessageId` and acks it.

Either way the data is saved exactly once. The integration tests hold the first copy's transaction open to make both cases happen on purpose.

### What happens when a consumer fails (UNI-16)

Consumers use **manual acknowledgements** (`autoAck: false`). RabbitMQ keeps every message until the consumer acks it, and the consumer acks only **after the database save succeeded**. If the app crashes or stops in the middle, the message was never acked, so RabbitMQ gives it out again: nothing is lost.

When handling throws, `RabbitMqConsumerBase` retries it:

1. Up to `RabbitMq:ConsumerRetryCount` attempts in total (default **5**). The first wait is `RabbitMq:ConsumerRetryDelay` (default **200 ms**) and each wait after it is twice as long: 200, 400, 800 and 1600 ms, about 3 seconds in all. That gives a delayed `OrderPlaced` time to arrive before a `PaymentCompleted` or `DishRated` gives up. The startup `RabbitMq:RetryCount` is a different setting, for connecting.
2. **Every attempt is a fresh start in a new DI scope**: a new `DbContext`, and the duplicate check of step 2 above runs again. That covers the two usual causes: the order isn't there yet (`PaymentCompleted`, `OrderCancelled` or `DishRated` arriving before `OrderPlaced`), and an `xmin` clash (`DbUpdateConcurrencyException`) where the next attempt sees the new data.
3. Each failed attempt logs `Retry {Attempt}/{Max} for {MessageType} {MessageId}: {Error}` (Warning).
4. If the last attempt fails too, it logs `Failed …` (Error), saves a `Failed` row in `MessageLogs` (UNI-19), and **nacks with `requeue: false`**, so the message doesn't loop forever. RabbitMQ then moves it to its `.error` queue (see [Dead-letter queues](#dead-letter-queues-uni-17)).
5. A message that can never work is **not retried**: a body that isn't valid JSON for the message type is nacked straight away.
6. If the app stops during a retry, the message is nacked **with** `requeue: true`, so it goes back to the queue for the next start.

A consumer never catches an exception just to log it and ack: that would delete a message that was never processed.

### Dead-letter queues (UNI-17)

A message that fails every retry is not lost and does not block its queue: it moves to **its own error queue**, `<queue>.error`, for example `admin.order-placed` → `admin.order-placed.error`. Failed messages are therefore grouped by type (DEC-002).

How it is wired (`RabbitMqTopology.DeclareAsync`, at startup in both apps):

1. A **direct**, durable exchange **`food.dlx`** (`RabbitMq:DeadLetterExchangeName`).
2. For every main queue, a durable **`<queue>.error`** queue, bound to `food.dlx` with the **main queue's name** as routing key.
3. Every main queue is declared with two arguments: `x-dead-letter-exchange = food.dlx` and `x-dead-letter-routing-key = <its own name>`.

How a message gets there:

```
admin.order-placed ──consumer: 5 attempts fail──► nack(requeue: false)
        │
        └─ RabbitMQ (x-dead-letter-exchange) ──► food.dlx ──routing key "admin.order-placed"──► admin.order-placed.error
```

RabbitMQ does the move itself, so no code publishes to the error queue. It also adds an **`x-death` header** with the original queue (`queue`), the reason (`rejected`), the exchange and routing key it came from, how many times (`count`) and when (`time`). The message body and its other properties (`MessageId`, `Type`, ...) stay the same, and a `Failed` row is in `MessageLogs` (UNI-19).

**See it:** http://localhost:15672 → **Queues and Streams** → `admin.order-placed.error` → **Get messages**. The `x-death` header is under *Properties → headers*.

Messages stay in an error queue until someone looks at them; nothing retries them automatically. Requeueing them from a page is UNI-101.

**After pulling this change, reset RabbitMQ once.** A queue's arguments can't be changed once it exists: the apps would stop at startup with `PRECONDITION_FAILED`. Remove only RabbitMQ's data, not the databases:

```bash
docker compose rm -sf rabbitmq
docker volume rm foodordering_rabbitmq-data
docker compose up -d
```

### Business keys

`ProcessedMessages` catches the same message twice. A business key also catches the same fact sent in two different messages (a new `MessageId`), because the `ProcessedMessages` table is not the business data:

| Message | Business key |
|---|---|
| `OrderPlaced` | Admin does nothing if the `OrderId` already exists |
| `OrderStatusChanged` | Client ignores a change that is not newer than `Order.LastStatusChangedAt` (DEC-001) |
| `PaymentCompleted` | Admin does nothing if the order already has a `Payment` row (UNI-41) |
| `OrderCancelled` | Admin does nothing if the order is already `Cancelled` (UNI-41) |
| `DishRated` | `ratingId` is the primary key of Admin's `Ratings`, and Admin does nothing if that `ratingId` or that (`orderId`, `menuItemId`) is already saved (UNI-41) |
| `MenuItemUpdated` | Client ignores a message that is not newer than `MenuItem.SourceUpdatedAt` |

Every new consumer adds its own business key.

**Check it:** publish an `OrderPlaced` from the Management UI, then publish the exact same JSON again. Admin still has one order and logs `Duplicate skipped`.

---

## 1. `OrderPlaced` (Client → Admin)

Sent once when the customer confirms an order. Admin creates its own copy of the order from it, so it has to contain **everything** the restaurant needs to see.

| Field | Type | Required | Notes |
|---|---|---|---|
| `orderId` | Guid | yes | Created by Client. Used by every later message about this order. |
| `orderNumber` | string | yes | Short number for people, e.g. `"FO-1042"`. Created by Client. |
| `customerId` | Guid | yes | Id in the Client database. |
| `customerName` | string | yes | |
| `customerPhone` | string | yes | So staff or the driver can call. |
| `deliveryType` | DeliveryType | yes | `Delivery` or `Pickup` |
| `address` | string? | only for `Delivery` | `null` for `Pickup` |
| `notes` | string? | no | e.g. "no onions", "ring twice" |
| `paymentMethod` | PaymentMethod | yes | `Online` or `Cash` |
| `items` | list | yes, at least 1 | See below |
| `total` | decimal | yes | Sum of all items with extras |
| `placedAt` | DateTime (UTC) | yes | |

Each item in `items`:

| Field | Type | Notes |
|---|---|---|
| `menuItemId` | Guid | Id from `MenuItemUpdated` |
| `name` | string | Name **at the time of ordering**, in case the menu changes later |
| `unitPrice` | decimal | Price **at the time of ordering**, without extras |
| `quantity` | int | 1 or more |
| `extras` | list of `{ name, price }` | Can be `[]` |

```json
{
  "messageId": "6f1c2b8e-3d4a-4f7b-9c1e-2a5d8e7f9b10",
  "createdAt": "2026-11-18T12:30:00Z",
  "correlationId": "a3e1c9d2-7b4f-4c8a-9e2d-1f6b5a4c3d21",
  "orderId": "a3e1c9d2-7b4f-4c8a-9e2d-1f6b5a4c3d21",
  "orderNumber": "FO-1042",
  "customerId": "c7d8e9f0-1a2b-4c3d-8e4f-5a6b7c8d9e01",
  "customerName": "Sara Haddad",
  "customerPhone": "+961 70 123 456",
  "deliveryType": "Delivery",
  "address": "Hamra Street, Building 12, 3rd floor, Beirut",
  "notes": "Please ring twice",
  "paymentMethod": "Online",
  "items": [
    {
      "menuItemId": "11111111-2222-4333-8444-555555555555",
      "name": "Chicken Burger",
      "unitPrice": 9.50,
      "quantity": 2,
      "extras": [
        { "name": "Extra cheese", "price": 1.00 },
        { "name": "Bacon", "price": 1.50 }
      ]
    },
    {
      "menuItemId": "66666666-7777-4888-9999-000000000000",
      "name": "Fries",
      "unitPrice": 3.00,
      "quantity": 1,
      "extras": []
    }
  ],
  "total": 27.00,
  "placedAt": "2026-11-18T12:30:00Z"
}
```

`total` = (9.50 + 1.00 + 1.50) × 2 + 3.00 × 1 = **27.00**

**Can Admin do its job?** ✅ It can show the order with all items and extras, call the customer, know where to deliver, and know how the order is paid. Admin sets the starting payment status itself: `Cash` → `CashOnDelivery`, `Online` → `Unpaid` until `PaymentCompleted` arrives.

---

## 2. `PaymentCompleted` (Client → Admin)

Sent when an online payment succeeds. Not sent for cash orders: Admin marks cash orders `Paid` itself on delivery (DEC-001).

| Field | Type | Required | Notes |
|---|---|---|---|
| `orderId` | Guid | yes | |
| `paymentId` | Guid | yes | Id of the payment in the Client database |
| `amount` | decimal | yes | Should equal the order `total` |
| `method` | PaymentMethod | yes | Always `Online` for now |
| `paidAt` | DateTime (UTC) | yes | |

```json
{
  "messageId": "0b9a8c7d-6e5f-4a3b-8c2d-1e0f9a8b7c6d",
  "createdAt": "2026-11-18T12:30:20Z",
  "correlationId": "a3e1c9d2-7b4f-4c8a-9e2d-1f6b5a4c3d21",
  "orderId": "a3e1c9d2-7b4f-4c8a-9e2d-1f6b5a4c3d21",
  "paymentId": "d4c3b2a1-9f8e-4d7c-8b6a-5f4e3d2c1b0a",
  "amount": 27.00,
  "method": "Online",
  "paidAt": "2026-11-18T12:30:18Z"
}
```

**Can Admin do its job?** ✅ It sets the order's payment status to `Paid`, so staff know they can accept it. If `amount` is different from the order total, Admin logs a warning.

**Order of arrival:** `PaymentCompleted` can arrive before `OrderPlaced`. Admin's consumer then throws `OrderNotReceivedException`, so the message is not acked and is retried (DEC-002), and applied once the order exists. The Client's outbox sends `OrderPlaced` first, so this is rare.

**How Admin applies it (UNI-41):** `PaymentCompletedConsumer` → `PaymentService` → `PaymentRepository`. It adds a `Payment` row with `paymentId` as its Id and sets `Order.PaymentStatus = Paid` in one save, also for an order that is already `Cancelled` or `Rejected` (it then needs a refund, DEC-001). An order that already has a payment is left as it is.

---

## 3. `OrderCancelled` (Client → Admin)

Sent when the customer cancels. Allowed only while the order is `Placed` (DEC-001).

| Field | Type | Required | Notes |
|---|---|---|---|
| `orderId` | Guid | yes | |
| `reason` | string? | no | The Client sends "Cancelled by customer" (UNI-69). Kept nullable so a reason typed by the customer can be added later. |
| `cancelledAt` | DateTime (UTC) | yes | |

```json
{
  "messageId": "9e8d7c6b-5a4f-4e3d-9c2b-1a0f9e8d7c6b",
  "createdAt": "2026-11-18T12:32:05Z",
  "correlationId": "a3e1c9d2-7b4f-4c8a-9e2d-1f6b5a4c3d21",
  "orderId": "a3e1c9d2-7b4f-4c8a-9e2d-1f6b5a4c3d21",
  "reason": "Ordered by mistake",
  "cancelledAt": "2026-11-18T12:32:05Z"
}
```

**Can Admin do its job?** ✅ If the order is still `Placed`, Admin sets `Cancelled`. If it is already `Accepted` or later, Admin follows the race rule in DEC-001: ignore, log, and send `OrderStatusChanged` with the current status.

**How Admin applies it (UNI-41):** `OrderCancelledConsumer` → `OrderCancellationService` → `OrderRepository`.

- Order not there yet: throws `OrderNotReceivedException`, so the message is retried (DEC-002).
- `Placed`: sets `Cancelled` and adds an `OrderStatusHistory` row (`ChangedAt = cancelledAt`, `Note = reason`, `ChangedByUserId = null`).
- `Cancelled`: nothing changes.
- Any other status (`Accepted` or later, or `Rejected`): the cancel is ignored and logged as a warning, and an `OrderStatusChanged` with the current status is added to the outbox in the same save. It carries the order's `EstimatedDeliveryTime`, the `ChangedAt` of the latest history row for that status, and for `Rejected` the rejection reason. The Client applies it over its own `Cancelled`.
- When the order is `Placed` and staff accept or reject it between the read and the save, the save fails on the `xmin` check (`DbUpdateConcurrencyException`). The message fails and is retried, and the retry sees the new status and refuses the cancel.
- A refused cancel doesn't change the order, so `xmin` doesn't apply there. If staff move the order on at that moment, the outbox row may carry the status from just before. The Client still ends up right, because it also gets the staff's own newer `OrderStatusChanged`.

---

## 4. `DishRated` (Client → Admin)

Sent when the customer rates a dish from one of their delivered orders.

| Field | Type | Required | Notes |
|---|---|---|---|
| `ratingId` | Guid | yes | Id in the Client database. Admin saves the rating with the same Id as the primary key of `Ratings`, so a second copy can't create a second rating (see [Idempotent consumers](#idempotent-consumers-uni-18)). |
| `orderId` | Guid | yes | The order the dish came from |
| `menuItemId` | Guid | yes | The rated dish |
| `customerName` | string | yes | Shown next to the review in Admin |
| `stars` | int | yes | 1 to 5 |
| `comment` | string? | no | |
| `ratedAt` | DateTime (UTC) | yes | |

```json
{
  "messageId": "5c4b3a29-1807-4f6e-8d5c-4b3a29180706",
  "createdAt": "2026-11-18T14:10:00Z",
  "correlationId": "a3e1c9d2-7b4f-4c8a-9e2d-1f6b5a4c3d21",
  "ratingId": "e1f2a3b4-c5d6-4e7f-8a9b-0c1d2e3f4a5b",
  "orderId": "a3e1c9d2-7b4f-4c8a-9e2d-1f6b5a4c3d21",
  "menuItemId": "11111111-2222-4333-8444-555555555555",
  "customerName": "Sara Haddad",
  "stars": 5,
  "comment": "Best burger in town!",
  "ratedAt": "2026-11-18T14:10:00Z"
}
```

**Can Admin do its job?** ✅ It can show the review under the dish and work out the dish's average rating. `menuItemId` matches Admin's own menu, so no dish name is needed.

**How Admin applies it (UNI-41):** `DishRatedConsumer` → `RatingService` → `RatingRepository`. It saves a `Rating` row with `ratingId` as its Id and `ratedAt` in `Rating.RatedAt`. A rating for an order Admin doesn't have yet throws `OrderNotReceivedException` and is retried (DEC-002). A rating whose `ratingId` is already saved, or a second rating for the same dish of the same order, is logged and ignored. The average is worked out from the `Ratings` rows when it is shown; it is not stored.

---

## 5. `OrderStatusChanged` (Admin → Client)

Sent every time staff change an order's status, and again when Admin ignores a late cancel (DEC-001 race rule).

| Field | Type | Required | Notes |
|---|---|---|---|
| `orderId` | Guid | yes | |
| `newStatus` | OrderStatus | yes | |
| `estimatedDeliveryTime` | DateTime? (UTC) | only for `Accepted` | When the order should arrive (Delivery) or be ready (Pickup). A time, not a number of minutes. |
| `reason` | string? | only for `Rejected` | Shown to the customer. Also used for the note when a late cancel is refused. |
| `changedAt` | DateTime (UTC) | yes | |

Accepted:

```json
{
  "messageId": "7a6b5c4d-3e2f-4a1b-9c8d-7e6f5a4b3c2d",
  "createdAt": "2026-11-18T12:31:40Z",
  "correlationId": "a3e1c9d2-7b4f-4c8a-9e2d-1f6b5a4c3d21",
  "orderId": "a3e1c9d2-7b4f-4c8a-9e2d-1f6b5a4c3d21",
  "newStatus": "Accepted",
  "estimatedDeliveryTime": "2026-11-18T13:15:00Z",
  "reason": null,
  "changedAt": "2026-11-18T12:31:40Z"
}
```

Rejected:

```json
{
  "messageId": "2d3c4b5a-6f7e-4d8c-9b0a-1f2e3d4c5b6a",
  "createdAt": "2026-11-18T12:31:40Z",
  "correlationId": "a3e1c9d2-7b4f-4c8a-9e2d-1f6b5a4c3d21",
  "orderId": "a3e1c9d2-7b4f-4c8a-9e2d-1f6b5a4c3d21",
  "newStatus": "Rejected",
  "estimatedDeliveryTime": null,
  "reason": "Sorry, we are out of chicken today.",
  "changedAt": "2026-11-18T12:31:40Z"
}
```

**Can Client do its job?** ✅ It updates the order the customer sees, shows the ETA after Accepted and the reason after Rejected, and turns off the Cancel button once the status is not `Placed`. Client can also work out payment for cash orders: `Delivered` means paid.

After Client saves the change, it pushes the SignalR event `OrderStatusUpdated(orderId, newStatus, estimatedTime)` on `/hubs/orders` to the order's owner only (UNI-71). `estimatedTime` is the order's saved ETA, so it keeps the earlier ETA when this message has none. Nothing is pushed for an unknown order or a message that is not newer than the last change. The exact payload is in the "Real-time (SignalR)" section of `CLAUDE.md`.

---

## 6. `MenuItemUpdated` (Admin → Client)

Sent when staff create, edit or delete a menu item. Client keeps its own copy of the menu from these messages, so `Created` and `Updated` always carry the **full** item, not only the fields that changed.

| Field | Type | Required | Notes |
|---|---|---|---|
| `action` | MenuItemAction | yes | `Created`, `Updated` or `Deleted` |
| `menuItemId` | Guid | yes | Id in the Admin database |
| `name` | string? | not for `Deleted` | |
| `description` | string? | no | |
| `price` | decimal? | not for `Deleted` | |
| `photoUrl` | string? | no | Full URL Client can load directly |
| `isVegetarian` | bool | yes | |
| `isAvailable` | bool | yes | `false` = shown as "sold out", cannot be ordered |
| `category` | `{ id, name, sortOrder }`? | not for `Deleted` | Client creates the category if it doesn't have it yet, and updates its name and `sortOrder` if they changed. `sortOrder` (int) is the position of the category on the menu, lowest first. |
| `extras` | list of `{ id, name, price }` | yes | The **full** list. It replaces Client's list, matched by `id`: an extra with a known `id` is updated, a new `id` is added, and an extra missing from the list is deleted. `[]` if none. An extra keeps the same `id` for as long as it exists in Admin. |
| `updatedAt` | DateTime (UTC) | yes | Client ignores a message whose `updatedAt` is not newer than the one it already has for this item (an equal time is the same update again). Compared to the microsecond, the precision PostgreSQL stores. |

Created / Updated:

```json
{
  "messageId": "3f4e5d6c-7b8a-4c9d-8e0f-1a2b3c4d5e6f",
  "createdAt": "2026-11-18T09:00:00Z",
  "correlationId": null,
  "action": "Updated",
  "menuItemId": "11111111-2222-4333-8444-555555555555",
  "name": "Chicken Burger",
  "description": "Grilled chicken breast, lettuce, tomato and garlic sauce",
  "price": 9.50,
  "photoUrl": "https://localhost:7101/images/menu/chicken-burger.jpg",
  "isVegetarian": false,
  "isAvailable": true,
  "category": {
    "id": "aaaaaaaa-bbbb-4ccc-8ddd-eeeeeeeeeeee",
    "name": "Burgers",
    "sortOrder": 1
  },
  "extras": [
    { "id": "12345678-90ab-4cde-8f01-23456789abcd", "name": "Extra cheese", "price": 1.00 },
    { "id": "87654321-ba09-4edc-8f10-dcba98765432", "name": "Bacon", "price": 1.50 }
  ],
  "updatedAt": "2026-11-18T09:00:00Z"
}
```

Deleted:

```json
{
  "messageId": "8b7a6c5d-4e3f-4a2b-9c1d-0e9f8a7b6c5d",
  "createdAt": "2026-11-18T10:00:00Z",
  "correlationId": null,
  "action": "Deleted",
  "menuItemId": "11111111-2222-4333-8444-555555555555",
  "name": null,
  "description": null,
  "price": null,
  "photoUrl": null,
  "isVegetarian": false,
  "isAvailable": false,
  "category": null,
  "extras": [],
  "updatedAt": "2026-11-18T10:00:00Z"
}
```

**Can Client do its job?** ✅ It can show the full menu with categories in the right order, photos, prices, the vegetarian badge and extras, and block sold-out dishes, without ever calling Admin. On `Deleted`, Client hides the item but keeps the row, because old orders and ratings still point to it.

**How Client applies it (UNI-60):** `MenuItemUpdatedConsumer` → `MenuSyncService` → `MenuSyncRepository`.

- `Created` and `Updated` are handled the same way: insert the dish if Client doesn't have it, otherwise update it. A `Created` for a dish Client already has is an update under the same `updatedAt` rule. A newer `Created` or `Updated` after a `Deleted` brings the dish back (`IsDeleted = false`).
- `Created` or `Updated` without `name`, `price` or `category` is invalid: the consumer throws and the message goes to the `.error` queue.
- `Deleted` sets `IsAvailable = false` and `IsDeleted = true` and keeps the row, the category and the extras. A `Deleted` for a dish Client never had is logged and ignored.
- The category in an older (ignored) message is not applied either.
- **An extra removed while it is in a cart:** the `CartItemExtra` row is deleted with it (database cascade). The cart line stays, with the remaining extras, and its price is read live, so it drops by the removed extra's price. Nothing is shown to the customer about it.
- **A dish that becomes unavailable or deleted** stays in carts. The cart shows it as unavailable, and checkout refuses it (`CartMapping.IsOrderable`, UNI-67).

---

## Points to agree on

Both of you should confirm these before UNI-10:

1. **All ids are Guids**, including menu items and categories. The ERDs (UNI-54/55) need to use the same types.
2. **`orderNumber` is created by Client**, format `FO-<number>`.
3. **Enum values are sent as written in C#** (`"OutForDelivery"`), not in camelCase.
4. **`estimatedDeliveryTime` is a UTC date/time**, not "30 minutes".
5. **`PaymentCompleted` arriving before `OrderPlaced`:** Admin retries it until the order arrives (DEC-002, UNI-41).
6. **New enum `MenuItemAction`** (Created, Updated, Deleted) is added to `Shared.Contracts.Enums` in UNI-10.
