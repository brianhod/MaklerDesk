using MaklerDesk.Models;
namespace MaklerDesk.Application.Commands;

public sealed record CreateDocument(NewDocument Metadata, string FileName, byte[] Bytes) : ICommand<ArchiveDocument>;
public sealed record AddDocumentVersion(Guid Id, int ExpectedVersion, byte[] Bytes) : ICommand<ArchiveDocument>;
public sealed record ChangeDocumentStatus(Guid Id, string Status) : ICommand<ArchiveDocument>;

public sealed class CreateDocumentHandler(IArchiveWriteStore writer) : CommandHandler<CreateDocument, ArchiveDocument>
{
    public override Task<ArchiveDocument> HandleAsync(CreateDocument c, CancellationToken ct)
        => writer.CreateAsync(c.Metadata, c.FileName, c.Bytes, ct);
}
public sealed class AddDocumentVersionHandler(IArchiveWriteStore writer) : CommandHandler<AddDocumentVersion, ArchiveDocument>
{
    public override Task<ArchiveDocument> HandleAsync(AddDocumentVersion c, CancellationToken ct)
        => writer.AddVersionAsync(c.Id, c.ExpectedVersion, c.Bytes, ct);
}
public sealed class ChangeDocumentStatusHandler(IArchiveWriteStore writer) : CommandHandler<ChangeDocumentStatus, ArchiveDocument>
{
    public override Task<ArchiveDocument> HandleAsync(ChangeDocumentStatus c, CancellationToken ct)
        => writer.UpdateStatusAsync(c.Id, c.Status, ct);
}
