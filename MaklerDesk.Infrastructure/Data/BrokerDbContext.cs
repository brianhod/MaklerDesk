using MaklerDesk.Models;
using Microsoft.EntityFrameworkCore;

namespace MaklerDesk.Data;

public sealed class BrokerDbContext(DbContextOptions<BrokerDbContext> options) : DbContext(options)
{
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Policy> Policies => Set<Policy>();
    public DbSet<Claim> Claims => Set<Claim>();
    public DbSet<BrokerTask> Tasks => Set<BrokerTask>();
    public DbSet<DocumentLink> DocumentLinks => Set<DocumentLink>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Policy>().Property(x => x.AnnualPremium).HasPrecision(18, 2);
        b.Entity<Policy>().Property(x => x.CommissionRate).HasPrecision(5, 2);
        b.Entity<Claim>().Property(x => x.EstimatedLoss).HasPrecision(18, 2);
        b.Entity<Claim>().Property(x => x.PaidAmount).HasPrecision(18, 2);
        b.Entity<Customer>().HasIndex(x => x.Number).IsUnique();
        b.Entity<Policy>().HasIndex(x => x.Number).IsUnique();
        b.Entity<Claim>().HasIndex(x => x.Number).IsUnique();
        b.Entity<Policy>().HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Claim>().HasOne(x => x.Policy).WithMany().HasForeignKey(x => x.PolicyId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<BrokerTask>().HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<DocumentLink>().HasKey(x => x.DocumentId);
        b.Entity<DocumentLink>().HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<DocumentLink>().HasOne(x => x.Policy).WithMany().HasForeignKey(x => x.PolicyId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<DocumentLink>().HasOne(x => x.Claim).WithMany().HasForeignKey(x => x.ClaimId).OnDelete(DeleteBehavior.Restrict);
    }
}
