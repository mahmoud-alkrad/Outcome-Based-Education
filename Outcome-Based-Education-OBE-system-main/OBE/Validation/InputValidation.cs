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

        // D-2: college_goal_program_goal.program_goal_id cascades, so without this check the links would go with the PLO.
        public const string ProgramGoalHasCollegeGoalsMessage =
            "This program goal (PLO) cannot be deleted because it is linked to one or more college goals. Nothing was deleted. / " +
            "لا يمكن حذف هدف البرنامج هذا (PLO) لأنه مرتبط بهدف كلية واحد أو أكثر. لم يُحذف أي شيء.";

        // D-2: PLO codes are unique within a program; another program may use the same code.
        public const string DuplicateProgramGoalCodeMessage =
            "A program goal (PLO) with this code already exists in this program. Use a different code. / " +
            "يوجد هدف برنامج (PLO) بهذا الرمز في هذا البرنامج مسبقًا. استخدم رمزًا مختلفًا.";

        // D-2: a coordinator may only view the PLOs of an inactive program (D3). Administrators are not limited.
        public const string InactiveProgramPlosMessage =
            "This program is inactive, so its program goals (PLOs) cannot be changed. Nothing was saved. / " +
            "هذا البرنامج غير نشط، فلا يمكن تغيير أهدافه (PLOs). لم يُحفظ أي شيء.";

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

        // O15: course_instructors (ended assignments included) and course_sections use Restrict.
        public const string CourseHasSectionsMessage =
            "This course cannot be deleted because it has sections or instructor assignments on record. / " +
            "لا يمكن حذف هذا المقرر لأن له شعبًا أو تعيينات مدرّسين مسجلة.";

        // A role change would leave these records pointing to an account that is no longer a student or an instructor.
        public const string UserHasEnrollmentsMessage =
            "This user's role cannot be changed because they have active or completed enrollments. Review those enrollments first. / " +
            "لا يمكن تغيير دور هذا المستخدم لأن له تسجيلات نشطة أو مكتملة. يرجى معالجة هذه التسجيلات أولًا.";

        public const string UserHasAssignmentsMessage =
            "This user's role cannot be changed because they teach sections or are assigned to courses. Give their sections to another instructor and end their course assignments first. / " +
            "لا يمكن تغيير دور هذا المستخدم لأنه يدرّس شعبًا أو معيّن على مقررات. يرجى نقل شعبه إلى مدرّس آخر وإنهاء تعييناته على المقررات أولًا.";

        // Account deletion: these records are academic history, so they are never deleted with the account.
        public const string CannotDeleteOwnAccountMessage =
            "You cannot delete your own account. / " +
            "لا يمكنك حذف حسابك.";

        public const string LastActiveAdminMessage =
            "This account cannot be deleted because it is the last active administrator. / " +
            "لا يمكن حذف هذا الحساب لأنه آخر مسؤول نظام نشط.";

        public const string LastActiveAdminRoleMessage =
            "This user's role cannot be changed because they are the last active administrator. / " +
            "لا يمكن تغيير دور هذا المستخدم لأنه آخر مسؤول نظام نشط.";

        public const string InvalidUserIdMessage =
            "Invalid user ID. / " +
            "رقم المستخدم غير صالح.";

        public const string UserNotFoundMessage =
            "User not found. The account may have been deleted; reload the page. / " +
            "المستخدم غير موجود. ربما حُذف الحساب؛ يرجى إعادة تحميل الصفحة.";

        public const string UserHasTeachingRecordsMessage =
            "This account cannot be deleted because it has current or past teaching assignments on record. / " +
            "لا يمكن حذف هذا الحساب لأن له تعيينات تدريس حالية أو سابقة مسجلة.";

        public const string UserHasEnrollmentRecordsMessage =
            "This account cannot be deleted because it has student enrollments on record, including withdrawn or completed ones. / " +
            "لا يمكن حذف هذا الحساب لأن له تسجيلات طالب مسجلة، بما فيها المنسحبة أو المكتملة.";

        public const string UserHasEnrollmentOverridesMessage =
            "This account cannot be deleted because it approved out-of-program enrollments that are on record. / " +
            "لا يمكن حذف هذا الحساب لأنه وافق على تسجيلات من خارج البرنامج وهي محفوظة في السجل.";

        // Program coordinator assignments (D10, D14, D15). Ended ones are history and count for deletion, not for a role change.
        public const string UserHasActiveCoordinatorAssignmentsMessage =
            "This user's role cannot be changed because they coordinate one or more programs. End their active program assignments first. / " +
            "لا يمكن تغيير دور هذا المستخدم لأنه منسق لبرنامج أو أكثر. يرجى إلغاء تعييناته النشطة على البرامج أولًا.";

        public const string UserHasCoordinatorRecordsMessage =
            "This account cannot be deleted because it has current or past program coordinator assignments on record. / " +
            "لا يمكن حذف هذا الحساب لأن له تعيينات حالية أو سابقة كمنسق برنامج محفوظة في السجل.";

        public const string UserMadeCoordinatorRecordsMessage =
            "This account cannot be deleted because it assigned program coordinators or ended their assignments, and those records are kept. / " +
            "لا يمكن حذف هذا الحساب لأنه عيّن منسقي برامج أو ألغى تعييناتهم، وهذه السجلات محفوظة.";

        public const string ProgramHasCoordinatorRecordsMessage =
            "This program cannot be deleted because it has current or past coordinator assignments on record. You can make it inactive instead. / " +
            "لا يمكن حذف هذا البرنامج لأن له تعيينات منسقين حالية أو سابقة محفوظة في السجل. يمكنك جعله غير نشط بدلًا من ذلك.";

        // D17: program_goals.program_id cascades, so without this check the PLOs and their college goal links would go too.
        public const string ProgramHasPlosMessage =
            "This program cannot be deleted because it has program learning outcomes (PLOs). Review them, or make the program inactive instead of deleting it. / " +
            "لا يمكن حذف هذا البرنامج لأنه يحتوي على مخرجات تعلم (PLOs). راجعها، أو اجعل البرنامج غير نشط بدلًا من حذفه.";

        // DeadlockConflictAttribute: SQL Server undid the whole transaction.
        public const string DeadlockMessage =
            "Nothing was saved because of a simultaneous request. Reload the page and try again. / " +
            "لم يُحفظ أي تغيير بسبب طلب متزامن. أعد تحميل الصفحة وحاول مجددًا.";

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
        // rethrowDeadlock: for actions with [DeadlockConflict], which answer a deadlock themselves.
        public static bool TrySaveChanges(DbContext db, ILogger logger, string operation, bool rethrowDeadlock = false)
        {
            try
            {
                db.SaveChanges();
                return true;
            }
            catch (Exception ex) when (rethrowDeadlock && DeadlockConflictAttribute.IsDeadlock(ex))
            {
                throw;
            }
            // EF wraps a transient failure, e.g. this transaction was the deadlock victim of a simultaneous request (1205).
            // Nothing was saved.
            catch (InvalidOperationException ex) when (ex.InnerException is DbUpdateException)
            {
                logger.LogError(ex, "Database update failed in {Operation}.", operation);
                return false;
            }
            catch (DbUpdateException ex)
            {
                logger.LogError(ex, "Database update failed in {Operation}.", operation);
                return false;
            }
        }
    }
}
