using Microsoft.EntityFrameworkCore;
using OBE.Models;

namespace OBE.Services;

// The row locks of the operations that can make a coordinator assignment invalid: assign, end, SetRole, DeleteUser and
// DeleteProgram. Each takes them before it reads anything, always in this order: users, program, assignment. An update
// lock lets only one of two conflicting requests past that point; with plain reads both would pass and then deadlock.
// The PLO writes (ProgramGoalService) take the program lock alone, so they follow the same order.
// Only takes locks: the caller owns the transaction, the checks and the errors.
public static class AssignmentLocks
{
    /// <summary>Locks the account concerned and the acting administrator, the lower id first.</summary>
    public static void Users(AppDbContext db, int first, int second)
    {
        LockUser(db, Math.Min(first, second));
        if (first != second)
        {
            LockUser(db, Math.Max(first, second));
        }
    }

    public static void Program(AppDbContext db, int programId) =>
        Lock(db, $"SELECT [id] AS [Value] FROM [programs] WITH (UPDLOCK, HOLDLOCK) WHERE [id] = {programId}");

    public static void Assignment(AppDbContext db, int assignmentId) =>
        Lock(db, $"SELECT [id] AS [Value] FROM [program_coordinators] WITH (UPDLOCK, HOLDLOCK) WHERE [id] = {assignmentId}");

    private static void LockUser(AppDbContext db, int userId) =>
        Lock(db, $"SELECT [id] AS [Value] FROM [users] WITH (UPDLOCK, HOLDLOCK) WHERE [id] = {userId}");

    private static void Lock(AppDbContext db, FormattableString sql)
    {
        // The in-memory database of the tests has no locks.
        if (!db.Database.IsRelational())
        {
            return;
        }
        if (db.Database.CurrentTransaction == null)
        {
            throw new InvalidOperationException("Row locks need an open transaction: without one they are released at once.");
        }
        db.Database.SqlQuery<int>(sql).ToList();
    }
}
