using System.ComponentModel;
using MaklerDesk.Api;
using MaklerDesk.Application;
using MaklerDesk.Application.Queries;
using MaklerDesk.Models;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace MaklerDesk.Mcp;

public sealed record CustomerHit(Guid Id, string Number, string Name, string Type, string Status);

public sealed record DocumentHit(
    Guid Id,
    string Reference,
    string Title,
    string Category,
    string Status,
    string FileName,
    int Version,
    DateTime UpdatedAt);

public sealed record ToolList<T>(IReadOnlyList<T> Items, int Total);

public sealed record CustomerOverview(
    CustomerDto Customer,
    IReadOnlyList<PolicyDto> Policies,
    IReadOnlyList<ClaimDto> Claims,
    IReadOnlyList<TaskDto> Tasks,
    IReadOnlyList<DocumentHit> Documents);


[McpServerToolType]
public sealed class BrokerReadTools(IQueryBus queries)
{
    private const int MaxItems = 50;

    [McpServerTool(Name = "search_customers", ReadOnly = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Find customers (Kunden) by part of their name or customer number. Returns ids for other tools.")]
    public async Task<ToolList<CustomerHit>> SearchCustomers(
        [Description("Part of name or number; omit to list all")]
        string? text = null,
        [Description("Aktiv, Interessent or Inaktiv")]
        string? status = null,
        CancellationToken ct = default)
    {
        var rows = await queries.AskAsync(new ListRecords<Customer>(), ct);
        return Limit(rows.Where(c => Matches(text, c.Name, c.Number) && Is(status, c.Status)).Select(c => new CustomerHit(c.Id, c.Number, c.Name, c.Type, c.Status)));
    }

    [McpServerTool(Name = "get_customer_overview", ReadOnly = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Full customer file (Kundenakte): contact data, policies, claims, tasks and linked document metadata.")]
    public async Task<CustomerOverview> GetCustomerOverview(Guid customerId, CancellationToken ct = default)
    {
        var customer = await queries.AskAsync(new GetRecord<Customer>(customerId), ct) ?? throw new McpException("Customer not found. Use search_customers to get a valid id.");
        var policies = (await queries.AskAsync(new ListRecords<Policy>(), ct)).Where(p => p.CustomerId == customerId).ToList();
        var policyIds = policies.Select(p => p.Id).ToHashSet();
        var claims = (await queries.AskAsync(new ListRecords<Claim>(), ct)).Where(c => policyIds.Contains(c.PolicyId));
        var tasks = (await queries.AskAsync(new ListRecords<BrokerTask>(), ct)).Where(t => t.CustomerId == customerId);
        var linked = (await queries.AskAsync(new ListDocumentLinks(customerId), ct)).Select(l => l.DocumentId).ToHashSet();
        var documents = (await queries.AskAsync(new ListDocuments(), ct)).Where(d => linked.Contains(d.Id));

        return new(CustomerDto.From(customer), policies.Select(PolicyDto.From).ToList(),
            claims.Select(ClaimDto.From).ToList(),
            tasks.Select(TaskDto.From).ToList(), documents.Select(Hit).ToList());
    }

    [McpServerTool(Name = "list_policies", ReadOnly = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("List insurance policies (Verträge), ordered by renewal date.")]
    public async Task<ToolList<PolicyDto>> ListPolicies(
        [Description("Aktiv, Angebot, Gekündigt or Abgelaufen")]
        string? status = null,
        [Description("Only policies renewing between today and this many days ahead")]
        int? renewingWithinDays = null,
        CancellationToken ct = default)
    {
        if (renewingWithinDays is < 0 or > 3650)
            throw new McpException("renewingWithinDays must be between 0 and 3650.");
        var rows = await queries.AskAsync(new ListRecords<Policy>(), ct);
        return Limit(rows.Where(p => Is(status, p.Status) && (renewingWithinDays is not int days ||
                                                              (p.RenewalDate.Date >= DateTime.Today &&
                                                               p.RenewalDate.Date <= DateTime.Today.AddDays(days))))
            .Select(PolicyDto.From));
    }

    [McpServerTool(Name = "list_claims", ReadOnly = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("List claims (Schäden), newest report first.")]
    public async Task<ToolList<ClaimDto>> ListClaims(bool openOnly = true, CancellationToken ct = default)
    {
        var rows = await queries.AskAsync(new ListRecords<Claim>(), ct);
        return Limit(rows.Where(c => !openOnly || c.IsOpen).Select(ClaimDto.From));
    }

    [McpServerTool(Name = "list_tasks", ReadOnly = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("List tasks (Aufgaben), ordered by due date.")]
    public async Task<ToolList<TaskDto>> ListTasks(bool openOnly = true, bool overdueOnly = false,
        CancellationToken ct = default)
    {
        var rows = await queries.AskAsync(new ListRecords<BrokerTask>(), ct);
        return Limit(rows.Where(t => (!openOnly || t.Status != "Erledigt") && (!overdueOnly || t.IsOverdue))
            .Select(TaskDto.From));
    }

    [McpServerTool(Name = "search_documents", ReadOnly = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Search document archive metadata by title, reference or file name. File contents are not exposed.")]
    public async Task<ToolList<DocumentHit>> SearchDocuments(string? text = null,
        [Description("Entwurf, In Prüfung, Freigegeben or Archiviert")]
        string? status = null,
        CancellationToken ct = default)
    {
        var rows = await queries.AskAsync(new ListDocuments(), ct);
        return Limit(rows.Where(d => Matches(text, d.Title, d.Reference, d.FileName) && Is(status, d.Status))
            .Select(Hit));
    }

    private static DocumentHit Hit(ArchiveDocument d) =>
        new(d.Id, d.Reference, d.Title, d.Category, d.Status, d.FileName, d.Version, d.UpdatedAt);

    private static bool Matches(string? text, params string[] fields) =>
        string.IsNullOrWhiteSpace(text) || fields.Any(f => f.Contains(text.Trim(), StringComparison.OrdinalIgnoreCase));

    private static bool Is(string? wanted, string actual) =>
        string.IsNullOrWhiteSpace(wanted) || string.Equals(wanted.Trim(), actual, StringComparison.OrdinalIgnoreCase);

    private static ToolList<T> Limit<T>(IEnumerable<T> rows)
    {
        var all = rows.ToList();
        return new(all.Take(MaxItems).ToList(), all.Count);
    }
}