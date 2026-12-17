# CQRS walkthrough

CQRS (Command Query Responsibility Segregation) is the separation of operations that change application state from operations that read it. It is not necessarily a distributed system, an event store, or two databases.

## Project dependencies

```mermaid
flowchart LR
  Web["MaklerDesk (API / Blazor)"] --> Infrastructure
  Web --> Application
  Infrastructure --> Application
  Application --> Domain
```

- **Domain** has no application, infrastructure or web reference.
- **Application** depends only on Domain. It owns the handler and persistence contracts; no EF Core, Syncfusion, JWT or ASP.NET dependency.
- **Infrastructure** implements the contracts using Firebird EF Core, the local archive index and .NET DI. It provides the composition registration used by Program.cs.
- **MaklerDesk** is the composition root and presentation project. It references Infrastructure at startup and Application from its endpoint/page adapters. JWT authorization and URL versioning are still at the HTTP boundary.
- **Tests** exercise the same buses and concrete registrations as the app.

## Commands versus queries

| Command (changes state) | Query (reads state only) |
| --- | --- |
| CreateRecord<Customer> | ListRecords<Customer> |
| UpdateRecord<Policy> | GetRecord<Policy> |
| CreateRecord<Claim> | PageRecords<Claim> |
| UpdateRecord<BrokerTask> | ListRecords<BrokerTask> |
| CreateDocument | ListDocuments / PageDocuments |
| AddDocumentVersion | GetDocument / ReadDocumentVersion |
| ChangeDocumentStatus | GetDocument |
| LinkDocument / UnlinkDocument | ListDocumentLinks |

The generic business record messages are registered for exactly Customer, Policy, Claim and BrokerTask. Command and query messages have different marker interfaces and separate dispatch methods. Application commands are strongly typed; HTTP request/response DTOs remain separate. For teaching simplicity, query rows and command input fields reuse the domain model classes; queries return **detached** snapshots, not tracked live entities. Read models could later become projections with their own DTOs, SQL and indexes independently of the write model.

## Example: create a customer

A caller with permission can execute:

```csharp
var customer = new Customer
{
    Number = "K-DEMO-001",
    Name = "Example customer",
    Type = "Privatkunde",
    Status = "Aktiv"
};
RecordSaved result = await commands.SendAsync(new CreateRecord<Customer>(customer), ct);
Customer? saved = await queries.AskAsync(new GetRecord<Customer>(result.Id), ct);
```

The command returns the ID and committed revision, not a tracked EF entity. The query loads a fresh representation.

Application/Commands/BrokerCommands.cs:

```csharp
public sealed record CreateRecord<T>(T Record) : ICommand<RecordSaved>
    where T : class, IBrokerRecord;

public sealed class CreateRecordHandler<T>(IBrokerWriteStore writer)
    : CommandHandler<CreateRecord<T>, RecordSaved> where T : class, IBrokerRecord
{
    public override Task<RecordSaved> HandleAsync(CreateRecord<T> command, CancellationToken ct)
    {
        if (command.Record.Revision != 0)
            throw new ValidationException("Revision muss bei Erstellung 0 sein.");
        Validator.ValidateObject(command.Record, new ValidationContext(command.Record), true);
        return writer.CreateAsync(command.Record, ct);
    }
}
```

Request flow for POST /api/v2/customers:

1. ASP.NET validates the JWT and authorization policy `broker.write`; version routing selects v2.
2. The HTTP adapter maps CustomerWrite to a domain form, assigns an ID and revision 0, and dispatches CreateRecord<Customer>.
3. The bus opens a fresh scope and resolves the keyed command handler.
4. The handler validates data annotations and create intent. The write repository uses a fresh EF Core DbContext, enforces status/relationships/uniqueness, and commits revision 1. EF SaveChanges is the unit of work.
5. The endpoint dispatches GetRecord<Customer>, maps the detached representation to CustomerDto, and returns HTTP 201 and a Location header.

For PUT, UpdateRecord is distinct. A missing target gives 404; stale revisions give 409; no implicit upsert is possible. EF's concurrency token protects the gap between the initial read and write.

## Example: query a Firebird page

```csharp
var page = await queries.AskAsync(new PageRecords<Customer>(Page: 1, PageSize: 20), ct);
```

Handler:

```csharp
public sealed class PageRecordsHandler<T>(IBrokerReadStore reader)
    : QueryHandler<PageRecords<T>, PageResult<T>> where T : class, IBrokerRecord
{
    public override Task<PageResult<T>> HandleAsync(PageRecords<T> q, CancellationToken ct)
    {
        Paging.Validate(q.Page, q.PageSize);
        return reader.PageAsync<T>(q.Page, q.PageSize, ct);
    }
}
```

The read repository constructs a no-tracking query and runs CountAsync and Skip/Take against Firebird with a stable primary/secondary sort. Details use a server-side ID filter, not an all-record scan in application memory. A count and page are two SQL statements; the demo does not promise a consistent snapshot across concurrent writes. V1 and Blazor grids still use unpaged lists due to their existing contracts. Documents are paginated in memory because the JSON index is local.

## Dispatch and lifetime

CqrsRegistration.cs contains explicit, typed keyed registrations. Each bus creates a fresh DI scope for exactly one dispatch. Its handler receives only the port it needs (LinkDocument additionally reads the archive's existence to validate the link). Each Firebird operation creates and disposes its own context. This prevents a long-lived Blazor circuit from keeping a context alive or sharing one across simultaneous operations. Cancellation flows from HTTP requests through handlers to EF calls. Archive operations honor cancellation before obtaining the index lock, then complete file/index commits without request cancellation to avoid partial changes.

## Extend the sample

For a new use case:

1. Define a record implementing ICommand<TResult> or IQuery<TResult> in Application.
2. Implement the corresponding typed CommandHandler or QueryHandler and inject the required port.
3. Add a port method and store implementation if the existing queries/writes do not cover the operation.
4. Register the new message and handler in Infrastructure/CqrsRegistration.cs.
5. Dispatch it from a Blazor page or the versioned API. Keep JWT authorization on new API routes, and use write permission for mutations.
6. Write handler tests with fake port implementations plus integration tests using the real dispatcher and Firebird.

This sample intentionally does not need MediatR, MassTransit, Kafka, an outbox, or an additional read database. If eventual-consistency projections or audit events become a requirement, add those explicitly rather than calling ordinary CRUD tables event sourcing.

## Important boundaries

One Firebird database serves both paths; committed relational changes are immediately queryable. The archive index/binaries remain separate local files, and links are stored in Firebird. There is no distributed transaction across Firebird and the archive. Back up both. JWT secures the APIs; the local-only Blazor UI is still not authenticated, so these application handlers are not suitable for exposure outside the existing loopback demo. No new authentication claims are invented by the dispatch layer.
