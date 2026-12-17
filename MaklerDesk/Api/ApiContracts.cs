using MaklerDesk.Models;
namespace MaklerDesk.Api;


public interface IWriteRequest { int? Revision { get; } }
public sealed record CustomerWrite(string Number, string Name, string Type, string Status, string? Email = null, string? Phone = null, string? Address = null, string? Notes = null, int? Revision = null) : IWriteRequest
{
    public Customer ToEntity() => new()
    {
        Number = Number ?? "",
        Name = Name ?? "",
        Type = Type ?? "",
        Status = Status ?? "",
        Email = Email,
        Phone = Phone ?? "",
        Address = Address ?? "",
        Notes = Notes ?? ""
    };
}
public sealed record PolicyWrite(string Number, Guid CustomerId, string Insurer, string Product, DateTime StartDate, DateTime RenewalDate, decimal AnnualPremium, decimal CommissionRate, string Status, string? Notes = null, int? Revision = null) : IWriteRequest
{
    public Policy ToEntity() => new()
    {
        Number = Number ?? "",
        CustomerId = CustomerId,
        Insurer = Insurer ?? "",
        Product = Product ?? "",
        StartDate = StartDate,
        RenewalDate = RenewalDate,
        AnnualPremium = AnnualPremium,
        CommissionRate = CommissionRate,
        Status = Status ?? "",
        Notes = Notes ?? ""
    };
}
public sealed record ClaimWrite(string Number, Guid PolicyId, string Title, DateTime LossDate, DateTime ReportedDate, decimal EstimatedLoss, decimal PaidAmount, string Status, string? Notes = null, int? Revision = null) : IWriteRequest
{
    public Claim ToEntity() => new()
    {
        Number = Number ?? "",
        PolicyId = PolicyId,
        Title = Title ?? "",
        LossDate = LossDate,
        ReportedDate = ReportedDate,
        EstimatedLoss = EstimatedLoss,
        PaidAmount = PaidAmount,
        Status = Status ?? "",
        Notes = Notes ?? ""
    };
}
public sealed record TaskWrite(Guid CustomerId, string Title, string Assignee, DateTime DueDate, string Priority, string Status, string? Notes = null, int? Revision = null) : IWriteRequest
{
    public BrokerTask ToEntity() => new()
    {
        CustomerId = CustomerId,
        Title = Title ?? "",
        Assignee = Assignee ?? "",
        DueDate = DueDate,
        Priority = Priority ?? "",
        Status = Status ?? "",
        Notes = Notes ?? ""
    };
}

public sealed record CustomerDto(Guid Id, int Revision, string Number, string Name, string Type, string Status, string? Email, string Phone, string Address, string Notes, DateTime CreatedAt)
{
    public static CustomerDto From(Customer x) => new(x.Id, x.Revision, x.Number, x.Name, x.Type, x.Status, x.Email, x.Phone, x.Address, x.Notes, x.CreatedAt);
}
public sealed record PolicyDto(Guid Id, int Revision, string Number, Guid CustomerId, string CustomerName, string Insurer, string Product, DateTime StartDate, DateTime RenewalDate, decimal AnnualPremium, decimal CommissionRate, decimal EstimatedCommission, string Status, string Notes)
{
    public static PolicyDto From(Policy x) => new(x.Id, x.Revision, x.Number, x.CustomerId, x.CustomerName, x.Insurer, x.Product, x.StartDate, x.RenewalDate, x.AnnualPremium, x.CommissionRate, x.EstimatedCommission, x.Status, x.Notes);
}
public sealed record ClaimDto(Guid Id, int Revision, string Number, Guid PolicyId, string PolicyNumber, string CustomerName, string Title, DateTime LossDate, DateTime ReportedDate, decimal EstimatedLoss, decimal PaidAmount, string Status, string Notes)
{
    public static ClaimDto From(Claim x) => new(x.Id, x.Revision, x.Number, x.PolicyId, x.PolicyNumber, x.CustomerName, x.Title, x.LossDate, x.ReportedDate, x.EstimatedLoss, x.PaidAmount, x.Status, x.Notes);
}
public sealed record TaskDto(Guid Id, int Revision, Guid CustomerId, string CustomerName, string Title, string Assignee, DateTime DueDate, string Priority, string Status, string Notes)
{
    public static TaskDto From(BrokerTask x) => new(x.Id, x.Revision, x.CustomerId, x.CustomerName, x.Title, x.Assignee, x.DueDate, x.Priority, x.Status, x.Notes);
}
public sealed record PageResponse<T>(IReadOnlyList<T> Items, int Page, int PageSize, int Total);
public sealed record LinkWrite(Guid CustomerId, Guid? PolicyId, Guid? ClaimId);
