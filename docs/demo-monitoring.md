# Monitoring in the demo (UNI-45)

Two tools show that the system is alive: each app's `/health` page and the RabbitMQ Management UI.

## `/health` in both apps

| App | URL (`http` profile) |
|---|---|
| Client.Web | http://localhost:5211/health |
| Admin.Web | http://localhost:5115/health |

- No login is needed. In Admin the endpoint has `AllowAnonymous`, so the login rule for every page does not apply to it.
- The page is JSON with an overall `status` and one entry per check:
  - `database`: a `SELECT 1` against the app's own PostgreSQL database.
  - `rabbitmq`: whether the app's one shared RabbitMQ connection is open. It never opens a second connection.
- Everything up: HTTP `200` and `"status": "Healthy"`.
- One check down: HTTP `503` and `"status": "Unhealthy"`. The failing entry says which one.

Example with everything running:

```json
{
  "status": "Healthy",
  "totalDuration": "00:00:00.0123456",
  "entries": {
    "database": { "status": "Healthy", "duration": "00:00:00.0101234", "tags": [], "data": {} },
    "rabbitmq": { "status": "Healthy", "description": "The RabbitMQ connection is open.", "duration": "00:00:00.0000123", "tags": [], "data": {} }
  }
}
```

### Show it in the demo

1. Open `/health` in both apps. Both say `Healthy`.
2. Run `docker compose stop rabbitmq`.
3. Refresh. `rabbitmq` is `Unhealthy` and the page returns `503`. `database` stays `Healthy`.
4. Run `docker compose start rabbitmq` and wait a few seconds. The connection recovers by itself (automatic recovery every 5 s). Refresh: `Healthy` again.

Stopping a PostgreSQL container (`docker compose stop client-postgres`) does the same for `database` in that app only.

## RabbitMQ Management UI

Open http://localhost:15672 and log in with your RabbitMQ username and password, the `RabbitMq` values in your `appsettings.Development.json`.

| What to show | Where |
|---|---|
| Both apps are connected | **Connections** tab. The name under each connection is the app: `Client.Web` and `Admin.Web`. |
| The one exchange and its bindings | **Exchanges** → `food.events` → **Bindings** |
| How many messages wait in each queue | **Queues and Streams** tab (called **Queues** in older versions). `Ready` = waiting, `Unacked` = being handled now. |
| Message rates | Click a queue, for example `admin.order-placed`. The **Message rates** chart shows publish, deliver and ack per second. |
| The content of a message | Same queue page → **Get messages** at the bottom. Choose **Ack mode: Nack message requeue true** so the message stays in the queue, then **Get Message(s)**. |
| Failed messages | The `.error` queues (UNI-17), one per queue, for example `admin.order-placed.error`. A message lands there after 5 failed tries. Use **Get messages** to show why it failed. Admin also lists them at **Messages → Dead letters** (`/Messages/DeadLetters`), where an Admin can requeue one. |

### Show queues filling while an app is stopped

1. Stop Admin.Web (`Ctrl+C` in its terminal, or `docker compose stop admin-web` when the apps run in Docker).
2. In the Management UI, **Connections** now shows only `Client.Web`.
3. Place an order in Client.Web. The order is saved, and the outbox sends `OrderPlaced` to RabbitMQ.
4. **Queues and Streams**: `admin.order-placed` shows `Ready` = 1. Place more orders to make it grow.
5. Start Admin.Web again. It reconnects, the queue drops to `0`, and the orders appear in Admin.

Nothing is lost while Admin is down, because the queues are durable and every message is saved first in the outbox (DEC-004).
