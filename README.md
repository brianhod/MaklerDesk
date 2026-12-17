# MaklerDesk for .NET 11

Open **MaklerDesk.slnx** in Visual Studio 2026 with .NET 11 support. Choose **MaklerDesk** as the startup project. For the command line, install the [.NET 11 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/11.0) and work in the directory containing the solution. The SDK selector accepts stable 11.0 SDKs from 11.0.100 onward.

<img width="1897" height="932" alt="image" src="https://github.com/user-attachments/assets/6580d585-52db-4d6f-81bf-3eefbf44ed83" />

## Build and test without a running database

```powershell
dotnet --version
dotnet restore MaklerDesk.slnx
dotnet build MaklerDesk.slnx -c Release --no-restore
dotnet run --project MaklerDesk.Tests -c Release --no-build
```

With `MAKLERDESK_TEST_FIREBIRD` unset, the last command runs 24 checks without connecting to Firebird. The tests use a console runner.

## Run with your existing MaklerDesk installation

Extract this version to a **separate folder**. Start your existing Firebird instance and stop the previous web app. If you use Docker Compose, start it from the original directory with its existing `.env` and database volume. Keep the database and its matching `MaklerDesk/App_Data` backed up together.

The existing .NET user secrets ID is unchanged. If all your settings are already in user secrets, you can skip the import. Otherwise run the following in PowerShell, adjusting the path to your **original ZIP** if needed.

```powershell
.\Import-LocalSettings.ps1 "$HOME\Downloads\AutArcApp(1).zip"
dotnet run --project MaklerDesk
```

The importer also accepts the old project root or the original `MaklerDesk/appsettings.json`. It copies only missing values for the Firebird connection, the three JWT settings and the optional Syncfusion license into .NET user secrets. It leaves existing values and the original files unchanged. Keep both archives private. If your original credentials were shared, rotate them locally.

The ZIP preserves all seven documents and their IDs from the uploaded archive. The Firebird database lives separately. If you have changed the archive since uploading it, use the latest matching archive and database. The example SQL is generated from the model and requires no manual execution.

## Technology

- .NET 11 and C# with Blazor Interactive Server
- Syncfusion Blazor 35.2.17 for the data grids, stepper, PDF viewer, Word editor and spreadsheet
- Firebird 5.0 with FirebirdSql.EntityFrameworkCore.Firebird 14.0.0 and EF Core Relational 11.0.1
- ASP.NET Core APIs with URL versions v1 and v2, JWT authentication and permission policies
- Separate CQRS command and query handlers with explicit dependency injection
- Model Context Protocol over HTTP at `/mcp` with reader and broker permissions

## First installation on Windows

For a fresh demo, follow the steps below with Docker Desktop or a local Firebird 5 installation. If you already have a working installation, use the existing setup instructions above.

### 1. Start Firebird

```powershell
Copy-Item .env.example .env
notepad .env
docker compose up -d
docker compose logs firebird
```

Fill both empty password fields in .env with distinct local passwords before launching the container. Do not commit .env. Docker publishes Firebird on **127.0.0.1:3050 only**. The official image creates database `maklerdesk.fdb` owned by user `MAKLERDESK`, in the server container at `/var/lib/firebird/data/maklerdesk.fdb`. It persists in the named volume, not in the ZIP.

Wait until the database has been initialized. Then configure the app (substitute the actual .env application password):

```powershell
dotnet user-secrets set "ConnectionStrings:Firebird" "DataSource=localhost;Port=3050;Database=/var/lib/firebird/data/maklerdesk.fdb;User=MAKLERDESK;Password=YOUR_APP_PASSWORD;Charset=UTF8;Dialect=3" --project MaklerDesk
```

If you already run Firebird, create an **empty UTF8 database owned by a dedicated application user**, and use the database's server-side absolute path or configured alias in the connection string. Never point this demo at a real or pre-existing business database. For production-style migration management, replace the demo's EnsureCreatedAsync with reviewed EF migrations.

