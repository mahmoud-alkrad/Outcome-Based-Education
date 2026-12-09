using Microsoft.EntityFrameworkCore;

namespace OBE.Validation
{
    // OBE-13 / OBE-14 / OBE-15 / OBE-19: shared server-side checks for the CRUD controllers.
    public static class InputValidation
    {
        public const string InvalidMarkMessage =
            "Please enter a valid mark (at most 2 decimal places), or leave it empty if no official mark is available / " +
            "يرجى إدخال علامة صحيحة (بحد أقصى منزلتين عشريتين)، أو تركها فارغة إذا لم تتوفر علامة رسمية";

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

        // MK8 (Phase 13.2): Mark is optional. NULL means "no documented official mark"; it is never replaced by 0 or
        // any other value. A supplied mark must fit the decimal(18, 2) column.
        // OBE-19: more than 2 decimal places is rejected instead of being silently rounded by the database
        // (87.555 -> 400; 87.5 and 87.50 are accepted and stored exactly).
        // No range rule (e.g. 0-100) exists in the project, so none is enforced here.
        // A non-numeric value fails model binding and must be rejected by the caller (see ModelState), not treated as NULL.
        public static bool IsValidMark(decimal? mark) =>
            !mark.HasValue
            || (Math.Abs(mark.Value) < MarkColumnLimit
                && decimal.Round(mark.Value, MarkMaxDecimals) == mark.Value);

        // CC3 (Phase 13.2): course codes are unique system-wide (CC1), regardless of program.
        public const string DuplicateCourseCodeMessage =
            "A course with this code already exists. Course codes must be unique across all programs. / " +
            "يوجد مقرر بهذا الرمز مسبقًا. يجب أن يكون رمز المقرر فريدًا على مستوى جميع البرامج.";

        // Phase 13.2 (PC-R12): program_courses links use Restrict, so they are reported before a delete reaches the database.
        public const string CourseHasProgramLinksMessage =
            "This course cannot be deleted because it is linked to one or more programs. Remove those program links first. / " +
            "لا يمكن حذف هذا المقرر لأنه مرتبط ببرنامج أو أكثر. يرجى إزالة روابط البرامج أولاً.";

        public const string ProgramHasCourseLinksMessage =
            "This program cannot be deleted because it is linked to courses, or one of its courses is linked to a program. Remove those program-course links first. / " +
            "لا يمكن حذف هذا البرنامج لأنه مرتبط بمقررات، أو لأن أحد مقرراته مرتبط ببرنامج. يرجى إزالة روابط البرامج والمقررات أولاً.";

        // Phase 16.3 (IP16-D3): the last program link of a course with CLOs cannot be removed (no reclassification to
        // Unassigned before the SC2 review mechanism exists).
        public const string LastLinkHasClosMessage =
            "This is the last program link of a course that has course goals (CLOs). The course cannot become unassigned until an explicit academic review (SC2) approves it. / " +
            "هذا آخر رابط برنامج لمقرر له أهداف (CLOs). لا يمكن أن يصبح المقرر غير مُسند قبل مراجعة أكاديمية واعتماد صريح (SC2).";

        // Phase 16.3 (SC2, PC-4): an edit that would add a program link to a course with CLOs, changing its classification.
        public const string CourseHasClosReclassifyMessage =
            "The program of this course cannot be changed because it has course goals (CLOs). Changing its classification needs an explicit academic review first (SC2). / " +
            "لا يمكن تغيير برنامج هذا المقرر لأن له أهدافًا (CLOs). يتطلب تغيير تصنيفه مراجعة أكاديمية واعتمادًا صريحًا أولاً (SC2).";

        // Phase 16.3 (IP16-D1, intent of C1): the stored Course.ProgramId names a program the course is not linked to.
        public const string CourseProgramOutOfSyncMessage =
            "This course's Program field does not match its program links. An administrator must review the course's program links first. / " +
            "حقل البرنامج لهذا المقرر لا يطابق روابط برامجه. يجب أن يراجع المسؤول روابط برامج المقرر أولاً.";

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
