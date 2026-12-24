# Phase 12.2 — Student Enrollment & Academic Records Audit

Date: 2026-12-08 · Base: HEAD `2eb476b` (`feature/openai-chat-integration`) · Read-Only Audit
Paths are relative to `Outcome-Based-Education-OBE-system-main/OBE/`.

## 1. الهدف

مراجعة الوضع الحالي لدعم دور Student في نظام OBE، دون تنفيذ أي تغييرات.

**نطاق المراجعة:**
- كل ملفات `Models/` بما فيها `AppDbContext.cs`.
- كل ملفات `Controllers/`.
- `Program.cs`.
- `Security/` و`Validation/`.
- الـ Views والـ Migrations.
- بحث نصي في المستودع كله (عدا `bin` و`obj`) عن `Assessment` و`Enrollment` و`student_course_goal` و`StudentCourseGoal`.

لم يتم الاتصال بقاعدة البيانات ولم يُنفّذ أي SQL.

## 2. النتيجة الحالية

| # | النتيجة | الدليل |
|---|---|---|
| 1 | لا يوجد Student Model مستقل | `Models/` لا تحتوي أي Model للطالب |
| 2 | `User` هو الكيان الوحيد للأشخاص | `Models/User.cs`، و`DbSet<User> Users` في `Models/AppDbContext.cs:34` |
| 3 | لا يوجد Student Enrollment Model ولا جدول لتسجيل الطلاب في المقررات | `AppDbContext.cs:18-34` تعرّف 9 جداول فقط، ليس بينها جدول تسجيل |
| 4 | `User.ProgramId` يربط المستخدم ببرنامج. الحقل عام لكل الأدوار، والمستخدم يختاره بنفسه عند التسجيل | `Models/User.cs:10,30`، `AppDbContext.cs:298-300`، `Controllers/UserController.cs:102,116` |
| 5 | `CourseInstructor` يربط المدرس بالمقرر، لكن لا يستخدمه أي Controller أو View | `Models/CourseInstructor.cs:10,12,14`، `AppDbContext.cs:151-175` |
| 6 | `Course.Mark` علامة على مستوى المقرر (`decimal(18,2)`)، وليست علامة فردية لكل طالب، ولا يوجد لها Foreign Key إلى أي مستخدم | `Models/Course.cs:22`، `AppDbContext.cs:105-107`، `Views/Course/GetAllCourse.cshtml:216-225` |
| 7 | لا توجد جداول أو Models باسم Assessments أو Marks أو Results | `Models/`، `AppDbContext.cs`، `Migrations/` |
| 8 | لا توجد آلية فعلية لحساب CLO Achievement أو PLO Achievement | لا يوجد Service للحساب. الخدمات الموجودة هي `Security/UserPasswordService.cs` و`Validation/InputValidation.cs` و`Validation/EntityTimestamps.cs` فقط. `HomeController.Index` يعيد `View()` بلا بيانات |
| 9 | يوجد ربط PLO بـ CLO عبر `ProgramGoalCourseGoal` و`CorrelationLevel` (`nvarchar(10)` بلا قيم محددة). لا يوجد Endpoint يُنشئ هذا الربط، والجدول يُقرأ فقط في فحوص منع التعارض | `Models/ProgramGoalCourseGoal.cs:10,12,14`، `AppDbContext.cs:236-260`، `CourseController.cs:111`، `CourseGoalController.cs:107`، `ProgramController.cs:146`، `ProgramGoalController.cs:147` |
| 10 | `AppRoles.All` تحتوي `Admin` و`Instructor` فقط | `Security/AppRoles.cs:11` |
| 11 | `Student` و`ProgramCoordinator` معرّفان كثوابت فقط، ولم تُفعّل صلاحياتهما. الـ Policies الموجودة هي `AdminOnly` و`AdminOrInstructor` فقط | `Security/AppRoles.cs:7-8`، `Program.cs:102-103` |
| 12 | التسجيل العام ينشئ `Instructor` دائمًا | `Controllers/UserController.cs:123` |
| 13 | `Normalize` يحوّل أي دور غير معروف إلى `Instructor` | `Security/AppRoles.cs:17-20` |
| 14 | لا توجد آلية لعزل بيانات الطالب، ولا توجد حاليًا بيانات أكاديمية فردية للطلاب. كل دوال العرض تعيد جميع السجلات دون فلترة بالمستخدم الحالي | `GetAllCourse`، `GetCourseGoals`، `GetProgram`، `GetProgramGoals`، `GetAllCollage` |

### العلاقات الموجودة فعليًا (`AppDbContext.OnModelCreating`)

