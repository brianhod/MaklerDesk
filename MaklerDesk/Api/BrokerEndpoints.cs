using Asp.Versioning;
using System.ComponentModel.DataAnnotations;
using MaklerDesk.Models;
using MaklerDesk.Application;
using MaklerDesk.Application.Commands;
using MaklerDesk.Application.Queries;
using Microsoft.AspNetCore.Mvc;

namespace MaklerDesk.Api;

public static class BrokerEndpoints
{
    private static readonly ApiVersion V1 = new(1, 0);
    private static readonly ApiVersion V2 = new(2, 0);

    public static void Register(WebApplication app)
    {
        var versions = app.NewApiVersionSet().HasApiVersion(V1).HasApiVersion(V2).ReportApiVersions().Build();
        var api = app.MapGroup("/api/v{version:apiVersion}")
            .WithApiVersionSet(versions).RequireAuthorization(ApiTokenIssuer.ReadPolicy);

        api.MapPost("/auth/token", ApiTokenIssuer.Token)
            .AllowAnonymous().RequireRateLimiting("token").MapToApiVersion(V1).MapToApiVersion(V2);

        api.MapGet("/customers", async (IQueryBus q, CancellationToken ct) => (await q.AskAsync(new ListRecords<Customer>(), ct)).Select(c => new { c.Id, c.Number, c.Name, c.Type, c.Status })).MapToApiVersion(V1);
        api.MapGet("/policies", async (IQueryBus q, CancellationToken ct) => (await q.AskAsync(new ListRecords<Policy>(), ct)).Select(p => new { p.Id, p.Number, p.CustomerId, p.CustomerName, p.Product, p.Insurer, p.AnnualPremium, p.RenewalDate, p.Status })).MapToApiVersion(V1);
        api.MapGet("/claims", async (IQueryBus q, CancellationToken ct) => (await q.AskAsync(new ListRecords<Claim>(), ct)).Select(c => new { c.Id, c.Number, c.PolicyId, c.Title, c.EstimatedLoss, c.PaidAmount, c.Status })).MapToApiVersion(V1);
        api.MapGet("/tasks", async (IQueryBus q, CancellationToken ct) => (await q.AskAsync(new ListRecords<BrokerTask>(), ct)).Select(t => new { t.Id, t.CustomerId, t.Title, t.DueDate, t.Priority, t.Status })).MapToApiVersion(V1);
        MapCrud<Customer, CustomerWrite, CustomerDto>(api, "customers", w => w.ToEntity(), CustomerDto.From);
        MapCrud<Policy, PolicyWrite, PolicyDto>(api, "policies", w => w.ToEntity(), PolicyDto.From);
        MapCrud<Claim, ClaimWrite, ClaimDto>(api, "claims", w => w.ToEntity(), ClaimDto.From);
        MapCrud<BrokerTask, TaskWrite, TaskDto>(api, "tasks", w => w.ToEntity(), TaskDto.From);

        api.MapGet("/documents", async (IQueryBus q, CancellationToken ct) => (await q.AskAsync(new ListDocuments(), ct)).Select(d => new { d.Id, d.Reference, d.Title, d.Type, d.Status, d.Version, d.UpdatedAt })).MapToApiVersion(V1);
        api.MapGet("/documents", async (IQueryBus q, int? page, int? pageSize, CancellationToken ct) =>
        {
            try
            {
                return Page(await q.AskAsync(new PageDocuments(page ?? 1, pageSize ?? 20), ct),
                    d => new { d.Id, d.Reference, d.Title, d.Category, d.FileName, d.Type, d.Status, d.Version, d.UpdatedAt });
            }
            catch (ArgumentOutOfRangeException) { return InvalidPage(); }
        }).MapToApiVersion(V2);
        api.MapGet("/documents/{id:guid}", async (Guid id, IQueryBus q, CancellationToken ct) =>
        {
            var d = await q.AskAsync(new GetDocument(id), ct);
            return d is null ? Results.NotFound() : Results.Ok(d);
        }).MapToApiVersion(V2);
        api.MapGet("/documents/{id:guid}/versions/{revision:int}/download", async (Guid id, int revision, IQueryBus q, CancellationToken ct) =>
        {
            var file = await q.AskAsync(new ReadDocumentVersion(id, revision), ct);
            return file is null ? Results.NotFound() : Results.File(file.Value.Bytes, file.Value.ContentType, file.Value.FileName);
        }).MapToApiVersion(V1).MapToApiVersion(V2);
        api.MapPut("/documents/{id:guid}/association", async (Guid id, LinkWrite dto, ICommandBus commands, CancellationToken ct) =>
        {
            try { await commands.SendAsync(new LinkDocument(id, dto.CustomerId, dto.PolicyId, dto.ClaimId), ct); return Results.NoContent(); }
            catch (RecordNotFoundException) { return Results.NotFound(); }
            catch (BrokerConflictException e) { return Results.Problem(statusCode: 409, title: "Conflict", detail: e.Message); }
            catch (InvalidOperationException e) { return Results.Problem(statusCode: 400, title: "Invalid document association", detail: e.Message); }
        }).MapToApiVersion(V2).RequireAuthorization(ApiTokenIssuer.WritePolicy);
    }

