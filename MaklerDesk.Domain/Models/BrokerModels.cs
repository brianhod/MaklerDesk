using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MaklerDesk.Models;

public interface IBrokerRecord
{
    Guid Id { get; set; }
    int Revision { get; set; }
}

public static class BrokerOptions
{
    public static readonly string[] CustomerTypes = ["Privatkunde", "Gewerbekunde"];
    public static readonly string[] CustomerStatuses = ["Aktiv", "Interessent", "Inaktiv"];
    public static readonly string[] Products = ["Haftpflicht", "Hausrat", "Kfz", "Rechtsschutz", "Gebäude", "Unfall", "Gewerbe"];
    public static readonly string[] PolicyStatuses = ["Aktiv", "Angebot", "Gekündigt", "Abgelaufen"];
    public static readonly string[] ClaimStatuses = ["Gemeldet", "In Bearbeitung", "Warten auf Versicherer", "Reguliert", "Abgelehnt"];
    public static readonly string[] TaskStatuses = ["Offen", "In Bearbeitung", "Erledigt"];
    public static readonly string[] Priorities = ["Normal", "Hoch", "Niedrig"];
}

public sealed class Customer : IBrokerRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [ConcurrencyCheck] public int Revision { get; set; }
    [Required, StringLength(30)] public string Number { get; set; } = "";
    [Required, StringLength(150)] public string Name { get; set; } = "";
    [Required, StringLength(40)] public string Type { get; set; } = "Privatkunde";
    private string? email;
    [EmailAddress, StringLength(200)] public string? Email { get => email; set => email = string.IsNullOrWhiteSpace(value) ? null : value.Trim(); }
    [StringLength(50)] public string Phone { get; set; } = "";
    [StringLength(250)] public string Address { get; set; } = "";
    [Required, StringLength(40)] public string Status { get; set; } = "Aktiv";
    [StringLength(2000)] public string Notes { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.Today;
}

public sealed class Policy : IBrokerRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [ConcurrencyCheck] public int Revision { get; set; }
    [Required, StringLength(40)] public string Number { get; set; } = "";
    public Guid CustomerId { get; set; }
    public Customer? Customer { get; set; }
    [NotMapped] public string CustomerName => Customer?.Name ?? "";
    [Required, StringLength(120)] public string Insurer { get; set; } = "";
    [Required, StringLength(40)] public string Product { get; set; } = "Haftpflicht";
    public DateTime StartDate { get; set; } = DateTime.Today;
    public DateTime RenewalDate { get; set; } = DateTime.Today.AddYears(1);
    [Range(typeof(decimal), "0", "10000000")] public decimal AnnualPremium { get; set; }
    [Range(typeof(decimal), "0", "100")] public decimal CommissionRate { get; set; }
    [NotMapped] public decimal EstimatedCommission => Math.Round(AnnualPremium * CommissionRate / 100m, 2);
    [Required, StringLength(40)] public string Status { get; set; } = "Angebot";
    [StringLength(2000)] public string Notes { get; set; } = "";
}

public sealed class Claim : IBrokerRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [ConcurrencyCheck] public int Revision { get; set; }
    [Required, StringLength(40)] public string Number { get; set; } = "";
    public Guid PolicyId { get; set; }
    public Policy? Policy { get; set; }
    [NotMapped] public string CustomerName => Policy?.Customer?.Name ?? "";
    [NotMapped] public string PolicyNumber => Policy?.Number ?? "";
    [Required, StringLength(160)] public string Title { get; set; } = "";
    public DateTime LossDate { get; set; } = DateTime.Today;
    public DateTime ReportedDate { get; set; } = DateTime.Today;
    [Range(typeof(decimal), "0", "100000000")] public decimal EstimatedLoss { get; set; }
    [Range(typeof(decimal), "0", "100000000")] public decimal PaidAmount { get; set; }
    [Required, StringLength(40)] public string Status { get; set; } = "Gemeldet";
    [StringLength(2000)] public string Notes { get; set; } = "";
    [NotMapped] public bool IsOpen => Status is not ("Reguliert" or "Abgelehnt");
}

public sealed class BrokerTask : IBrokerRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [ConcurrencyCheck] public int Revision { get; set; }
    public Guid CustomerId { get; set; }
    public Customer? Customer { get; set; }
    [NotMapped] public string CustomerName => Customer?.Name ?? "";
    [Required, StringLength(150)] public string Title { get; set; } = "";
    [Required, StringLength(100)] public string Assignee { get; set; } = "Demo-Makler";
    public DateTime DueDate { get; set; } = DateTime.Today.AddDays(7);
    [Required, StringLength(40)] public string Priority { get; set; } = "Normal";
    [Required, StringLength(40)] public string Status { get; set; } = "Offen";
    [StringLength(2000)] public string Notes { get; set; } = "";
    [NotMapped] public bool IsOverdue => Status != "Erledigt" && DueDate.Date < DateTime.Today;
}

public sealed class DocumentLink
{
    public Guid DocumentId { get; set; }
    public Guid CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public Guid? PolicyId { get; set; }
    public Policy? Policy { get; set; }
    public Guid? ClaimId { get; set; }
    public Claim? Claim { get; set; }
}
