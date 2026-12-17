using MaklerDesk.Models;

namespace MaklerDesk.Application;

public interface IBrokerReadStore
{
    Task<List<T>> ListAsync<T>(CancellationToken ct) where T : class, IBrokerRecord;
    Task<T?> FindAsync<T>(Guid id, CancellationToken ct) where T : class, IBrokerRecord;
    Task<PageResult<T>> PageAsync<T>(int page, int pageSize, CancellationToken ct) where T : class, IBrokerRecord;
    Task<List<DocumentLink>> LinksAsync(Guid? customerId, CancellationToken ct);
}
public interface IBrokerWriteStore
{
    Task<RecordSaved> CreateAsync<T>(T record, CancellationToken ct) where T : class, IBrokerRecord;
    Task<RecordSaved> UpdateAsync<T>(T record, CancellationToken ct) where T : class, IBrokerRecord;
    Task LinkDocumentAsync(Guid documentId, Guid customerId, Guid? policyId, Guid? claimId, CancellationToken ct);
    Task UnlinkDocumentAsync(Guid documentId, CancellationToken ct);
}
public interface IArchiveReadStore
{
    Task<List<ArchiveDocument>> ListAsync(CancellationToken ct);
    Task<ArchiveDocument?> FindAsync(Guid id, CancellationToken ct);
    Task<ArchiveFile?> ReadVersionAsync(Guid id, int version, CancellationToken ct);
}
public interface IArchiveWriteStore
{
    Task<ArchiveDocument> CreateAsync(NewDocument request, string fileName, byte[] bytes, CancellationToken ct);
    Task<ArchiveDocument> AddVersionAsync(Guid id, int expectedVersion, byte[] bytes, CancellationToken ct);
    Task<ArchiveDocument> UpdateStatusAsync(Guid id, string status, CancellationToken ct);
}

public sealed record RecordSaved(Guid Id, int Revision);
public sealed record PageResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int Total);
public static class Paging
{
    public static void Validate(int page, int pageSize)
    {
        if (page < 1 || pageSize is < 1 or > 100)
            throw new ArgumentOutOfRangeException(nameof(page), "page must be >= 1; pageSize must be between 1 and 100.");
    }
    public static long Offset(int page, int pageSize) => ((long)page - 1) * pageSize;
}
