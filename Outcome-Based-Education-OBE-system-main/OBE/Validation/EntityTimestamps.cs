using Microsoft.EntityFrameworkCore;

namespace OBE.Validation
{
    // OBE-24: one clock for every CreatedAt/UpdatedAt the application writes, and UpdatedAt only on a real change.
    public static class EntityTimestamps
    {
        // All timestamps written by the controllers are UTC (they used to mix DateTime.Now and DateTime.UtcNow).
        public static DateTime Now() => DateTime.UtcNow;

        // True when the tracked entity has at least one changed property. The edit actions no longer call
        // DbSet.Update(), which marked every column (including CreatedAt) as modified even when nothing changed.
        public static bool HasChanges(DbContext db, object entity)
        {
            db.ChangeTracker.DetectChanges();
            return db.Entry(entity).State == EntityState.Modified;
        }
    }
}
