using FieldEvents.Application.Events;
using FieldEvents.Domain.Events;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace FieldEvents.Infrastructure.Persistence;

public sealed class EfEventRepository(EventsDbContext db) : IEventRepository
{
    private const int UniqueIndexViolation = 2601;
    private const int UniqueConstraintViolation = 2627;

    public async Task<bool> TryAddAsync(FieldEvent fieldEvent, CancellationToken cancellationToken)
    {
        db.Events.Add(fieldEvent);
        try
        {
            // The event and its first history row are saved in one transaction.
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException e) when (e.InnerException is SqlException { Number: UniqueIndexViolation or UniqueConstraintViolation })
        {
            // The unique index on IdempotencyKey caught a retry of an event already saved.
            db.ChangeTracker.Clear();
            return false;
        }
    }
}

public sealed class EfEventQueries(EventsDbContext db) : IEventQueries
{
    public async Task<IReadOnlyList<EventSummary>> GetActiveAsync(CancellationToken cancellationToken)
    {
        var events = await db.Events.AsNoTracking()
            .Where(e => e.Status != EventStatus.Closed && e.Status != EventStatus.Cancelled)
            .OrderByDescending(e => e.CreatedAt)
            .Take(500)
            .ToListAsync(cancellationToken);
        return events.Select(EventSummary.From).ToList();
    }

    public async Task<EventDetails?> GetDetailsAsync(Guid id, CancellationToken cancellationToken)
    {
        var e = await db.Events.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        return e is null ? null : EventDetails.From(e);
    }
}
