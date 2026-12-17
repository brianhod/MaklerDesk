using System.ComponentModel.DataAnnotations;
using MaklerDesk.Models;

namespace MaklerDesk.Application.Commands;

// Creation and replacement have separate intent and cannot silently upsert.
// T is closed to Customer, Policy, Claim and BrokerTask in registration.
public sealed record CreateRecord<T>(T Record) : ICommand<RecordSaved> where T : class, IBrokerRecord;
public sealed record UpdateRecord<T>(T Record) : ICommand<RecordSaved> where T : class, IBrokerRecord;
public sealed record LinkDocument(Guid DocumentId, Guid CustomerId, Guid? PolicyId, Guid? ClaimId) : ICommand<Unit>;
public sealed record UnlinkDocument(Guid DocumentId) : ICommand<Unit>;

public sealed class CreateRecordHandler<T>(IBrokerWriteStore writer)
    : CommandHandler<CreateRecord<T>, RecordSaved> where T : class, IBrokerRecord
{
    public override Task<RecordSaved> HandleAsync(CreateRecord<T> command, CancellationToken ct)
    {
        if (command.Record.Revision != 0) throw new ValidationException("Revision muss bei Erstellung 0 sein.");
        Validator.ValidateObject(command.Record, new ValidationContext(command.Record), true);
        return writer.CreateAsync(command.Record, ct);
    }
}
public sealed class UpdateRecordHandler<T>(IBrokerWriteStore writer)
    : CommandHandler<UpdateRecord<T>, RecordSaved> where T : class, IBrokerRecord
{
    public override Task<RecordSaved> HandleAsync(UpdateRecord<T> command, CancellationToken ct)
    {
        if (command.Record.Revision < 1) throw new ValidationException("Aktuelle Revision erforderlich.");
        Validator.ValidateObject(command.Record, new ValidationContext(command.Record), true);
        return writer.UpdateAsync(command.Record, ct);
    }
}
public sealed class LinkDocumentHandler(IBrokerWriteStore writer, IArchiveReadStore archive)
    : CommandHandler<LinkDocument, Unit>
{
    public override async Task<Unit> HandleAsync(LinkDocument c, CancellationToken ct)
    {
        if (await archive.FindAsync(c.DocumentId, ct) is null)
            throw new RecordNotFoundException("Dokument nicht gefunden.");
        await writer.LinkDocumentAsync(c.DocumentId, c.CustomerId, c.PolicyId, c.ClaimId, ct);
        return Unit.Value;
    }
}
public sealed class UnlinkDocumentHandler(IBrokerWriteStore writer) : CommandHandler<UnlinkDocument, Unit>
{
    public override async Task<Unit> HandleAsync(UnlinkDocument c, CancellationToken ct)
    {
        await writer.UnlinkDocumentAsync(c.DocumentId, ct);
        return Unit.Value;
    }
}
