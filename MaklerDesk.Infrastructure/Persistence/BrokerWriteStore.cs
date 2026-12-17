using Microsoft.EntityFrameworkCore;
using MaklerDesk.Data;
using MaklerDesk.Models;
using MaklerDesk.Application;
using MaklerDesk.Application.Commands;
namespace MaklerDesk.Infrastructure.Persistence;

internal sealed class BrokerWriteStore(IDbContextFactory<BrokerDbContext> factory) : IBrokerWriteStore
{
    public async Task<RecordSaved> CreateAsync<T>(T record, CancellationToken ct) where T : class, IBrokerRecord
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        if (record.Id == Guid.Empty) throw new InvalidOperationException("Ungültige ID.");
        if (await db.Set<T>().AnyAsync(x => x.Id == record.Id, ct))
            throw new BrokerConflictException("Datensatz existiert bereits.");
        await ValidateAsync(db, record, ct);
        if (record is Customer customer) customer.CreatedAt = DateTime.Today;
        // Set only the root entity state; never write a graph supplied by the UI.
        record.Revision = 1;
        db.Entry(record).State = EntityState.Added;
        try
        {
            await CommitAsync(db, ct);
            return new(record.Id, 1);
        }
        finally { record.Revision = 0; } // request model is not the tracked persisted result
    }

    public async Task<RecordSaved> UpdateAsync<T>(T record, CancellationToken ct) where T : class, IBrokerRecord
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var existing = await db.Set<T>().FindAsync([record.Id], ct)
            ?? throw new RecordNotFoundException("Datensatz nicht gefunden.");
        if (record.Revision != existing.Revision)
            throw new BrokerConflictException("Datensatz wurde zwischenzeitlich geändert. Bitte neu laden.");
        await ValidateAsync(db, record, ct);
        if (record is Customer target && existing is Customer original) target.CreatedAt = original.CreatedAt;
        db.Entry(existing).CurrentValues.SetValues(record);
        existing.Revision++;
        await CommitAsync(db, ct);
        return new(existing.Id, existing.Revision);
    }

    private static async Task CommitAsync(BrokerDbContext db, CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw new BrokerConflictException("Konflikt beim Speichern. Bitte neu laden."); }
        catch (DbUpdateException) { throw new BrokerConflictException("Speichern fehlgeschlagen: Prüfen Sie die eindeutige Nummer und die Verknüpfungen."); }
    }

    private static async Task ValidateAsync(BrokerDbContext db, IBrokerRecord record, CancellationToken ct)
    {
        static void Check(bool ok, string error) { if (!ok) throw new InvalidOperationException(error); }
        switch (record)
        {
            case Customer x:
                x.Name = x.Name.Trim(); x.Number = x.Number.Trim();
                Check(x.Name.Length > 0 && x.Number.Length > 0, "Name und Nummer sind erforderlich.");
                Check(BrokerOptions.CustomerTypes.Contains(x.Type) && BrokerOptions.CustomerStatuses.Contains(x.Status), "Ungültiger Kundentyp oder Status.");
                break;
            case Policy x:
                x.Number = x.Number.Trim(); x.Insurer = x.Insurer.Trim();
                Check(x.Number.Length > 0 && x.Insurer.Length > 0, "Versicherer und Vertragsnummer sind erforderlich.");
                Check(await db.Customers.AnyAsync(c => c.Id == x.CustomerId, ct), "Bitte einen gültigen Kunden auswählen.");
                Check(BrokerOptions.Products.Contains(x.Product) && BrokerOptions.PolicyStatuses.Contains(x.Status), "Ungültige Sparte oder Status.");
                Check(x.RenewalDate.Date >= x.StartDate.Date, "Verlängerung darf nicht vor Vertragsbeginn liegen.");
                // Existing policies cannot be reassigned to a different customer.
                var oldPolicy = await db.Policies.AsNoTracking().SingleOrDefaultAsync(p => p.Id == x.Id, ct);
                Check(oldPolicy is null || oldPolicy.CustomerId == x.CustomerId, "Kunde eines bestehenden Vertrags kann nicht geändert werden.");
                break;
            case Claim x:
                x.Number = x.Number.Trim(); x.Title = x.Title.Trim();
                Check(x.Number.Length > 0 && x.Title.Length > 0, "Schadennummer und Titel sind erforderlich.");
                Check(await db.Policies.AnyAsync(p => p.Id == x.PolicyId, ct), "Bitte einen gültigen Vertrag auswählen.");
                Check(BrokerOptions.ClaimStatuses.Contains(x.Status), "Ungültiger Schadenstatus.");
                Check(x.LossDate.Date <= x.ReportedDate.Date && x.ReportedDate.Date <= DateTime.Today, "Schadendatum und Meldedatum prüfen.");
                var oldClaim = await db.Claims.AsNoTracking().SingleOrDefaultAsync(c => c.Id == x.Id, ct);
                Check(oldClaim is null || oldClaim.PolicyId == x.PolicyId, "Vertrag eines bestehenden Schadens kann nicht geändert werden.");
                break;
            case BrokerTask x:
                x.Title = x.Title.Trim(); x.Assignee = x.Assignee.Trim();
                Check(x.Title.Length > 0 && x.Assignee.Length > 0, "Titel und Bearbeiter sind erforderlich.");
                Check(await db.Customers.AnyAsync(c => c.Id == x.CustomerId, ct), "Bitte einen gültigen Kunden auswählen.");
                Check(BrokerOptions.Priorities.Contains(x.Priority) && BrokerOptions.TaskStatuses.Contains(x.Status), "Ungültige Priorität oder Status.");
                break;
            default: throw new InvalidOperationException("Unbekannter Datensatztyp.");
        }
    }

    public async Task LinkDocumentAsync(Guid documentId, Guid customerId, Guid? policyId, Guid? claimId, CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        if (!await db.Customers.AnyAsync(x => x.Id == customerId, ct)) throw new InvalidOperationException("Kunde nicht gefunden.");
        if (policyId.HasValue && !await db.Policies.AnyAsync(x => x.Id == policyId && x.CustomerId == customerId, ct))
            throw new InvalidOperationException("Vertrag gehört nicht zu diesem Kunden.");
        if (claimId.HasValue && (!policyId.HasValue || !await db.Claims.AnyAsync(x => x.Id == claimId && x.PolicyId == policyId, ct)))
            throw new InvalidOperationException("Schaden gehört nicht zu diesem Vertrag.");
        var existing = await db.DocumentLinks.FindAsync([documentId], ct);
        if (existing == null) db.DocumentLinks.Add(new() { DocumentId = documentId, CustomerId = customerId, PolicyId = policyId, ClaimId = claimId });
        else { existing.CustomerId = customerId; existing.PolicyId = policyId; existing.ClaimId = claimId; }
        await CommitAsync(db, ct);
    }

    public async Task UnlinkDocumentAsync(Guid documentId, CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var link = await db.DocumentLinks.FindAsync([documentId], ct);
        if (link != null) { db.Remove(link); await CommitAsync(db, ct); }
    }

}