| العلاقة | المفتاح الأجنبي | سلوك الحذف | الدليل |
|---|---|---|---|
| Program 1:N User | `users.program_id` | بدون Cascade | `AppDbContext.cs:298-300` |
| Program 1:N Course | `courses.program_id` | Cascade | `AppDbContext.cs:119-122` |
| Program 1:N ProgramGoal | `program_goals.program_id` | Cascade | `AppDbContext.cs:230-233` |
| Course 1:N CourseGoal | `course_goals.course_id` | Cascade | `AppDbContext.cs:145-148` |
| Course 1:N CourseInstructor | `course_instructors.course_id` | Cascade | `AppDbContext.cs:167-170` |
| User 1:N CourseInstructor | `course_instructors.instructor_id` | بدون Cascade | `AppDbContext.cs:172-174` |
| CourseGoal N:M ProgramGoal | `program_goal_course_goal` | Cascade من جهة CLO فقط | `AppDbContext.cs:252-259` |
| CollegeGoal N:M ProgramGoal | `college_goal_program_goal` | Cascade من الجهتين | `AppDbContext.cs:80-88` |

لا توجد أي علاقة طالب ← مقرر، ولا طالب ← درجة.

## 3. جدول الوظائف

| الوظيفة | موجودة | مكتملة | الملفات المرتبطة | الملاحظات |
|---|---|---|---|---|
| Student Model مستقل | ❌ | — | — | يُستخدم `User` |
| دور Student | ⚠️ ثابت فقط | ❌ | `Security/AppRoles.cs` | خارج `All` وبلا Policy |
| إنشاء حساب طالب | ❌ | — | `Controllers/UserController.cs` | `Register` يعيّن `Instructor`، و`SetRole` يقبل قيم `All` فقط |
| ربط المستخدم ببرنامج | ✅ | ⚠️ | `Models/User.cs` | عام لكل الأدوار، ويختاره المستخدم بنفسه |
| تسجيل الطالب في المقررات | ❌ | — | — | لا يوجد Model |
| ربط المدرس بالمقرر | ⚠️ جدول فقط | ❌ | `Models/CourseInstructor.cs` | غير مستخدم |
| التقييمات | ❌ | — | — | لا يوجد Model |
| درجات الطالب الفردية | ❌ | — | — | لا يوجد Model |
| علامة المقرر | ✅ | — | `Models/Course.cs`، `Controllers/CourseController.cs` | قيمة واحدة لكل مقرر |
| تعريف CLOs | ✅ | ✅ | `Controllers/CourseGoalController.cs` | CRUD كامل |
| تعريف PLOs | ✅ | ✅ | `Controllers/ProgramGoalController.cs` | CRUD كامل |
| ربط CLO ← PLO | ⚠️ جدول فقط | ❌ | `Models/ProgramGoalCourseGoal.cs` | لا يوجد Endpoint لإنشائه |
| حساب CLO Achievement | ❌ | — | — | — |
| حساب PLO Achievement | ❌ | — | — | — |
| النتائج والتقارير | ❌ | — | `Controllers/HomeController.cs` | صفحة بلا بيانات |
| عزل بيانات الطالب | ❌ | — | كل دوال `Get*` | لا فلترة بالمستخدم الحالي |
| StudentOnly Policy | ❌ | — | `Program.cs:102-103` | — |
| التوجيه بعد الدخول حسب الدور | ❌ | — | `Controllers/UserController.cs:207` | الجميع يُوجَّهون إلى `Program/GetProgram` |

## 4. المخاطر الأمنية

| # | الخطر | الدليل |
|---|---|---|
| R1 | **تصعيد صامت للصلاحيات:** أي حساب في قاعدة البيانات دوره `Student` أو `ProgramCoordinator` أو أي قيمة غير معروفة يحصل على صلاحيات `Instructor`، لأن `Normalize` يعيد `Instructor` احتياطيًا. لا يمكن تعيين هذه القيم عبر `SetRole`، لكنها ممكنة عبر SQL مباشر أو استيراد بيانات | `Security/AppRoles.cs:17-20`، `Controllers/UserController.cs:191`، `Program.cs:92` |
| R2 | **التسجيل العام يمنح دور Instructor:** أي زائر يستطيع إنشاء حساب يقرأ كل البيانات الأكاديمية، وسيشمل ذلك الدرجات إن أُضيفت دون تقييد | `Controllers/UserController.cs:123` |
| R3 | **لا يوجد عزل على مستوى السجل:** إضافة `Student` إلى `AdminOrInstructor` ستكشف له كل البيانات | دوال `Get*` في `ProgramController` و`CourseController` و`CourseGoalController` و`ProgramGoalController` و`CollegeGoalController` |
| R4 | **أي Instructor يستطيع إنشاء CLOs أي مقرر أو تعديلها أو حذفها:** لا يوجد `AdminOnly` ولا تحقق من ملكية المقرر | `Controllers/CourseGoalController.cs:54,85,128` |
| R5 | **المستخدم يختار برنامجه بنفسه** عند التسجيل دون مراجعة | `Controllers/UserController.cs:102,116` |
| R6 | **الحذف المتسلسل:** حذف برنامج يحذف مقرراته وCLOs الخاصة بها. أي جداول درجات مستقبلية تُربط بنفس السلوك ستُحذف بصمت | `Models/AppDbContext.cs:121,147` |
| R7 | **أي دور ثالث يحصل على 403 بعد الدخول:** التوجيه ثابت إلى صفحة محمية بـ `AdminOrInstructor`، ورفض الوصول يعيد 403 مباشرة | `Controllers/UserController.cs:207`، `Program.cs:74-78` |

