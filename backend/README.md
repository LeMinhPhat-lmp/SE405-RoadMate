# RoadMate Backend

ASP.NET Core Web API (`.NET 10`) backed by PostgreSQL (`16+`).

You can run the backend either **locally with .NET + PostgreSQL (no Docker)** or **with Docker Compose**.

---

## Option 1: Run Locally with .NET & PostgreSQL (No Docker)

### 1. Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (`dotnet --version` should be `10.x`)
- [PostgreSQL 16+](https://www.postgresql.org/download/) running locally on port `5432`

### 2. Create the PostgreSQL User & Database

Start your local PostgreSQL service, then create the `roadmate` role and database (you can do this via `psql` or pgAdmin):

```bash
psql -U postgres
```

```sql
CREATE USER roadmate WITH PASSWORD 'roadmate';
CREATE DATABASE roadmate OWNER roadmate;
\q
```

> If you use different credentials or a different port, update `ConnectionStrings__Default` in `.env.Development` to match.

### 3. Configure Environment Variables

From the `backend/` directory, copy `.env.example` to `.env.Development`:

```bash
cp .env.example .env.Development
```

Open `.env.Development` and **change `Host=postgres` to `Host=localhost`**:

```env
ConnectionStrings__Default=Host=localhost;Port=5432;Database=roadmate;Username=roadmate;Password=roadmate
```

Optional local-dev settings in `.env.Development`:
- **Firebase (`Firebase__CredentialPath`)**: Place your Firebase service-account JSON under `src/RoadMate/secrets/` and point `Firebase__CredentialPath` to it (e.g. `./src/RoadMate/secrets/your_credential.json`). If omitted, push notifications are logged only and media pre-signed URL endpoints return `503 STORAGE_NOT_CONFIGURED`.
- **Goong Maps (`Goong__ApiKey`)**: Optional unless testing `/routes/*`, `/places/*`, or `/trips/{id}/route`.
- **LLM Chatbot (`Llm__Provider`, `Llm__ApiKey`)**: Set `Llm__Provider=mock` to test chatbot endpoints without an API key, or provide your Gemini/OpenAI key.
- **SMS (`Sms__Provider`)**: Defaults to `log` in `appsettings.json` (prints SMS to logs instead of sending real SMS). Set `Sms__Provider=textbee` with `Sms__TextBee__ApiKey` (and optional `Sms__TextBee__DeviceId`) to send via [TextBee](https://textbee.dev), or `Sms__Provider=esms` for eSMS.

### 4. Restore & Run

From the `backend/` directory:

```bash
dotnet restore src/RoadMate/RoadMate.csproj
dotnet run --project src/RoadMate
```

- By default (using `launchSettings.json`), the API listens on **`http://localhost:5027`** with `ASPNETCORE_ENVIRONMENT=Development`, which automatically loads `.env.Development` and runs EF Core migrations on startup (`Database:AutoMigrate=true`).
- If you want to run on port **`8080`** (matching Docker) instead of `5027`:
  - **Linux / macOS:**
    ```bash
    ASPNETCORE_ENVIRONMENT=Development dotnet run --project src/RoadMate --no-launch-profile
    ```
  - **Windows (PowerShell):**
    ```powershell
    $env:ASPNETCORE_ENVIRONMENT="Development"
    dotnet run --project src/RoadMate --no-launch-profile
    ```
  > Passing `ASPNETCORE_ENVIRONMENT=Development` is required with `--no-launch-profile` so `EnvLoader` discovers `.env.Development`.

---

## Option 2: Run with Docker Compose

### 1. Prerequisites

- [Docker](https://docs.docker.com/get-docker/) with Docker Compose (`docker compose version`)

### 2. Configure Environment Variables

From the `backend/` directory, copy `.env.example` to `.env.Development`:

```bash
cp .env.example .env.Development
```

Keep `Host=postgres` in `ConnectionStrings__Default` (matching the `postgres` service name in `docker-compose.yml`):

```env
ConnectionStrings__Default=Host=postgres;Port=5432;Database=roadmate;Username=roadmate;Password=roadmate
```

Fill in any optional keys (`Goong__ApiKey`, `Firebase__CredentialPath`, `Llm__ApiKey`, etc.) as needed.

### 3. Start & Stop Containers

```bash
# Build and start PostgreSQL + RoadMate backend on http://localhost:8080
docker compose up --build

# Run in detached mode
docker compose up --build -d

# Stop containers (keeps database data)
docker compose down

# Stop containers and wipe PostgreSQL volume
docker compose down -v
```

> **Switching between Local .NET and Docker?**
> Both modes read `.env.Development`. Remember to use `Host=localhost` when running `dotnet run` locally and `Host=postgres` when running `docker compose up`.

---

## Verify the Backend

Replace `<PORT>` with `5027` (default `dotnet run`) or `8080` (Docker / `--no-launch-profile`):

| Endpoint | Purpose |
| --- | --- |
| `http://localhost:<PORT>/swagger` | Swagger UI (enabled in `Development`) |
| `http://localhost:<PORT>/health/live` | Liveness check (process is running) |
| `http://localhost:<PORT>/health/ready` | Readiness check (verifies PostgreSQL connection) |
| `http://localhost:<PORT>/health` | Backward-compatible liveness alias |
| `ws://localhost:<PORT>/hubs/group-chat` | SignalR hub for group chat |

### Development Authentication (`DevAuth`)

In `Development` (`appsettings.Development.json`), `Auth:UseDevAuth` is enabled by default. You can call protected endpoints without a real Firebase ID token by sending the `X-Dev-Uid` header (or clicking **Authorize** in Swagger UI and entering any UID string).

---

## Environment Variables Reference

Variables in `.env.Development` are automatically loaded at startup by `EnvLoader` (existing OS environment variables and `launchSettings.json` take precedence).

| Variable | Local (.NET) | Docker | Notes |
| --- | --- | --- | --- |
| `ASPNETCORE_ENVIRONMENT` | `Development` | `Development` | Controls `appsettings.{Env}.json` & `.env.{Env}` |
| `ASPNETCORE_URLS` | `http://+:8080` (used with `--no-launch-profile`) | `http://+:8080` | Default `dotnet run` uses `http://localhost:5027` |
| `POSTGRES_DB` / `POSTGRES_USER` / `POSTGRES_PASSWORD` | Used for your local DB setup | Used by `postgres` container | Default: `roadmate` / `roadmate` / `roadmate` |
| `ConnectionStrings__Default` | `Host=localhost;Port=5432;...` | `Host=postgres;Port=5432;...` | Must match your PostgreSQL host & credentials |
| `Firebase__CredentialPath` | Optional | Optional | Path to Firebase service-account JSON |
| `Goong__ApiKey` | Optional | Optional | Required for maps/routing endpoints |
| `Sms__Provider` | `log` (default), `textbee`, or `esms` | `log` (default), `textbee`, or `esms` | Set `Sms__TextBee__*` for `textbee` or `Sms__ESms__*` for `esms` |
| `Llm__Provider` / `Llm__ApiKey` | `gemini`, `openai`, or `mock` | `gemini`, `openai`, or `mock` | Use `mock` to test chatbot without an API key |

---

## Database Migrations (EF Core)

Migrations are applied **automatically on startup** in `Development` (`Database:AutoMigrate=true`).

If you need to create or apply migrations manually, install the EF Core CLI tool once:

```bash
dotnet tool install --global dotnet-ef
```

Then run from `backend/`:

```bash
# Add a new migration
dotnet ef migrations add <MigrationName> \
  --project src/RoadMate \
  --output-dir Infrastructure/Persistence/Migrations

# Apply pending migrations manually
dotnet ef database update --project src/RoadMate
```

---

## Running Tests

- **Unit & architecture tests (no Docker required):**
  ```bash
  dotnet test tests/RoadMate.Tests --filter "Category!=Integration&FullyQualifiedName!~GroupChatApiTests"
  ```
- **Full test suite including API integration tests (requires Docker for PostgreSQL Testcontainers):**
  ```bash
  dotnet test tests/RoadMate.Tests
  ```
