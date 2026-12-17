using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using MaklerDesk.Api;
using MaklerDesk.Application;
using MaklerDesk.Application.Commands;
using MaklerDesk.Application.Queries;
using MaklerDesk.Models;
using Microsoft.AspNetCore.Authorization;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace MaklerDesk.Mcp;

// Requires broker.write: hidden from and rejected for reader tokens.
[McpServerToolType]
[Authorize(Policy = ApiTokenIssuer.WritePolicy)]
public sealed class BrokerWriteTools(ICommandBus commands, IQueryBus queries)
{
    [McpServerTool(Name = "create_task", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("Create a new open task (Aufgabe) for a customer.")]
    public Task<TaskDto> CreateTask(Guid customerId, string title,
        [Description("Due date, yyyy-MM-dd")] DateTime dueDate,
        [Description("Normal, Hoch or Niedrig")] string priority = "Normal",
        string assignee = "Demo-Makler", string notes = "", CancellationToken ct = default)
        => Run(async () =>
        {
            var task = new BrokerTask { CustomerId = customerId, Title = title, DueDate = dueDate.Date,
                Priority = priority, Assignee = assignee, Status = "Offen", Notes = notes };
            var saved = await commands.SendAsync(new CreateRecord<BrokerTask>(task), ct);
            return TaskDto.From(await Load<BrokerTask>(saved.Id, ct));
        });

    [McpServerTool(Name = "set_task_status", ReadOnly = false, Destructive = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Change a task's status. Pass the revision from the last read; a stale revision is rejected.")]
    public Task<TaskDto> SetTaskStatus(Guid taskId, int revision,
        [Description("Offen, In Bearbeitung or Erledigt")] string status, CancellationToken ct = default)
        => Run(async () =>
        {
            var task = await Load<BrokerTask>(taskId, ct);
            task.Status = status;
            task.Revision = revision;
            await commands.SendAsync(new UpdateRecord<BrokerTask>(task), ct);
            return TaskDto.From(await Load<BrokerTask>(taskId, ct));
        });

    [McpServerTool(Name = "set_claim_status", ReadOnly = false, Destructive = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Change a claim's status and optionally the paid amount. Pass the revision from the last read.")]
    public Task<ClaimDto> SetClaimStatus(Guid claimId, int revision,
        [Description("Gemeldet, In Bearbeitung, Warten auf Versicherer, Reguliert or Abgelehnt")] string status,
        [Description("Total paid amount in EUR; omit to keep the current value")] decimal? paidAmount = null,
        CancellationToken ct = default)
        => Run(async () =>
        {
            var claim = await Load<Claim>(claimId, ct);
            claim.Status = status;
            claim.PaidAmount = paidAmount ?? claim.PaidAmount;
            claim.Revision = revision;
            await commands.SendAsync(new UpdateRecord<Claim>(claim), ct);
            return ClaimDto.From(await Load<Claim>(claimId, ct));
        });

    private async Task<T> Load<T>(Guid id, CancellationToken ct) where T : class, IBrokerRecord
        => await queries.AskAsync(new GetRecord<T>(id), ct) ?? throw new RecordNotFoundException("Datensatz nicht gefunden.");

    // Only McpException messages reach the client; everything else stays generic.
    private static async Task<TResult> Run<TResult>(Func<Task<TResult>> action)
    {
        try { return await action(); }
        catch (ValidationException e) { throw new McpException(e.Message); }
        catch (InvalidOperationException e) { throw new McpException(e.Message); } // same as the REST endpoints
    }
}
