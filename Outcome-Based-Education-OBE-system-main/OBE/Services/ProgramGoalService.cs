using System.Data;
using Microsoft.EntityFrameworkCore;
using OBE.Models;
using OBE.Validation;

namespace OBE.Services;

/// <summary>Forbidden is returned only when a <see cref="ProgramWriteScope"/> was given.</summary>
public enum ProgramGoalStatus { Saved, Invalid, NotFound, Forbidden, Conflict }

/// <summary>
/// The programs a caller may see and may change. These are queries, not results: the service runs them inside its
/// transaction, after the program lock, so an assignment that has just ended no longer counts.
/// </summary>
public sealed record ProgramWriteScope(IQueryable<OBE.Models.Program> Visible, IQueryable<OBE.Models.Program> Editable);

/// <summary>The outcome of a PLO write. <paramref name="Goal"/> is set only when a PLO was created or edited.</summary>
public sealed record ProgramGoalResult(ProgramGoalStatus Status, string? Message = null, ProgramGoal? Goal = null);

/// <summary>The text fields of a PLO, as posted.</summary>
public sealed record ProgramGoalFields(string? Code, string? TitleEn, string? TitleAr, string? DescriptionEn, string? DescriptionAr);

// The rules for creating, editing and deleting a PLO (program goal). The caller decides who may write: the administrator
// passes no scope and reaches every program; a coordinator passes one, and is limited to it.
// Each write is one serializable transaction that locks the program first, so the writes of one program run one after
// another and none overlaps DeleteProgram. Leaving a method without a commit undoes everything.
// Failures of the commit, and deadlocks, are not caught here: the actions answer a deadlock with [DeadlockConflict], and
// after a connection lost during the commit nobody knows whether the change was saved.
public class ProgramGoalService
{
    // OBE-16: returned when an edit asks to move a PLO to another program.
    private const string ProgramChangeNotAllowedMessage =
        "The program of a program goal (PLO) cannot be changed. Create the PLO in the other program instead. / " +
        "لا يمكن تغيير برنامج هدف البرنامج (PLO). أنشئ هدف البرنامج في البرنامج الآخر بدلاً من ذلك.";

    private readonly AppDbContext _db;
    private readonly ILogger<ProgramGoalService> _logger;

