using MaklerDesk.Models;
namespace MaklerDesk.Application.Queries;

public sealed record ListDocuments : IQuery<List<ArchiveDocument>>;
public sealed record GetDocument(Guid Id) : IQuery<ArchiveDocument?>;
public sealed record ReadDocumentVersion(Guid Id, int Version) : IQuery<ArchiveFile?>;
public sealed record PageDocuments(int Page = 1, int PageSize = 20) : IQuery<PageResult<ArchiveDocument>>;

public sealed class ListDocumentsHandler(IArchiveReadStore reader) : QueryHandler<ListDocuments, List<ArchiveDocument>>
{
    public override Task<List<ArchiveDocument>> HandleAsync(ListDocuments q, CancellationToken ct) => reader.ListAsync(ct);
}
public sealed class GetDocumentHandler(IArchiveReadStore reader) : QueryHandler<GetDocument, ArchiveDocument?>
{
    public override Task<ArchiveDocument?> HandleAsync(GetDocument q, CancellationToken ct) => reader.FindAsync(q.Id, ct);
}
public sealed class ReadDocumentVersionHandler(IArchiveReadStore reader) : QueryHandler<ReadDocumentVersion, ArchiveFile?>
{
    public override Task<ArchiveFile?> HandleAsync(ReadDocumentVersion q, CancellationToken ct) => reader.ReadVersionAsync(q.Id, q.Version, ct);
}
public sealed class PageDocumentsHandler(IArchiveReadStore reader) : QueryHandler<PageDocuments, PageResult<ArchiveDocument>>
{
    public override async Task<PageResult<ArchiveDocument>> HandleAsync(PageDocuments q, CancellationToken ct)
    {
        Paging.Validate(q.Page, q.PageSize);
        var rows = await reader.ListAsync(ct);
        var offset = Paging.Offset(q.Page, q.PageSize);
        return new(offset >= rows.Count ? [] : rows.Skip((int)offset).Take(q.PageSize).ToList(), q.Page, q.PageSize, rows.Count);
    }
}
