using Microsoft.EntityFrameworkCore;

namespace OBE.Validation
{
    // OBE-13 / OBE-14 / OBE-15 / OBE-19: shared server-side checks for the CRUD controllers.
    public static class InputValidation
    {
        public const string InvalidMarkMessage =
            "Please enter a valid mark (at most 2 decimal places) / يرجى إدخال علامة صحيحة (بحد أقصى منزلتين عشريتين)";

        public const string SaveFailedMessage =
            "The changes could not be saved because they conflict with existing data. Please reload the page and try again. / " +
            "تعذر حفظ التغييرات بسبب تعارض مع بيانات موجودة. يرجى إعادة تحميل الصفحة والمحاولة مرة أخرى.";

        // OBE-17: returned when the database refuses a delete (e.g. other records still reference it).
        public const string DeleteFailedMessage =
            "This record could not be deleted because other records depend on it or it was changed meanwhile. Please reload the page and try again. / " +
            "تعذر حذف هذا السجل لأنه مرتبط ببيانات أخرى أو تم تغييره في الأثناء. يرجى إعادة تحميل الصفحة والمحاولة مرة أخرى.";

        // OBE-17: specific reasons a delete is refused before it reaches the database (foreign keys without cascade).
        // users.program_id -> programs (NO ACTION).
        public const string ProgramHasUsersMessage =
            "This program cannot be deleted because users are still registered under it. An administrator must move these users to another program or remove them first. / " +
            "لا يمكن حذف هذا البرنامج لأن هناك مستخدمين مسجلين فيه. يجب على المسؤول نقل هؤلاء المستخدمين إلى برنامج آخر أو إزالتهم أولاً.";

        // program_goal_course_goal.program_goal_id -> program_goals (NO ACTION), reached when a program's PLOs are
        // removed by cascade while the CLO they are mapped to belongs to a course outside the program.
        public const string ProgramHasCrossProgramMappingsMessage =
            "This program cannot be deleted because one or more of its program goals (PLOs) are mapped to course goals (CLOs) of courses outside this program. Remove those mappings first. / " +
            "لا يمكن حذف هذا البرنامج لأن واحداً أو أكثر من أهدافه (PLOs) مرتبط بأهداف مقررات (CLOs) تابعة لمقررات خارج هذا البرنامج. يرجى إزالة هذه الارتباطات أولاً.";

        // program_goal_course_goal.program_goal_id -> program_goals (NO ACTION).
        public const string ProgramGoalHasMappingsMessage =
            "This program goal (PLO) cannot be deleted because it is still mapped to one or more course goals (CLOs). Remove those mappings first. / " +
            "لا يمكن حذف هدف البرنامج هذا (PLO) لأنه ما زال مرتبطاً بهدف مقرر (CLO) واحد أو أكثر. يرجى إزالة هذه الارتباطات أولاً.";

        // OBE-19: decimal(18, 2) column (courses.mark): at most 16 integer digits and 2 decimal places.
        private const decimal MarkColumnLimit = 10_000_000_000_000_000m;
        private const int MarkMaxDecimals = 2;

        public static bool AnyBlank(params string?[] values) => values.Any(string.IsNullOrWhiteSpace);

        // True when the value is longer than the column's max length declared in AppDbContext (HasMaxLength).
        public static bool TooLong<TEntity>(DbContext db, string property, string? value)
        {
            var max = db.Model.FindEntityType(typeof(TEntity))?.FindProperty(property)?.GetMaxLength();
            return max.HasValue && value != null && value.Length > max.Value;
        }

        // Mark is required (an empty value must not become 0) and must fit the decimal(18, 2) column.
        // OBE-19: more than 2 decimal places is rejected instead of being silently rounded by the database
        // (87.555 -> 400; 87.5 and 87.50 are accepted and stored exactly).
        // No range rule (e.g. 0-100) exists in the project, so none is enforced here.
        public static bool IsValidMark(decimal? mark) =>
            mark.HasValue
            && Math.Abs(mark.Value) < MarkColumnLimit
            && decimal.Round(mark.Value, MarkMaxDecimals) == mark.Value;

        // Saves and maps an expected database failure (constraint/FK violation, truncation, concurrency)
        // to false. Details are logged server-side only and never returned to the client.
        public static bool TrySaveChanges(DbContext db, ILogger logger, string operation)
        {
            try
            {
                db.SaveChanges();
                return true;
            }
            catch (DbUpdateException ex)
            {
                logger.LogError(ex, "Database update failed in {Operation}.", operation);
                return false;
            }
        }
    }
}