    public ProgramGoalService(AppDbContext db, ILogger<ProgramGoalService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public ProgramGoalResult Create(int programId, ProgramGoalFields fields, ProgramWriteScope? scope = null)
    {
        fields = WithTrimmedCode(fields);
        if (Validate(fields) is { } invalid)
        {
            return invalid;
        }
        if (programId <= 0)
        {
            return InvalidProgram();
        }
        using var transaction = _db.Database.BeginTransaction(IsolationLevel.Serializable);
        AssignmentLocks.Program(_db, programId);
        if (OutsideScope(scope, programId) is { } refused)
        {
            return refused;
        }
        // OBE-13: program_goals.program_id is a foreign key; a missing/unknown program used to fail with a 500.
        if (!_db.Programs.Any(p => p.Id == programId))
        {
            return InvalidProgram();
        }
        if (WithCode(_db, programId, fields.Code!).Any())
        {
            return DuplicateCode();
        }
        var now = EntityTimestamps.Now();
        var goal = new ProgramGoal { ProgramId = programId, CreatedAt = now, UpdatedAt = now };
        Apply(goal, fields);
        _db.ProgramGoals.Add(goal);
        if (!InputValidation.TrySaveChanges(_db, _logger, nameof(Create), rethrowDeadlock: true))
        {
            return new(ProgramGoalStatus.Conflict, InputValidation.SaveFailedMessage);
        }
        transaction.Commit();
        return new(ProgramGoalStatus.Saved, Goal: goal);
    }

    /// <param name="programId">The program the caller believes the PLO belongs to, or null. It cannot be changed.</param>
    public ProgramGoalResult Edit(int id, ProgramGoalFields fields, int? programId, ProgramWriteScope? scope = null)
    {
        // Phase 6: a missing, empty or non-numeric id binds to 0; rejected before any query.
        if (id <= 0)
        {
            return InvalidId();
        }
        fields = WithTrimmedCode(fields);
        // The same rule as Create, so a missing field can never null out stored data.
        if (Validate(fields) is { } invalid)
        {
            return invalid;
        }
        var stored = StoredProgram(id);
        if (stored == null)
        {
            return NotFound();
        }
        using var transaction = _db.Database.BeginTransaction(IsolationLevel.Serializable);
        LockProgram(stored);
        if (OutsideScope(scope, stored.ProgramId) is { } refused)
        {
            return refused;
        }
        // The program itself is never loaded: the caller returns this PLO as JSON, and a loaded program would refer back to it.
        var goal = _db.ProgramGoals.Find(id);
        if (goal == null)
        {
            return NotFound();
        }
        if (goal.ProgramId != stored.ProgramId)
        {
            return new(ProgramGoalStatus.Conflict, InputValidation.SaveFailedMessage);
        }
        // OBE-16: a PLO's program is fixed after creation. Moving it would turn its CLO mappings
        // (program_goal_course_goal) into cross-program mappings that the application cannot create or repair.
        // Omitted (or the same program) = unchanged.
        if (programId.HasValue && programId.Value != goal.ProgramId)
        {
            return new(ProgramGoalStatus.Invalid, ProgramChangeNotAllowedMessage);
        }
        // The column is nullable. "No program" is not a program, so PLOs without one are not compared.
        if (goal.ProgramId.HasValue && WithCode(_db, goal.ProgramId.Value, fields.Code!).Any(g => g.Id != id))
        {
            return DuplicateCode();
        }
        Apply(goal, fields);
        // OBE-24: UpdatedAt only when something really changed; CreatedAt is never touched.
        if (EntityTimestamps.HasChanges(_db, goal))
        {
            goal.UpdatedAt = EntityTimestamps.Now();
        }
        if (!InputValidation.TrySaveChanges(_db, _logger, nameof(Edit), rethrowDeadlock: true))
        {
            return new(ProgramGoalStatus.Conflict, InputValidation.SaveFailedMessage);
        }
        transaction.Commit();
        return new(ProgramGoalStatus.Saved, Goal: goal);
    }

    public ProgramGoalResult Delete(int id, ProgramWriteScope? scope = null)
    {
        // OBE-17: a missing or non-numeric id binds to 0; reject it before querying.
        if (id <= 0)
        {
            return InvalidId();
        }
        var stored = StoredProgram(id);
        if (stored == null)
        {
            return NotFound();
        }
        using var transaction = _db.Database.BeginTransaction(IsolationLevel.Serializable);
        LockProgram(stored);
        if (OutsideScope(scope, stored.ProgramId) is { } refused)
        {
            return refused;
        }
        var goal = _db.ProgramGoals.Find(id);
        if (goal == null)
        {
            return NotFound();
        }
        if (goal.ProgramId != stored.ProgramId)
        {
            return new(ProgramGoalStatus.Conflict, InputValidation.DeleteFailedMessage);
        }
        // D-2: college_goal_program_goal.program_goal_id cascades, so the database would delete the links together with the PLO.
        // Only this check keeps them. Like the mappings below, they are never loaded.
        if (_db.CollegeGoalProgramGoals.Any(l => l.ProgramGoalId == id))
        {
            return new(ProgramGoalStatus.Conflict, InputValidation.ProgramGoalHasCollegeGoalsMessage);
        }
        // OBE-17: program_goal_course_goal.program_goal_id does not cascade (NO ACTION), so a PLO that is still mapped to a
        // CLO cannot be deleted. Say so instead of letting the database refuse it. Only checked, never loaded: EF Core would
        // clear the program goal of loaded mappings instead of refusing.
        if (_db.ProgramGoalCourseGoals.Any(m => m.ProgramGoalId == id))
        {
            return new(ProgramGoalStatus.Conflict, InputValidation.ProgramGoalHasMappingsMessage);
        }
        _db.ProgramGoals.Remove(goal);
        // OBE-17: kept for any other refusal. Logged server-side; the client gets a generic message.
        if (!InputValidation.TrySaveChanges(_db, _logger, nameof(Delete), rethrowDeadlock: true))
        {
            return new(ProgramGoalStatus.Conflict, InputValidation.DeleteFailedMessage);
        }
        transaction.Commit();
        return new(ProgramGoalStatus.Saved);
    }

    /// <summary>Null when the write may go on. A PLO without a program (null) is in nobody's scope.</summary>
    private static ProgramGoalResult? OutsideScope(ProgramWriteScope? scope, int? programId)
    {
        if (scope == null)
        {
            return null;
        }
        if (!scope.Visible.Any(p => p.Id == programId))
        {
            return new(ProgramGoalStatus.Forbidden);
        }
        return scope.Editable.Any(p => p.Id == programId) ? null : new(ProgramGoalStatus.Conflict, InputValidation.InactiveProgramPlosMessage);
    }

    /// <summary>
    /// The PLOs of a program that have this code. The database compares, by the collation of the column (letter case is
    /// ignored in OBE), so the code must not be compared in C# as well. The program lock keeps the answer true until the
    /// commit for writes made through this service; only a unique index can guarantee it for every other one.
    /// The hint lowers only this read. As a serializable read it would lock the gap where the code is missing until the
    /// commit, and neighbouring programs without PLOs share that gap: simultaneous creates in them would then deadlock. It
    /// still waits for an uncommitted row with the same code, which a read of row versions would not.
    /// </summary>
    /// <param name="code">Already trimmed.</param>
    public static IQueryable<ProgramGoal> WithCode(AppDbContext db, int programId, string code)
    {
        // The in-memory database of the tests has no locks and runs no SQL.
        IQueryable<ProgramGoal> goals = db.Database.IsRelational()
            ? db.ProgramGoals.FromSqlRaw("SELECT * FROM [program_goals] WITH (READCOMMITTEDLOCK)")
            : db.ProgramGoals;
        return goals.Where(g => g.ProgramId == programId && g.Code == code);
    }

    /// <summary>Before every other rule, so blank, length, comparison and saving all see the same code.</summary>
    private static ProgramGoalFields WithTrimmedCode(ProgramGoalFields fields) => fields with { Code = fields.Code?.Trim() };

    private sealed record StoredProgramId(int? ProgramId);

    /// <summary>
    /// Only to know which program to lock. Read before the transaction, so it holds no lock, and as a single value, so the
    /// PLO itself is read again from the database afterwards. Null when there is no such PLO.
    /// </summary>
    private StoredProgramId? StoredProgram(int id) =>
        _db.ProgramGoals.Where(g => g.Id == id).Select(g => new StoredProgramId(g.ProgramId)).FirstOrDefault();

    /// <summary>The column is nullable. A PLO without a program has nothing to lock.</summary>
    private void LockProgram(StoredProgramId stored)
    {
        if (stored.ProgramId.HasValue)
        {
            AssignmentLocks.Program(_db, stored.ProgramId.Value);
        }
    }

    // OBE-15: every text field is required, and the column lengths come from AppDbContext. Null when the fields are valid.
    private ProgramGoalResult? Validate(ProgramGoalFields fields)
    {
        if (InputValidation.AnyBlank(fields.Code, fields.TitleAr, fields.TitleEn, fields.DescriptionEn, fields.DescriptionAr))
        {
            return new(ProgramGoalStatus.Invalid, "Invalid input");
        }
        if (InputValidation.TooLong<ProgramGoal>(_db, nameof(ProgramGoal.Code), fields.Code)
            || InputValidation.TooLong<ProgramGoal>(_db, nameof(ProgramGoal.TitleEn), fields.TitleEn)
            || InputValidation.TooLong<ProgramGoal>(_db, nameof(ProgramGoal.TitleAr), fields.TitleAr))
        {
            return new(ProgramGoalStatus.Invalid, "One or more fields are too long.");
        }
        return null;
    }

    private static void Apply(ProgramGoal goal, ProgramGoalFields fields)
    {
        goal.Code = fields.Code;
        goal.TitleEn = fields.TitleEn;
        goal.TitleAr = fields.TitleAr;
        goal.DescriptionEn = fields.DescriptionEn;
        goal.DescriptionAr = fields.DescriptionAr;
    }

    private static ProgramGoalResult InvalidId() => new(ProgramGoalStatus.Invalid, "Invalid ID.");
    private static ProgramGoalResult InvalidProgram() => new(ProgramGoalStatus.Invalid, "Invalid Program ID.");
    private static ProgramGoalResult DuplicateCode() => new(ProgramGoalStatus.Conflict, InputValidation.DuplicateProgramGoalCodeMessage);
    private static ProgramGoalResult NotFound() => new(ProgramGoalStatus.NotFound, "Program Goal not found");
}
