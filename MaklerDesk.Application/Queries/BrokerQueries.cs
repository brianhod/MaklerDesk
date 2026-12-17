using MaklerDesk.Models;
namespace MaklerDesk.Application.Queries;

public sealed record ListRecords<T> : IQuery<List<T>> where T : class, IBrokerRecord;
public sealed record GetRecord<T>(Guid Id) : IQuery<T?> where T : class, IBrokerRecord;
public sealed record PageRecords<T>(int Page = 1, int PageSize = 20) : IQuery<PageResult<T>> where T : class, IBrokerRecord;
public sealed record ListDocumentLinks(Guid? CustomerId = null) : IQuery<List<DocumentLink>>;

public sealed class ListRecordsHandler<T>(IBrokerReadStore reader) : QueryHandler<ListRecords<T>, List<T>> where T : class, IBrokerRecord
{
    public override Task<List<T>> HandleAsync(ListRecords<T> q, CancellationToken ct) => reader.ListAsync<T>(ct);
}
public sealed class GetRecordHandler<T>(IBrokerReadStore reader) : QueryHandler<GetRecord<T>, T?> where T : class, IBrokerRecord
{
    public override Task<T?> HandleAsync(GetRecord<T> q, CancellationToken ct) => reader.FindAsync<T>(q.Id, ct);
}
public sealed class PageRecordsHandler<T>(IBrokerReadStore reader) : QueryHandler<PageRecords<T>, PageResult<T>> where T : class, IBrokerRecord
{
    public override Task<PageResult<T>> HandleAsync(PageRecords<T> q, CancellationToken ct)
    {
        Paging.Validate(q.Page, q.PageSize);
        return reader.PageAsync<T>(q.Page, q.PageSize, ct);
    }
}
public sealed class ListDocumentLinksHandler(IBrokerReadStore reader) : QueryHandler<ListDocumentLinks, List<DocumentLink>>
{
    public override Task<List<DocumentLink>> HandleAsync(ListDocumentLinks q, CancellationToken ct) => reader.LinksAsync(q.CustomerId, ct);
}