    private static IResult InvalidPage() => Results.Problem(statusCode: 400, title: "page must be >= 1; pageSize must be between 1 and 100.");
    private static IResult Page<T, TDto>(PageResult<T> result, Func<T, TDto> map)
        => Results.Ok(new PageResponse<TDto>(result.Items.Select(map).ToList(), result.Page, result.PageSize, result.Total));

    private static void MapCrud<T, TWrite, TDto>(RouteGroupBuilder api, string path, Func<TWrite, T> convert, Func<T, TDto> map) where T : class, IBrokerRecord where TWrite : class, IWriteRequest
    {
        api.MapGet($"/{path}", async (int? page, int? pageSize, [FromServices] IQueryBus q, CancellationToken ct) =>
        {
            try { return Page(await q.AskAsync(new PageRecords<T>(page ?? 1, pageSize ?? 20), ct), map); }
            catch (ArgumentOutOfRangeException) { return InvalidPage(); }
        }).MapToApiVersion(V2);

        api.MapGet($"/{path}/{{id:guid}}", async (Guid id, [FromServices] IQueryBus q, CancellationToken ct) =>
        {
            var row = await q.AskAsync(new GetRecord<T>(id), ct);
            return row is null ? Results.NotFound() : Results.Ok(map(row));
        }).MapToApiVersion(V2);

        api.MapPost($"/{path}", async ([FromBody] TWrite dto, [FromServices] ICommandBus commands, [FromServices] IQueryBus q, CancellationToken ct) =>
        {
            if (dto.Revision is not (null or 0)) return Results.Problem(statusCode: 400, title: "Revision must be omitted or zero for creation.");
            var row = convert(dto);
            row.Id = Guid.NewGuid(); row.Revision = 0;

            try
            {
                var result = await commands.SendAsync(new CreateRecord<T>(row), ct);
                var saved = await q.AskAsync(new GetRecord<T>(result.Id), ct);
                return saved is null ? Results.NotFound() : Results.Created($"/api/v2/{path}/{result.Id}", map(saved));
            }
            catch (ValidationException e) { return Results.Problem(statusCode: 400, title: "Validation failed", detail: e.Message); }
            catch (BrokerConflictException e) { return Results.Problem(statusCode: 409, title: "Conflict", detail: e.Message); }
            catch (InvalidOperationException e) { return Results.Problem(statusCode: 400, title: "Invalid record", detail: e.Message); }

        }).MapToApiVersion(V2).RequireAuthorization(ApiTokenIssuer.WritePolicy);

        api.MapPut($"/{path}/{{id:guid}}", async (Guid id, [FromBody] TWrite dto, [FromServices] ICommandBus commands, [FromServices] IQueryBus q, CancellationToken ct) =>
        {
            if (dto.Revision is null or < 1) return Results.Problem(statusCode: 400, title: "Current revision is required.");
            var row = convert(dto);
            row.Id = id; row.Revision = dto.Revision.Value;
            try
            {
                var result = await commands.SendAsync(new UpdateRecord<T>(row), ct);
                var saved = await q.AskAsync(new GetRecord<T>(result.Id), ct);
                return saved is null ? Results.NotFound() : Results.Ok(map(saved));
            }
            catch (RecordNotFoundException) { return Results.NotFound(); }
            catch (ValidationException e) { return Results.Problem(statusCode: 400, title: "Validation failed", detail: e.Message); }
            catch (BrokerConflictException e) { return Results.Problem(statusCode: 409, title: "Conflict", detail: e.Message); }
            catch (InvalidOperationException e) { return Results.Problem(statusCode: 400, title: "Invalid record", detail: e.Message); }
        }).MapToApiVersion(V2).RequireAuthorization(ApiTokenIssuer.WritePolicy);
    }
}
