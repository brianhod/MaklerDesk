using Microsoft.EntityFrameworkCore;
using MaklerDesk.Data;
using MaklerDesk.Models;
using MaklerDesk.Application;
namespace MaklerDesk.Infrastructure.Persistence;

// Startup-only schema creation and demo data: not part of the application request bus.
internal sealed class BrokerDatabaseInitializer(IDbContextFactory<BrokerDbContext> factory, IArchiveReadStore archive)
{
    public async Task InitializeAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        await db.Database.EnsureCreatedAsync();
        if (await db.Customers.AnyAsync()) return;
        var today = DateTime.Today;
        var names = new[] { "Mara Fischer", "Jonas Klein", "Nordstern Werkstatt (Demo)", "Nora Braun", "Lukas Hoffmann", "Weser Büroservice (Demo)" };
        var cities = new[] { "Braunschweig", "Göttingen", "Hannover", "Wolfsburg", "Hildesheim", "Bremen" };
        var customers = names.Select((name, i) => new Customer
        {
            Number = $"K-{1001 + i}",
            Name = name,
            Type = i is 2 or 5 ? "Gewerbekunde" : "Privatkunde",
            Email = $"kunde{i + 1}@example.invalid",
            Address = cities[i],
            Status = i == 4 ? "Interessent" : "Aktiv",
            Revision = 1,
            Notes = "Fiktiver Demodatensatz",
            CreatedAt = today.AddDays(-50 + i * 3)
        }).ToArray();
        db.Customers.AddRange(customers);
        var products = new[] { "Haftpflicht", "Hausrat", "Kfz", "Gewerbe", "Rechtsschutz", "Gebäude", "Unfall", "Kfz" };
        var premiums = new decimal[] { 105, 240, 680, 2400, 360, 1350, 190, 820 };
        var policies = products.Select((prod, i) => new Policy
        {
            Number = $"VS-{23001 + i}",
            CustomerId = customers[new[] { 0, 0, 1, 2, 3, 5, 4, 3 }[i]].Id,
            Insurer = new[] { "Nordlicht Versicherung (Demo)", "Elbtal Schutz (Demo)", "Weser Assekuranz (Demo)" }[i % 3],
            Product = prod,
            AnnualPremium = premiums[i],
            CommissionRate = 12.5m,
            StartDate = today.AddDays(-340 + i * 8),
            RenewalDate = today.AddDays(25 + i * 8),
            Status = i == 6 ? "Angebot" : "Aktiv",
            Revision = 1
        }).ToArray();
        db.Policies.AddRange(policies);
        var claims = new[]
        {
            new Claim { Number="S-5001", PolicyId=policies[2].Id, Title="Parkschaden", LossDate=today.AddDays(-8), ReportedDate=today.AddDays(-7), EstimatedLoss=1250, Status="In Bearbeitung", Revision=1 },
            new Claim { Number="S-5002", PolicyId=policies[1].Id, Title="Wasserschaden Hausrat", LossDate=today.AddDays(-19), ReportedDate=today.AddDays(-18), EstimatedLoss=3400, Status="Warten auf Versicherer", Revision=1 },
            new Claim { Number="S-5003", PolicyId=policies[3].Id, Title="Beschädigung Kundeneigentum", LossDate=today.AddDays(-3), ReportedDate=today.AddDays(-2), EstimatedLoss=850, Status="Gemeldet", Revision=1 },
            new Claim { Number="S-5004", PolicyId=policies[7].Id, Title="Glasschaden", LossDate=today.AddDays(-32), ReportedDate=today.AddDays(-30), EstimatedLoss=470, PaidAmount=420, Status="Reguliert", Revision=1 }
        };
        db.Claims.AddRange(claims);
        var titles = new[] { "Jahresgespräch vereinbaren", "Schadenunterlagen anfordern", "Gewerbe-Police prüfen", "Angebot nachfassen", "Verlängerung vorbereiten", "Schaden abrechnen" };
        db.Tasks.AddRange(titles.Select((title, i) => new BrokerTask { CustomerId = customers[i].Id, Title = title, DueDate = today.AddDays(i * 3 - 2), Priority = i == 0 || i == 1 ? "Hoch" : "Normal", Status = i == 5 ? "Erledigt" : i == 1 ? "In Bearbeitung" : "Offen", Revision = 1 }));
        var documents = await archive.ListAsync(CancellationToken.None);
        if (documents.Any(d => d.FileName == "Versicherungsschein.pdf")) db.DocumentLinks.Add(new() { DocumentId = documents.First(d => d.FileName == "Versicherungsschein.pdf").Id, CustomerId = customers[0].Id, PolicyId = policies[0].Id });
        await db.SaveChangesAsync();
    }
}
