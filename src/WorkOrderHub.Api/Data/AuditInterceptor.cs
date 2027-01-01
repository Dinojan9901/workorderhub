using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using WorkOrderHub.Api.Auth;
using WorkOrderHub.Api.Domain;

namespace WorkOrderHub.Api.Data;

// EF Core calls this before every save. So no service can forget to write the audit trail.
// The new lines go into the same transaction as the change: both are saved, or neither is.
public class AuditInterceptor(ICurrentUser user, TimeProvider clock) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData, InterceptionResult<int> result)
    {
        AddEntries(eventData.Context!);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        AddEntries(eventData.Context!);
        return ValueTask.FromResult(result);
    }

    private void AddEntries(DbContext db)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var entries =
            from row in db.ChangeTracker.Entries<IAudited>()
            where row.State == EntityState.Modified
            from value in row.Properties
            // Compare the values. "IsModified" can be true even when somebody saves the same value again.
            where !value.Metadata.IsConcurrencyToken && !Equals(value.OriginalValue, value.CurrentValue)
            select new AuditEntry
            {
                Entity = row.Metadata.ClrType.Name,
                EntityId = row.Entity.Id,
                Field = value.Metadata.Name,
                OldValue = ToText(value.OriginalValue),
                NewValue = ToText(value.CurrentValue),
                ChangedBy = user.Name,
                ChangedAt = now
            };

        db.AddRange(entries.ToList());   // ToList first: we cannot add to the tracker while reading it
    }

    // The same text on every PC: a date or a price must not depend on the language of Windows.
    private static string? ToText(object? value) => value switch
    {
        null => null,
        DateTime time => time.ToString("O", CultureInfo.InvariantCulture),
        IFormattable other => other.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString()
    };
}
