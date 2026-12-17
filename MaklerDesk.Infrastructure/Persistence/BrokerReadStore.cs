using MaklerDesk.Application;
using MaklerDesk.Data;
using MaklerDesk.Models;
using Microsoft.EntityFrameworkCore;

namespace MaklerDesk.Infrastructure.Persistence;

internal sealed class BrokerReadStore(IDbContextFactory<BrokerDbContext> factory) : IBrokerReadStore
{
    private static IQueryable<T> Read<T>(BrokerDbContext db) where T : class, IBrokerRecord
    {
        if (typeof(T) == typeof(Customer))
            return (IQueryable<T>)db.Customers.AsNoTracking().OrderBy(x => x.Name).ThenBy(x => x.Id);
        if (typeof(T) == typeof(Policy))
            return (IQueryable<T>)db.Policies.AsNoTracking().Include(x => x.Customer).OrderBy(x => x.RenewalDate).ThenBy(x => x.Id);
        if (typeof(T) == typeof(Claim))
            return (IQueryable<T>)db.Claims.AsNoTracking().Include(x => x.Policy).ThenInclude(x => x!.Customer).OrderByDescending(x => x.ReportedDate).ThenBy(x => x.Id);
        if (typeof(T) == typeof(BrokerTask))
            return (IQueryable<T>)db.Tasks.AsNoTracking().Include(x => x.Customer).OrderBy(x => x.DueDate).ThenBy(x => x.Id);
        throw new NotSupportedException(typeof(T).Name);
    }

    public async Task<List<T>> ListAsync<T>(CancellationToken ct) where T : class, IBrokerRecord
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        return await Read<T>(db).ToListAsync(ct);
    }

    public async Task<T?> FindAsync<T>(Guid id, CancellationToken ct) where T : class, IBrokerRecord
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        return await Read<T>(db).SingleOrDefaultAsync(x => x.Id == id, ct);
    }

    public async Task<PageResult<T>> PageAsync<T>(int page, int pageSize, CancellationToken ct) where T : class, IBrokerRecord
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var total = await db.Set<T>().CountAsync(ct);
        var offset = Paging.Offset(page, pageSize);
        var rows = offset >= total ? [] : await Read<T>(db).Skip((int)offset).Take(pageSize).ToListAsync(ct);
        return new(rows, page, pageSize, total);
    }

    public async Task<List<DocumentLink>> LinksAsync(Guid? customerId, CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.DocumentLinks.AsNoTracking().Include(x => x.Customer).Include(x => x.Policy).Include(x => x.Claim)
            .Where(x => customerId == null || x.CustomerId == customerId).ToListAsync(ct);
    }
}