### 2. Add the Syncfusion key

Apply for the [Syncfusion Community License](https://www.syncfusion.com/products/communitylicense) if eligible, then generate a key for the package version.

```powershell
dotnet user-secrets set "Syncfusion:LicenseKey" "YOUR_LICENSE_KEY" --project MaklerDesk
```

The license key is not included. It may show licensing notices or restrict features until a valid key is configured.

### 3. Configure API authentication

Generate three independent random secrets (PowerShell):

```powershell
function New-RandomSecret {
    $b = New-Object byte[] 32
    $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    try { $rng.GetBytes($b); [Convert]::ToBase64String($b) } finally { $rng.Dispose() }
}
$signingKey = New-RandomSecret
$readerSecret = New-RandomSecret
$writerSecret = New-RandomSecret
dotnet user-secrets set "Jwt:SigningKey" $signingKey --project MaklerDesk
dotnet user-secrets set "Jwt:ReaderSecret" $readerSecret --project MaklerDesk
dotnet user-secrets set "Jwt:WriterSecret" $writerSecret --project MaklerDesk
dotnet dev-certs https --trust
```

All three secrets are required at startup. Do not copy them into source files, screenshots, source control or shared API-client collections. Keep the two client secrets for local token requests only. Optional settings: Jwt:Issuer, Jwt:Audience, Jwt:AccessTokenMinutes (1–60; default 15). The signing key is Base64 with at least 32 cryptographically random bytes. User secrets are local developer storage, not a production vault. To rotate the signing key, replace it and restart; existing tokens become invalid.

### 4. Run the application

```powershell
dotnet restore MaklerDesk.slnx
dotnet build MaklerDesk.slnx
dotnet run --project MaklerDesk
```

Open **https://localhost:7180** (preferred for API requests) or **http://localhost:5180** for the local UI. Or open MaklerDesk.slnx in Visual Studio, set MaklerDesk as the startup project, and press F5.

On an empty database, the app creates the tables and seeds six customers, eight policies, four claims and six tasks. It reuses the supplied archive. If the archive is absent, it creates six sample documents. All demo premiums, claims and commissions are illustrative.

## Modules

| UI | Operations |
|---|---|
| Übersicht | Active customers and policies, annual premium, estimated commission, open claims and tasks, upcoming renewals |
| Kunden | Create and edit customer details; find linked policies, claims, tasks and documents |
| Verträge | Create and update a policy, linked to one customer; insurer, coverage line, dates, premium and demo commission estimate |
| Schäden | Create and track a claim against one policy; loss date, estimated and paid amount, workflow status |
| Aufgaben | Add/edit customer tasks, due dates, priorities, completion status |
| Dokumente | Search/filter archive, register files using a three-step wizard, change workflow status, maintain immutable file revisions and download older versions |
| Kundenakte | Link a document to a customer, optionally a policy and a claim; remove links without deleting the file |
| PDF / Word / Excel | Native Syncfusion components with demo files, upload/open and save archive revisions |

The four business grids support search, paging, column sorting/filtering and XLSX export. Records are closed/archived by status rather than permanently deleted. Changing a policy's customer or a claim's policy after creation is blocked to protect existing relationships. Firebird uniqueness constraints protect reference/contract/claim numbers. A revision counter provides optimistic concurrency detection.

## Database model

```mermaid
erDiagram
  Customers ||--o{ Policies : owns
  Policies ||--o{ Claims : covers
  Customers ||--o{ Tasks : has
  Customers ||--o{ DocumentLinks : has
  Policies o|--o{ DocumentLinks : relates
  Claims o|--o{ DocumentLinks : relates
```

Firebird tables: Customers, Policies, Claims, Tasks and DocumentLinks. All use GUID keys; the DocumentLinks key is the archive's document GUID. The EF-generated schema for learning is in docs/firebird-schema.sql. It is not necessary to run this script separately. The document binaries and archive metadata live under MaklerDesk/App_Data; the association records live in Firebird. Back up these stores together.

## Versioned API and JWT

```text
POST /api/v1/auth/token
POST /api/v2/auth/token
GET  /api/v1/{customers|policies|claims|tasks|documents}
GET  /api/v2/{customers|policies|claims|tasks|documents}?page=1&pageSize=20
GET  /api/v2/{customers|policies|claims|tasks|documents}/{id}
POST /api/v2/{customers|policies|claims|tasks}
PUT  /api/v2/{customers|policies|claims|tasks}/{id}
GET  /api/v{version}/documents/{id}/versions/{revision}/download
PUT  /api/v2/documents/{id}/association
```

URL segment versioning uses Asp.Versioning.Http. V1 preserves the original lightweight list responses. V2 adds paginated lists, details, explicit request/response DTOs, create/update, and revision-conflict handling. Server-generated ids and revision numbers cannot be set by create requests. PUT is full replacement with the current `revision` required. V2 Firebird record lists use SQL-side pagination with deterministic ordering; document archive pages are calculated from the small local JSON index. All business API actions require JWT; writer-only operations additionally require `broker.write`. A version segment is mandatory; supported version headers are reported.

The token endpoints are an intentionally **local, Development-only credential exchange**, not an OAuth/OIDC authorization server. The two configured clients are `reader` (broker.read) and `broker` (broker.read + broker.write). Invalid credentials/tokens get 401; insufficient permissions get 403; token issuance is rate-limited (12 requests/minute per IP). Signature and HS256 algorithm, issuer, audience, required expiration and lifetime are validated with zero clock skew. No refresh token is issued. Expired tokens must be replaced with a fresh one. TLS is preferred; loopback HTTP exists only for local testing. The app rejects non-loopback client connections and is not intended for any reverse proxy.

See [docs/API.md](docs/API.md) for request examples, statuses and test commands. The old anonymous /download route was removed. UI downloads are streamed through the Blazor circuit; the versioned download endpoint requires a Bearer token.

## MCP server

The app exposes a Model Context Protocol endpoint at `/mcp` (Streamable HTTP, stateless) so an AI assistant can query customers, policies, claims, tasks and document metadata, and create or update tasks and claim status. See [docs/MCP.md](docs/MCP.md).

## CQRS and Clean Architecture

Both the Blazor components and REST endpoints submit commands to `ICommandBus` and queries to `IQueryBus`. The two buses use typed, separate handlers with explicit .NET keyed dependency injection registrations; no MediatR or external mediator package is required.

| Project | Responsibilities |
|---|---|
| MaklerDesk.Domain | Broker and archive domain models, option values, basic file validation |
| MaklerDesk.Application | CQRS messages, handlers, read/write ports, result contracts, application validation |
| MaklerDesk.Infrastructure | Dispatcher implementation, DI registrations, Firebird context and separate read/write repositories, local archive storage and initialization |
| MaklerDesk | Versioned REST API, JWT, HTTP DTOs, Blazor pages and Syncfusion components |
| MaklerDesk.Tests | Handler/dispatcher tests, optional real Firebird tests and archive regression tests |

```mermaid
flowchart TD
    Web["Blazor UI / REST API"] --> CB["ICommandBus"]
    Web --> QB["IQueryBus"]
    CB --> CH["Command handlers"]
    QB --> QH["Query handlers"]
    CH --> WP["Write persistence ports"]
    QH --> RP["Read persistence ports"]
    WP --> WR["Firebird write store"]
    RP --> RR["Firebird read store (no tracking)"]
    WR --> FB[("Firebird")]
    RR --> FB
    WP --> A["Archive storage"]
    RP --> A
```

A command changes state, e.g. `CreateRecord<Customer>` and `UpdateRecord<Customer>`. A query only reads state, e.g. `GetRecord<Customer>` or `PageRecords<Customer>`. An API mutation commits through a command handler and dispatches a detail query to map the existing v2 response DTO. An update cannot silently insert a missing record. Optimistic revision checks remain on the write path.

See [docs/CQRS.md](docs/CQRS.md) for message/handler examples, step-by-step flow and extension instructions. This is **logical CQRS** with one transactional Firebird database; it does not use event sourcing, separate physical read/write databases, an event bus or eventual-consistency projections.

## Testing

Run the offline CQRS dispatcher, archive, EF provider schema and SQL translation checks:

```powershell
dotnet run --project MaklerDesk.Tests
```

For Firebird integration tests, create a **separate, empty test database** owned by your test user. Set the test connection only for the test process (do not use the running app database). The tests seed the database and create additional records; they do not clean it up. Recreate your dedicated test database manually between runs.

```powershell
$env:MAKLERDESK_TEST_FIREBIRD = "DataSource=localhost;Port=3050;Database=/path/to/empty-test.fdb;User=TESTUSER;Password=YOUR_TEST_PASSWORD;Charset=UTF8;Dialect=3"
dotnet run --project MaklerDesk.Tests
Remove-Item Env:MAKLERDESK_TEST_FIREBIRD
```

Manual UI smoke check:
1. Add a customer, open their detail page, add a policy from the customer card.
2. Open that policy and register a claim; change claim status and enter a paid amount.
3. Create a customer task; mark it complete.
4. Register a PDF through the wizard, then link it to the customer, policy and claim on the document detail page. Check the customer's related-document list.
5. Edit a PDF/Word/XLSX file, save a new document revision and download both versions.
6. Restart the app and confirm records persist. Export each business grid to Excel.

## Limits and safety

Local portfolio demo, not production insurance software. The versioned REST API uses JWT and permission checks, but the Blazor workspace itself remains unauthenticated and local-only. There is no multi-tenant isolation, OAuth/OIDC identity provider, individual user accounts, browser login, token revocation/refresh, GDPR consent/privacy workflow, real insurer APIs, electronic signature, malware screening, legal retention compliance, accounting, or fully audited approvals. For real deployments use an established identity provider, enforce UI and per-resource authorization, use TLS and a managed signing-key lifecycle, and replace demo archive storage and adapt UI grid reads to server-side paging. Do not expose it on a public network or use real personal data. One archive repository process at a time. The app expects an existing Firebird instance and database; there is no SQLite fallback. The example uses estimated annual commission (premium × demo rate), not an insurer quote or accounting entry. Office components may have English toolbars; the surrounding app is German. The Syncfusion license and Firebird password are configuration secrets.

For subsequent local development, stop the database with `docker compose stop` (data retained). Do not use `docker compose down -v` unless you deliberately want to destroy the demo database volume. Back up both the Firebird database and App_Data before any reset.

Official references: [Firebird EF Core provider](https://www.nuget.org/packages/FirebirdSql.EntityFrameworkCore.Firebird/14.0.0), [Firebird Docker image](https://github.com/FirebirdSQL/firebird-docker), [Syncfusion Blazor](https://blazor.syncfusion.com/documentation/getting-started/blazor-web-app).

## Verification on .NET 11

- All five projects built in Debug and Release with SDK 11.0.101 and runtime 11.0.1 on Linux. Both builds reported zero warnings and zero errors.
- The console runner passed 47 checks with a disposable Firebird 5.0.4 database, including the 24 checks available offline.
- The HTTP smoke test passed 78 API and 15 Blazor route checks with temporary credentials and a separate database.
- Chromium loaded the dashboard, all five grids and the new document wizard. MCP checks verified authentication, six reader tools, nine broker tools and a customer search.
- The PowerShell importer was checked with synthetic settings from a ZIP, directory and JSON file. Repeated imports preserved existing user secrets.
- The local tests used HTTP on loopback and a standalone Firebird server. Windows Visual Studio, Docker Compose, HTTPS and licensed Office editing were outside this test run.
