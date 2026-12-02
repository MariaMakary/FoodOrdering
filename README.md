# FoodOrdering

Two ASP.NET Core MVC apps that talk to each other through RabbitMQ:

| Project | Purpose |
|---|---|
| `Client.Web` | Customer app: browse, place and cancel orders |
| `Admin.Web` | Restaurant app: accept, prepare and deliver orders |
| `Shared.Contracts` | Message contracts and enums shared by both apps |
| `Shared.Messaging` | RabbitMQ connection, topology and settings used by both apps |
| `Shared.Persistence` | EF Core code used by both apps (audit columns, migrate on startup, outbox) |

Each app has its own PostgreSQL container and database (`foodordering_client`, `foodordering_admin`).

## Run locally

### 1. Prerequisites

- [Docker Desktop](https://www.docker.com/products/docker-desktop/) (running)
- Any .NET 10 SDK (`global.json` requires 10.0.100 or newer). Check with `dotnet --version`.

### 2. Set the container logins

`docker-compose.yml` has no usernames or passwords in it. It reads them from five variables, and every `docker compose` command stops with `required variable ... is missing a value` until they are set. Create a file named `.env` next to `docker-compose.yml` with your own values. Docker Compose reads it automatically. It is git-ignored and never copied into an image.

```
POSTGRES_USER=<user>
POSTGRES_PASSWORD=<password>
RABBITMQ_USER=<user>
RABBITMQ_PASSWORD=<password>
SEED_DEMO_PASSWORD=<password>
```

`SEED_DEMO_PASSWORD` is the password of the demo staff and customer accounts when the apps run in Docker (see step 4).

Only Docker Compose reads `.env`. The apps under `dotnet run` still read `appsettings.Development.json` (step 4). A variable set in your shell wins over the same one in `.env`.

Both databases use the `POSTGRES_*` login. Don't use `;` in a password, because it ends up inside a connection string.

The containers save the login the first time they create their data. To change it later, run `docker compose down -v` (this deletes all data) and start again with the new values.

### 3. Start PostgreSQL and RabbitMQ

```bash
docker compose up -d
docker compose ps      # all three should show "healthy"
```

This starts only PostgreSQL and RabbitMQ. The two apps in `docker-compose.yml` are in the `apps` profile, so they start only with `--profile apps` (see [Run everything with Docker](#run-everything-with-docker)). That keeps a Docker copy of an app from reading the same queues as your `dotnet run` app.

| Service | Address | Login |
|---|---|---|
| PostgreSQL (Client.Web, `foodordering_client`) | `localhost:5432` | `POSTGRES_USER` / `POSTGRES_PASSWORD` |
| PostgreSQL (Admin.Web, `foodordering_admin`) | `localhost:5433` | `POSTGRES_USER` / `POSTGRES_PASSWORD` |
| RabbitMQ (AMQP) | `localhost:5672` | `RABBITMQ_USER` / `RABBITMQ_PASSWORD` |
| RabbitMQ Management UI | http://localhost:15672 | `RABBITMQ_USER` / `RABBITMQ_PASSWORD` |

Check that both databases exist:

```bash
docker exec -it foodordering-client-postgres sh -c 'psql -U "$POSTGRES_USER" -c "\l"'
docker exec -it foodordering-admin-postgres sh -c 'psql -U "$POSTGRES_USER" -c "\l"'
```

### 4. Create `appsettings.Development.json` in each app

Both apps run in the `Development` environment, so each one loads `appsettings.Development.json` on top of `appsettings.json`. The file is git-ignored, so it's yours to change. Only secrets go here; everything else is in `appsettings.json` (see [Configuration](#configuration)). Use the same values you set in step 2.

`Client.Web/appsettings.Development.json`:

```json
{
  "ConnectionStrings": {
    "ClientDb": "Host=localhost;Port=5432;Database=foodordering_client;Username=<POSTGRES_USER>;Password=<POSTGRES_PASSWORD>"
  },
  "RabbitMq": {
    "Username": "<RABBITMQ_USER>",
    "Password": "<RABBITMQ_PASSWORD>"
  },
  "Seed": {
    "DemoPassword": "<SEED_DEMO_PASSWORD>"
  },
  "Stripe": {
    "SecretKey": "sk_test_...",
    "PublishableKey": "pk_test_...",
    "WebhookSecret": "whsec_..."
  }
}
```

The Stripe values come from your own free Stripe account, in **test mode** (see [Online payments with Stripe](#online-payments-with-stripe)). The Client refuses to start without a secret key, or with a live one (`sk_live_`).

`Admin.Web/appsettings.Development.json`:

```json
{
  "ConnectionStrings": {
    "AdminDb": "Host=localhost;Port=5433;Database=foodordering_admin;Username=<POSTGRES_USER>;Password=<POSTGRES_PASSWORD>"
  },
  "RabbitMq": {
    "Username": "<RABBITMQ_USER>",
    "Password": "<RABBITMQ_PASSWORD>"
  },
  "Seed": {
    "DemoPassword": "<SEED_DEMO_PASSWORD>"
  }
}
```

In Development, Admin creates one demo user per role on startup, if they don't exist yet: `admin@demo.com`, `staff@demo.com` and `manager@demo.com`, all with the `Seed:DemoPassword` password. It must have at least 8 characters with an uppercase letter, a lowercase letter and a digit.

#### Demo data

In Development, each app fills an empty database with demo data on startup (`Data/DemoSeeder.cs`), so the menu, the order pages and the report charts aren't empty:

- A menu of 6 categories and 30 dishes with photos and extras. The photos are in `Admin.Web/wwwroot/images/demo`, and the Client shows them from Admin (`Seed:MenuPhotoBaseUrl`, `http://localhost:5115`).
- About 150 orders over the last 6 weeks, busier at lunch, dinner and weekends, mostly delivered with a few cancelled or rejected, with payments, status history and ratings.
- In the Client, 5 customers with the `Seed:DemoPassword` password.

| App | Login | Role |
|---|---|---|
| Admin | `admin@demo.com` | Admin |
| Admin | `staff@demo.com` | Staff |
| Admin | `manager@demo.com` | Manager |
| Client | `customer1@demo.com` to `customer5@demo.com` | Customer |

Both apps write the same menu and orders with the same Ids (`Shared.Contracts/Seed`), straight to their own database, without RabbitMQ. The seed runs only when the app's database has no menu and no orders, so it never runs twice and never touches data you created. To get the demo data on a database that already has data, drop both databases (step 5) and start the apps again.

If a setting is missing, the app stops at startup with a message like `RabbitMq:Password is missing. Set it in appsettings.Development.json.`

### 5. Create the database tables

In Development, each app applies its pending migrations when it starts (`MigrateDatabaseAsync` in `Shared.Persistence`), so `dotnet run` is enough, including after pulling someone else's migration. The log shows which migrations were applied.

The `dotnet-ef` tool is pinned in `dotnet-tools.json`. Restore it once to add migrations or reset the database:

```bash
dotnet tool restore
```

To start over with an empty database, drop it and run the app again (use `Client.Web` or `Admin.Web`):

```bash
dotnet ef database drop --force --project Client.Web
```

To add a migration after changing an entity or configuration:

```bash
dotnet ef migrations add <Name> --project Client.Web
```

### 6. Run the apps

In two terminals:

```bash
dotnet run --project Client.Web
dotnet run --project Admin.Web
```

When an app starts, the console shows the RabbitMQ settings it is using (never the password):

```
RabbitMQ: localhost:5672, vhost /, exchange food.events, user <RABBITMQ_USER>
```

Check that each app reaches its database and RabbitMQ at http://localhost:5211/health (Client.Web) and http://localhost:5115/health (Admin.Web). Both should say `Healthy`. How to use `/health` and the RabbitMQ Management UI in the demo: [docs/demo-monitoring.md](docs/demo-monitoring.md).

### Online payments with Stripe

Online orders are paid on Stripe's own hosted Checkout page, through the official `Stripe.net` library and your Stripe test keys (UNI-75). Card numbers never reach our app.

1. Create a free account at https://dashboard.stripe.com/register and stay in **test mode** (or a sandbox).
2. Copy the test keys from https://dashboard.stripe.com/test/apikeys into `Stripe:SecretKey` (`sk_test_...`) and `Stripe:PublishableKey` (`pk_test_...`) in `Client.Web/appsettings.Development.json`.
3. Install the [Stripe CLI](https://docs.stripe.com/stripe-cli) (`winget install Stripe.StripeCli` on Windows) and run `stripe login` once.
4. While you test payments, keep this running in its own terminal. It prints a `whsec_...` signing secret; put it in `Stripe:WebhookSecret` and restart the Client:

   ```bash
   stripe listen --forward-to http://localhost:5211/Payment/Webhook --events checkout.session.completed,checkout.session.async_payment_succeeded,checkout.session.expired
   ```

Test cards (any future date, any CVC): `4242 4242 4242 4242` pays, `4000 0000 0000 0002` is declined. After a successful payment the order shows "Paid" in the Client, and in Admin once `PaymentCompleted` arrives.

The success page and the webhook both confirm the payment by asking Stripe for the session; whichever comes first marks the order paid, and `PaymentCompleted` is sent only once.

## Run everything with Docker

One command builds both apps and starts them with PostgreSQL and RabbitMQ. You only need Docker Desktop and the `.env` file from [step 2](#2-set-the-container-logins), no .NET SDK and no `appsettings.Development.json`. Use it to run the whole project on a machine without .NET, to check that a fresh setup works from scratch, or for the demo.

```bash
docker compose --profile apps up --build
```

| App | Address |
|---|---|
| Client.Web | http://localhost:5001 |
| Admin.Web | http://localhost:5002 |
| RabbitMQ Management UI | http://localhost:15672 (`RABBITMQ_USER` / `RABBITMQ_PASSWORD`) |

- The apps start after the databases and RabbitMQ are healthy.
- Docker checks each app's `/health` every 10 seconds, so `docker compose ps` shows `healthy` or `unhealthy` for the apps too. If an app loses its database or RabbitMQ, it turns `unhealthy` after about 50 seconds. The same pages are at http://localhost:5001/health and http://localhost:5002/health.
- They run in `Development`, so each app creates its tables on startup, seeds its roles and fills an empty database with the [demo data](#demo-data). The demo staff and customers use `SEED_DEMO_PASSWORD`.
- Menu photos uploaded in Admin are kept in the `admin-web-photos` volume, and their links point to `http://localhost:5002`.
- All settings come from environment variables in `docker-compose.yml`, and the logins come from `.env`. Inside Docker the hostnames are the service names (`client-postgres`, `admin-postgres`, `rabbitmq`), and both databases use port 5432.
- The apps use the same database volumes as the local flow, so data you created with `dotnet run` is still there.

**Offline demo.** Stop the Admin app, place orders in the Client, then start it again. The orders wait in RabbitMQ and arrive when Admin is back.

```bash
docker compose stop admin-web
docker compose start admin-web
```

**Stripe and AI keys.** Never write them in `docker-compose.yml`. Set them in your shell before `docker compose up`, and compose passes them to the apps. The Client container doesn't start without `STRIPE__SECRETKEY`. For webhooks, forward to the container's port: `stripe listen --forward-to http://localhost:5001/Payment/Webhook`.

```bash
export STRIPE__SECRETKEY=sk_test_...
export STRIPE__PUBLISHABLEKEY=pk_test_...
export STRIPE__WEBHOOKSECRET=whsec_...
export AI__APIKEY=...
export AI__MODEL=gemini-3.5-flash-lite
docker compose --profile apps up --build
```

In PowerShell, use `$env:STRIPE__SECRETKEY = "sk_test_..."`.

**Rebuild after a code change:** `docker compose --profile apps up --build` again.

**Stop only the apps:** `docker compose stop client-web admin-web`. Naming a service works without `--profile apps`.

**Reset everything:** `docker compose --profile apps down -v` removes the containers, both databases, the RabbitMQ data, the apps' login keys and the uploaded menu photos.

The local flow above (`dotnet run`) still works as before. Stop the Docker apps first with `docker compose stop client-web admin-web`, so only one copy of each app reads the queues.

### Run the tests

```bash
dotnet test
```

Run it from the repo root with Docker Desktop running. There are two test projects:

| Project | What | Needs Docker? |
|---|---|---|
| `FoodOrdering.UnitTests` | Fast tests with no database (xUnit, NSubstitute, Shouldly) | No |
| `FoodOrdering.IntegrationTests` | Tests against a real PostgreSQL that Testcontainers starts and removes automatically | Yes |

The integration tests use their own throwaway container, not the ones from `docker-compose.yml`, so your dev data is never touched. To run only one project: `dotnet test FoodOrdering.UnitTests`. The test rules are in `CLAUDE.md`.

### Stop / reset

```bash
docker compose stop      # stop, keep data
docker compose down      # remove containers, keep data
docker compose down -v   # remove containers AND data (databases are recreated on next up)
```

Add `--profile apps` to these commands when the apps also run in Docker, so they are stopped or removed too.

### Troubleshooting

- **Port 5432 / 5433 / 5672 / 15672 / 5001 / 5002 already in use**: another PostgreSQL or RabbitMQ is running on your machine. Stop it, or change the left side of the port mapping in `docker-compose.yml`.
- **`required variable POSTGRES_USER is missing a value`**: create `.env` from [step 2](#2-set-the-container-logins) in the same folder as `docker-compose.yml`, and run `docker compose` from that folder.
- **`password authentication failed` or RabbitMQ `ACCESS_REFUSED`**: the containers still have the login from when their data was first created. Set your variables back to those values, or run `docker compose down -v` (deletes all data).
- **Connection string or RabbitMQ settings missing**: check that `appsettings.Development.json` exists in the app's folder and the app runs with `ASPNETCORE_ENVIRONMENT=Development` (the default in `launchSettings.json`).

## Configuration

No password, key or connection string is written in code or in `docker-compose.yml`. Each app setting comes from one of three places:

| Where | Used for | Committed? |
|---|---|---|
| `appsettings.json` | Non-secret defaults (host, port, exchange name, ...) | Yes |
| `appsettings.Development.json` | Secrets for local development | No (git-ignored) |
| Environment variables | Settings when the apps run in Docker (`docker-compose.yml`, logins from `.env`, keys from your shell) | Only the non-secret ones in `docker-compose.yml` (`.env` is git-ignored) |

If a setting is in more than one place, the later one wins: `appsettings.json` → `appsettings.Development.json` → environment variables. In environment variables, `:` is written as `__` (two underscores), e.g. `RabbitMq__Password`.

### All settings

| Setting | App | Default | Where it comes from | Secret? |
|---|---|---|---|---|
| `ConnectionStrings:ClientDb` | Client.Web | none | `appsettings.Development.json` / `ConnectionStrings__ClientDb` | Yes |
| `ConnectionStrings:AdminDb` | Admin.Web | none | `appsettings.Development.json` / `ConnectionStrings__AdminDb` | Yes |
| `RabbitMq:Host` | both | `localhost` | `appsettings.json` | No |
| `RabbitMq:Port` | both | `5672` | `appsettings.json` | No |
| `RabbitMq:VirtualHost` | both | `/` | `appsettings.json` | No |
| `RabbitMq:ExchangeName` | both | `food.events` | `appsettings.json` | No |
| `RabbitMq:RetryCount` | both | `3` | `appsettings.json` | No |
| `RabbitMq:Username` | both | none | `appsettings.Development.json` / `RabbitMq__Username` | Yes |
| `RabbitMq:Password` | both | none | `appsettings.Development.json` / `RabbitMq__Password` | Yes |
| `Outbox:PollInterval` | both | `00:00:02` | code default, override in any settings file | No |
| `Outbox:BatchSize` | both | `50` | code default, override in any settings file | No |
| `Stripe:SecretKey` | Client.Web | none, must start with `sk_test_` | `appsettings.Development.json` / `Stripe__SecretKey` | Yes |
| `Stripe:PublishableKey` | Client.Web | none | `appsettings.Development.json` / `Stripe__PublishableKey` | No, but keep it with the others |
| `Stripe:WebhookSecret` | Client.Web | none (webhooks are refused without it) | `appsettings.Development.json` / `Stripe__WebhookSecret` | Yes |
| `Stripe:Currency` | Client.Web | `usd` | `appsettings.json` | No |
| `Stripe:ProductPrefix` | Client.Web | `Wasel order` | `appsettings.json` | No |
| `Ai:ApiKey` | Client.Web | empty | `appsettings.Development.json` / `Ai__ApiKey` | Yes |
| `Ai:Model` | Client.Web | empty | `appsettings.Development.json` / `Ai__Model` | No |
| `Ai:BaseUrl` | Client.Web | Google Gemini API | `appsettings.json` | No |
| `Ai:Timeout` | Client.Web | `00:00:10` | `appsettings.json` | No |

The `RabbitMq` section is read into `Shared.Messaging.RabbitMqOptions` by `builder.Services.AddRabbitMq(builder.Configuration)` in each app's `Program.cs`. Use it in a class by injecting `IOptions<RabbitMqOptions>`. The optional `Outbox` section is read into `Shared.Persistence.Outbox.OutboxOptions` by `builder.Services.AddOutbox<TContext>()`.

The `Stripe` section is read into `Client.Web.Options.StripeOptions` by `builder.Services.AddClientPayments(builder.Configuration)` in the Client's `Program.cs`.

The `Ai` section is read into `Client.Web.Options.AiOptions` by `AddClientAi()` (UNI-34). It powers "Recommended for you" on the Client home and menu pages with Google's Gemini API. Get a free key at https://aistudio.google.com (Get API key) and add it to `Client.Web/appsettings.Development.json`:

```json
"Ai": {
  "ApiKey": "<your Gemini key>",
  "Model": "gemini-3.5-flash-lite"
}
```

Without a key, or when the AI is slow or down, the pages show the most ordered dishes instead, so the app works the same without AI.

### Changing a setting locally

Override any value from `appsettings.json` by adding it to your `appsettings.Development.json`, for example:

```json
{
  "RabbitMq": {
    "Port": 5673
  }
}
```

Remove it again to go back to the default from `appsettings.json`.
