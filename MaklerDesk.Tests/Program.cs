using MaklerDesk.Models;
using MaklerDesk.Data;
using Microsoft.EntityFrameworkCore;
using MaklerDesk.Application;
using MaklerDesk.Application.Commands;
using MaklerDesk.Application.Queries;
using MaklerDesk.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;

var source = Path.GetFullPath(args.Length == 0 ? "MaklerDesk" : args[0]);
var root = Path.Combine(Path.GetTempPath(), "MaklerDesk-test-" + Guid.NewGuid().ToString("N"));
var env = new TestEnv { ContentRootPath = source };
var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Archive:Path"] = root }).Build();
try
{
    FirebirdDatabaseInitializer.Initialize();
    var testConnection = Environment.GetEnvironmentVariable("MAKLERDESK_TEST_FIREBIRD");
    var connection = testConnection ?? "Database=offline.fdb;DataSource=127.0.0.1;Dialect=3;Charset=UTF8;";
    ServiceProvider BuildProvider()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IWebHostEnvironment>(env);
        services.AddSingleton<IConfiguration>(config);
        services.AddMaklerDeskCqrs(connection);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }
    await using var provider = BuildProvider();
    await provider.InitializeMaklerDeskAsync(initializeDatabase: false);
    var commands = provider.GetRequiredService<ICommandBus>();
    var queries = provider.GetRequiredService<IQueryBus>();
    var initial = await queries.AskAsync(new ListDocuments());
    Check(initial.Count == 6, "Six original sample documents seeded");
    foreach (var doc in initial)
    {
        var file = await queries.AskAsync(new ReadDocumentVersion(doc.Id, 1));
        Check(file is not null && file.Value.Bytes.Length > 0, "Sample readable: " + doc.FileName);
        ArchiveFileValidator.ValidateFile(doc.Extension, file!.Value.Bytes);
    }

    var pdf = await File.ReadAllBytesAsync(Path.Combine(source, "SampleData", "Versicherungsschein.pdf"));
    var request = new NewDocument("Test document", "Bericht", "IT", "Test User", "");
    var created = await commands.SendAsync(new CreateDocument(request, "test.pdf", pdf));
    Check(created.Status == "Entwurf" && created.Version == 1, "Document creation");
    Check((await queries.AskAsync(new ListDocuments())).Count == 7, "New document appears in list");
    await commands.SendAsync(new ChangeDocumentStatus(created.Id, "Freigegeben"));
    var v2 = await commands.SendAsync(new AddDocumentVersion(created.Id, 1, pdf));
    Check(v2.Version == 2 && v2.Status == "Entwurf", "New revision resets approval");
    await ExpectError(async () => await commands.SendAsync(new AddDocumentVersion(created.Id, 1, pdf)), "Stale edit rejected");
    Check((await queries.AskAsync(new ReadDocumentVersion(created.Id, 1)))!.Value.Bytes.SequenceEqual(pdf), "Old revision preserved");
    Check((await queries.AskAsync(new ReadDocumentVersion(created.Id, 2)))!.Value.Bytes.SequenceEqual(pdf), "New revision saved");
    await ExpectError(async () => await commands.SendAsync(new CreateDocument(request, "invalid.pdf", [1, 2, 3])), "Invalid file rejected");
    await commands.SendAsync(new ChangeDocumentStatus(created.Id, "Archiviert"));
    await ExpectError(async () => await commands.SendAsync(new AddDocumentVersion(created.Id, 2, pdf)), "Archived record rejects edits");
    await using var reopened = BuildProvider();
    await reopened.InitializeMaklerDeskAsync(initializeDatabase: false);
    var reopenedQueries = reopened.GetRequiredService<IQueryBus>();
    var persisted = await reopenedQueries.AskAsync(new GetDocument(created.Id));
    Check(persisted is { Version: 2, Status: "Archiviert" }, "Persistence after repository restart");
    Check(await reopenedQueries.AskAsync(new ReadDocumentVersion(Guid.NewGuid(), 1)) is null, "Unknown download returns null");
    var docPage = await queries.AskAsync(new PageDocuments(2, 2));
    Check(docPage.Page == 2 && docPage.Items.Count == 2 && docPage.Total == 7, "Archive page query dispatched");
    using var canceled = new CancellationTokenSource();
    canceled.Cancel();
    try { await queries.AskAsync(new ListDocuments(), canceled.Token); Check(false, "Cancellation"); }
    catch (OperationCanceledException) { Check(true, "Query cancellation propagated"); }
    try { await commands.SendAsync(new ChangeDocumentStatus(created.Id, "Entwurf"), canceled.Token); Check(false, "Command cancellation"); }
    catch (OperationCanceledException) { Check(true, "Command cancellation propagated"); }
    Check((await queries.AskAsync(new GetDocument(created.Id)))!.Status == "Archiviert", "Canceled command made no write");
    Console.WriteLine("All archive CQRS checks passed.");

    var options = new DbContextOptionsBuilder<BrokerDbContext>()
        .UseFirebird(connection).Options;

    await using (var context = new BrokerDbContext(options))
    {
        Check(context.Database.ProviderName!.Contains("Firebird"), "Firebird provider is configured");
        var schema = context.Database.GenerateCreateScript();

        Check(schema.Contains("Customers", StringComparison.OrdinalIgnoreCase) && schema.Contains("FOREIGN KEY", StringComparison.OrdinalIgnoreCase), "Firebird relational schema generated");

        var query = context.Claims.Include(x => x.Policy).ThenInclude(x => x!.Customer).ToQueryString();

        Check(query.Contains("JOIN", StringComparison.OrdinalIgnoreCase), "Firebird query translation");

        var schemaPath = Environment.GetEnvironmentVariable("MAKLERDESK_SCHEMA_OUTPUT");

        if (!string.IsNullOrWhiteSpace(schemaPath)) await File.WriteAllTextAsync(schemaPath, schema);
    }

    if (!string.IsNullOrWhiteSpace(testConnection))
    {
        await provider.InitializeMaklerDeskAsync();
        Check((await queries.AskAsync(new ListRecords<Customer>())).Count == 6, "Firebird seed customers");
        Check((await queries.AskAsync(new ListRecords<Policy>())).Count == 8, "Firebird seed policies");
        Check((await queries.AskAsync(new ListRecords<Claim>())).Count == 4, "Firebird seed claims");
        Check((await queries.AskAsync(new ListRecords<BrokerTask>())).Count == 6, "Firebird seed tasks");
        var customer = new Customer { Number = "TEST-" + Guid.NewGuid().ToString("N")[..8], Name = "Test Kunde" };
        var result = await commands.SendAsync(new CreateRecord<Customer>(customer));
        Check(result.Id == customer.Id && result.Revision == 1, "Create command returns ID and revision");
        var persistedCustomer = (await queries.AskAsync(new GetRecord<Customer>(customer.Id)))!;
        Check(persistedCustomer.Revision == 1, "Customer insert");
        var stale = (await queries.AskAsync(new ListRecords<Customer>())).Single(x => x.Id == customer.Id);
        persistedCustomer.Name = "Test Kunde geändert";
        Check((await queries.AskAsync(new GetRecord<Customer>(customer.Id)))!.Name == "Test Kunde", "Detached query data cannot change persistence");
        var updated = await commands.SendAsync(new UpdateRecord<Customer>(persistedCustomer));
        Check(updated.Revision == 2, "Update command returns new revision");
        await ExpectError(async () => await commands.SendAsync(new UpdateRecord<Customer>(stale)), "Stale customer update rejected");
        Check((await queries.AskAsync(new ListRecords<Customer>())).Single(x => x.Id == customer.Id).Revision == 2, "Customer update");
        var policy = new Policy { Number = "TEST-" + Guid.NewGuid().ToString("N")[..8], CustomerId = customer.Id, Insurer = "Demo", AnnualPremium = 1200, CommissionRate = 12.5m, Status = "Aktiv" };
        await commands.SendAsync(new CreateRecord<Policy>(policy));
        Check((await queries.AskAsync(new ListRecords<Policy>())).Single(x => x.Id == policy.Id).EstimatedCommission == 150m, "Policy relationship and decimal precision");
        var claim = new Claim { Number = "TEST-" + Guid.NewGuid().ToString("N")[..8], PolicyId = policy.Id, Title = "Test Schaden", EstimatedLoss = 400m };
        await commands.SendAsync(new CreateRecord<Claim>(claim));
        Check((await queries.AskAsync(new ListRecords<Claim>())).Single(x => x.Id == claim.Id).CustomerName == "Test Kunde geändert", "Claim customer via policy");
        var task = new BrokerTask { CustomerId = customer.Id, Title = "Test Aufgabe" };
        await commands.SendAsync(new CreateRecord<BrokerTask>(task));
        Check((await queries.AskAsync(new ListRecords<BrokerTask>())).Any(x => x.Id == task.Id), "Task inserted");
        await ExpectError(async () => await commands.SendAsync(new LinkDocument(created.Id, Guid.NewGuid(), policy.Id, claim.Id)), "Invalid document link rejected");
        await commands.SendAsync(new LinkDocument(created.Id, customer.Id, policy.Id, claim.Id));
        Check((await queries.AskAsync(new ListDocumentLinks(customer.Id))).Any(x => x.DocumentId == created.Id), "Document linked");
        await commands.SendAsync(new UnlinkDocument(created.Id));
        Check(!(await queries.AskAsync(new ListDocumentLinks(customer.Id))).Any(x => x.DocumentId == created.Id), "Document unlinked");
        await ExpectError(async () => await commands.SendAsync(new CreateRecord<Customer>(customer)), "Duplicate create cannot overwrite");
        await ExpectError(async () => await commands.SendAsync(new UpdateRecord<Customer>(new Customer { Number = "MISSING", Name = "Missing", Revision = 1 })), "Update missing ID cannot insert");
        Check(await queries.AskAsync(new GetRecord<Customer>(Guid.NewGuid())) is null, "Missing detail query returns null");
        var first = await queries.AskAsync(new PageRecords<Customer>(1, 2));
        var second = await queries.AskAsync(new PageRecords<Customer>(2, 2));
        Check(first.Total == 7 && second.Total == 7 && first.Items.Count == 2 && second.Items.Count == 2 && !first.Items.Select(x => x.Id).Intersect(second.Items.Select(x => x.Id)).Any(), "SQL-backed paging with no duplicate IDs");
        Check((await queries.AskAsync(new PageRecords<Customer>(int.MaxValue, 100))).Items.Count == 0, "Large page safely returns empty");
        try { await queries.AskAsync(new PageRecords<Customer>(1, 101)); Check(false, "Page guard"); }
        catch (ArgumentOutOfRangeException) { Check(true, "Invalid page rejected before read"); }
        await ExpectError(async () => await commands.SendAsync(new LinkDocument(Guid.NewGuid(), customer.Id, policy.Id, claim.Id)), "Link command rejects nonexistent document");
        Console.WriteLine("All Firebird CQRS integration checks passed.");
    }
    else Console.WriteLine("Firebird integration checks skipped. Set MAKLERDESK_TEST_FIREBIRD to a dedicated empty database.");

}
finally { if (Directory.Exists(root)) Directory.Delete(root, true); }

static void Check(bool success, string reason)
{
    if (!success) throw new Exception("FAIL: " + reason);
    Console.WriteLine("PASS: " + reason);
}
static async Task ExpectError(Func<Task> action, string reason)
{
    try { await action(); }
    catch (InvalidOperationException) { Check(true, reason); return; }
    Check(false, reason);
}

sealed class TestEnv : IWebHostEnvironment
{
    public string ApplicationName { get; set; } = "MaklerDesk.Tests";
    public string EnvironmentName { get; set; } = "Development";
    public string WebRootPath { get; set; } = "";
    public string ContentRootPath { get; set; } = "";
    public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
}