## 5. التوصيات المستقبلية

> **تنبيه:** كل ما في هذا القسم مقترحات فقط، ولم يُنفّذ أي منها. أسماء الجداول والـ Policies والخدمات الواردة هنا **غير موجودة** في المشروع.

### 5.1 Student Enrollment (مقترح)
- جدول `course_enrollments`: `student_id → users.id`، `course_id → courses.id`، `semester`.
- قيد `UNIQUE(student_id, course_id, semester)`، و`OnDelete(Restrict)`.

### 5.2 Assessments وStudent Marks (مقترح، بخيارين)
- **الخيار A، الأصغر:** جدول `student_course_goal_scores` (`enrollment_id`، `course_goal_id`، `score` من 0 إلى 100). تُدخل نسبة كل CLO مباشرة لكل طالب.
- **الخيار B، الأكثر تفصيلًا:** جداول `assessments` و`assessment_course_goals` و`student_assessment_marks`. تُدخل درجة كل تقييم، ثم تُشتق منها نسب CLO.
- في الخيارين: `OnDelete(Restrict)` لجداول الدرجات (لمعالجة R6).

### 5.3 حساب CLO/PLO Achievement (مقترح)
- Service للحساب، يعتمد على الجدول الموجود `program_goal_course_goal`.
- CLO% = الدرجة المخزّنة (الخيار A)، أو متوسط مرجّح للتقييمات المرتبطة بالـ CLO (الخيار B).
- PLO% = متوسط CLO% مرجّحًا بـ `CorrelationLevel`، مثل H=3 وM=2 وL=1، بعد تحديد قيمه المسموحة.
- يتطلب أولًا واجهة لإدارة ربط CLO ← PLO، لأنها غير موجودة حاليًا.

### 5.4 StudentOnly Policy (مقترح)
- إضافة `StudentOnly` إلى `AppPolicies` (`Security/AppRoles.cs`)، وتسجيلها في `Program.cs` بـ `RequireRole(AppRoles.Student)`.
- إضافة `Student` إلى `AppRoles.All` في نفس الخطوة.
- إبقاء `AdminOrInstructor` دون تغيير حتى لا يصل الطالب إلى أي صفحة حالية.

### 5.5 توجيه المستخدم حسب الدور (مقترح)
- تعديل التوجيه بعد الدخول في `Controllers/UserController.cs:207` ليعتمد على الدور (لمعالجة R7).

### 5.6 عزل بيانات كل طالب (مقترح)
- أي صفحة للطالب تفلتر دائمًا بـ `User.FindFirstValue(ClaimTypes.NameIdentifier)`، ولا تقبل `studentId` من الطلب، لمنع IDOR (لمعالجة R3).

### 5.7 مراجعة التسجيل العام وتعيين الأدوار (مقترح)
- مراجعة `Normalize` بحيث لا يحوّل الأدوار غير المعروفة إلى `Instructor` (لمعالجة R1). **قبل ذلك** يجب فحص قاعدة البيانات بحثًا عن حسابات بقيم أدوار غير معروفة، لأن أصحابها سيُمنعون من الدخول.
- قرار بشأن استمرار إنشاء `Instructor` عبر التسجيل العام (R2)، ومن البدائل أن ينشئ Admin الحسابات.
- مراجعة اختيار المستخدم لبرنامجه بنفسه (R5).
- تقييد تعديل CLOs بالمدرس المسؤول عن المقرر عبر `course_instructors` (لمعالجة R4).

## 6. القيود

- Read-Only Audit.
- لا تعديلات على الكود.
- لا تعديلات على Authentication.
- لا تعديلات على قاعدة البيانات.
- لا Migrations.
- لا Seed Data.
- لا اختبارات جديدة.

## 7. الحالة

**`Completed — Audit Only`**

لم يتم تنفيذ أي من الإصلاحات أو المقترحات.
