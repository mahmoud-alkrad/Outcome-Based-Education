# Phase 12.3 — Student Enrollment & Academic Records Database Design Audit

Date: 2026-12-08 · Base: HEAD `e5b8077` (`feature/openai-chat-integration`) · Read-Only Design Audit
Paths are relative to `Outcome-Based-Education-OBE-system-main/OBE/` unless they are repo-root reports.

التصنيفات المستخدمة في التقرير:
- **[CURRENT IMPLEMENTATION]** الموجود فعليًا في الكود.
- **[PROPOSED DESIGN]** تصميم مقترح غير موجود في المشروع.
- **[RECOMMENDATION]** توصية.
- **[REQUIRES USER APPROVAL]** قرار يحتاج موافقة قبل أي تنفيذ.

## 1. الملخص التنفيذي

- **[CURRENT IMPLEMENTATION]** قاعدة البيانات فيها 9 جداول تصف الأهداف فقط. لا يوجد أي جدول للطلاب أو التسجيل أو التقييمات أو الدرجات أو النتائج.
- **[CURRENT IMPLEMENTATION]** الحقلان `course_instructors.semester` و`program_goal_course_goal.correlation_level` موجودان، لكن لا يقرأ أي منهما أي كود أو View، وليس لهما قيم معرّفة.
- **[CURRENT IMPLEMENTATION]** لا توجد قيود فريدة (Unique) على جداول الربط. يمكن تكرار ربط نفس CLO بنفس PLO، وتكرار تعيين نفس المدرس لنفس المقرر.
- **[CURRENT IMPLEMENTATION]** **Dataset V1.5 غير موجود في المستودع**، لا ملفات بيانات ولا توثيق له، فلم يكن ممكنًا تحليل التوافق معه (القسم 8).
- **[RECOMMENDATION]** الخيار B (درجات قائمة على التقييمات)، بأربعة جداول جديدة إضافية لا تغيّر أي عمود موجود، مع `Restrict` و`NoAction` لكل المفاتيح الأجنبية الجديدة.
- **[REQUIRES USER APPROVAL]** هناك 12 قرارًا تحتاج موافقة قبل أي تنفيذ (القسم 9.3).

## 2. البنية الحالية لقاعدة البيانات [CURRENT IMPLEMENTATION]

**المصادر:**
- `Models/*.cs` و`Models/AppDbContext.cs`.
- `Migrations/20261121224914_InitialCreate.cs` و`Migrations/20261129194000_Obe19MarkPrecision.cs`.
- `Migrations/AppDbContextModelSnapshot.cs`.

الحزمة المستخدمة EF Core 8.0.22 مع SQL Server (`OBE.csproj:11-17`).

### 2.1 الكيانات والـ DbSets (`AppDbContext.cs:18-34`)

| DbSet | الجدول | PK | الحقول |
|---|---|---|---|
| `Users` | `users` | `id` (identity) | program_id?, name_ar, name_en, email, password, role (nvarchar 20، الافتراضي `'Instructor'`)، is_active (الافتراضي true)، created_at، updated_at |
| `Programs` | `programs` | `id` | code, name_ar, name_en, isActive, created_at, updated_at |
| `Courses` | `courses` | `id` | program_id?, code, name_ar, name_en, mark decimal(18,2), created_at, updated_at |
| `CourseGoals` | `course_goals` | `id` | course_id?, code, description_ar/en, created_at, updated_at |
| `ProgramGoals` | `program_goals` | `id` | program_id?, code, title_ar/en, description_ar/en, created_at, updated_at |
| `CollegeGoals` | `college_goals` | `id` | code, title_ar/en, description_ar/en, created_at, updated_at |
| `CourseInstructors` | `course_instructors` | `id` | course_id?, instructor_id?, semester nvarchar(50)، created_at |
| `ProgramGoalCourseGoals` | `program_goal_course_goal` | `id` | program_goal_id?, course_goal_id?, correlation_level nvarchar(10)، created_at |
| `CollegeGoalProgramGoals` | `college_goal_program_goal` | `id` | college_goal_id?, program_goal_id?, created_at |

**الأعراف المتبعة:**
- أسماء الجداول والأعمدة snake_case.
- المفتاح الأساسي `id` من نوع int identity.
- القيمة الافتراضية لـ `created_at` و`updated_at` هي `getdate()`، والتطبيق يكتب UTC عبر `Validation/EntityTimestamps.cs`.
- **كل المفاتيح الأجنبية تقبل null.**

### 2.2 المفاتيح الأجنبية وسلوك الحذف

| FK | من ← إلى | سلوك الحذف | المصدر |
|---|---|---|---|
| `users.program_id` | users ← programs | NoAction | `AppDbContext.cs:298-300` |
| `courses.program_id` | courses ← programs | **Cascade** | `AppDbContext.cs:119-122` |
| `program_goals.program_id` | program_goals ← programs | **Cascade** | `AppDbContext.cs:230-233` |
| `course_goals.course_id` | course_goals ← courses | **Cascade** | `AppDbContext.cs:145-148` |
| `course_instructors.course_id` | course_instructors ← courses | **Cascade** | `AppDbContext.cs:167-170` |
| `course_instructors.instructor_id` | course_instructors ← users | NoAction | `AppDbContext.cs:172-174` |
| `program_goal_course_goal.course_goal_id` | ← course_goals | **Cascade** | `AppDbContext.cs:252-255` |
| `program_goal_course_goal.program_goal_id` | ← program_goals | NoAction | `AppDbContext.cs:257-259` |
| `college_goal_program_goal.*` | ← college_goals و program_goals | **Cascade** | `AppDbContext.cs:80-88` |

**سلسلة الحذف الحالية:** حذف `programs` يحذف `courses`، ثم `course_goals`، ثم `program_goal_course_goal`، وفي الفرع نفسه يحذف `course_instructors`.

### 2.3 القيود الفريدة والفهارس (`InitialCreate.cs:233-294`)

- **Unique:** `users.email`، و`programs.code` (بفلتر `[code] IS NOT NULL`). لا يوجد غيرهما.
- **فهارس عادية:** فهرس واحد على كل FK (`IX_*`).
- **غير موجود:**
  - Unique على `courses.code` أو `course_goals.code` أو `program_goals.code`.
  - Unique على الزوج `(program_goal_id, course_goal_id)`.
  - Unique على `(course_id, instructor_id, semester)`.
  - Unique على `(college_goal_id, program_goal_id)`.

### 2.4 حقول قابلة لإعادة الاستخدام

| الحقل | الاستخدام الممكن | تحفظ |
|---|---|---|
| `users.id` و`users.role` | هوية الطالب ودوره | `Normalize` يحوّل `Student` إلى `Instructor` (`Security/AppRoles.cs:17-20`) |
| `users.program_id` | برنامج الطالب | يختاره المستخدم بنفسه عند التسجيل (`Controllers/UserController.cs:102,116`)، فلا يصلح أساسًا للصلاحيات |
| `course_instructors` | نطاق صلاحيات المدرس | غير مستخدم، بلا Unique، و`semester` نص حر |
| `program_goal_course_goal.correlation_level` | ترجيح PLO | بلا قيم معرّفة، ولا يقرأه أو يكتبه أي كود |
| `course_goals` | الـ CLOs التي ستُقاس | — |
| `courses.mark` | **لا يصلح** للدرجات الفردية | قيمة واحدة لكل مقرر، ومعناها غير موثّق |

### 2.5 ملاحظات بنيوية مهمة

- **مقررات مشتركة:** `courses.program_id` يقبل null، والكود يصرّح بذلك ("Shared courses may have no program" في `CourseController.ValidateCourse`). CLOs هذه المقررات لا يربطها شيء ببرنامج محدد، وهذا يؤثر على حساب PLO.
- **لا يوجد Endpoint يكتب في `program_goal_course_goal`.** الجدول يُقرأ فقط في فحوص منع التعارض: `CourseController.cs:111`، و`CourseGoalController.cs:107`، و`ProgramController.cs:146`، و`ProgramGoalController.cs:147`.
- **[CURRENT IMPLEMENTATION، حسب تقارير سابقة لم يُتحقق منها في هذه المرحلة]** تقارير G-12 وG-13 توثّق أن قاعدة البيانات المستخدمة `OBE` فارغة، وأن الـ Migrations الاثنتين مطبّقة عليها. لم يتم الاتصال بقاعدة البيانات في هذه المرحلة.

### 2.6 الكيانات والعلاقات الناقصة

ناقص: تسجيل الطالب في مقرر، التقييمات، ربط التقييم بالـ CLO، درجة الطالب في التقييم، نتائج CLO وPLO، تعيين منسق البرنامج لبرنامجه، وتعريف الفصول والأعوام الدراسية.

## 3. تصميم تسجيل الطالب [PROPOSED DESIGN]

```
course_enrollments
  id               int identity PK
  student_id       int NOT NULL  → users.id        OnDelete: Restrict
  course_id        int NOT NULL  → courses.id      OnDelete: Restrict
  academic_year    nvarchar(9) NOT NULL   e.g. "2026/2027"
  semester         nvarchar(50) NOT NULL  (نفس طول course_instructors.semester)
  status           nvarchar(20) NOT NULL DEFAULT 'Active'
  created_at       datetime2 NULL DEFAULT getdate()
  updated_at       datetime2 NULL DEFAULT getdate()

  UNIQUE (student_id, course_id, academic_year, semester)
  INDEX  (course_id, academic_year, semester)   -- قوائم الشعبة للمدرس
  (student_id يغطيه أول عمود في الـ UNIQUE)
```

**منع تكرار التسجيل مع السماح بإعادته في فصل آخر:**

- القيد `UNIQUE(student_id, course_id, academic_year, semester)` يمنع على مستوى قاعدة البيانات تسجيل نفس الطالب في نفس المقرر مرتين في نفس الفصل من نفس العام.
- يسمح القيد بإعادة المقرر في فصل أو عام آخر.
- `semester` وحده لا يكفي: بدون `academic_year` سيُمنع الطالب من إعادة المقرر في «الفصل الأول» من عام لاحق. لذلك يُقترح `academic_year`.
- **[RECOMMENDATION]** يتحقق التطبيق أيضًا قبل الحفظ ويعرض رسالة واضحة. القيد يبقى الضمان النهائي ضد الطلبات المتزامنة، بنفس نمط `users.email` و`InputValidation.TrySaveChanges` الحالي.

**قرارات تصميمية:**

| العنصر | الاقتراح | السبب |
|---|---|---|
| FKs بـ `NOT NULL` | نعم | بخلاف الجداول الحالية. تسجيل بلا طالب أو بلا مقرر لا معنى له |
| `OnDelete(Restrict)` على `course_id` | نعم | حذف مقرر أو برنامج لن يمسح السجلات الأكاديمية بصمت. `DeleteCourse` و`DeleteProgram` يعالجان رفض قاعدة البيانات أصلًا عبر `TrySaveChanges` ويعيدان رسالة عامة |
| `OnDelete(Restrict)` على `student_id` | نعم | لا يوجد حاليًا حذف للمستخدمين، والتعطيل يتم بـ `is_active` |
| تحقق أن `student_id` طالب فعلًا | في التطبيق | قاعدة البيانات لا تستطيع فرض أن دور المستخدم Student عبر FK |
| `status` | `Active` / `Withdrawn` / `Completed` | المنسحب يُستبعد من الحساب دون حذف سجلّه |

**[REQUIRES USER APPROVAL]:**
- صيغة `academic_year` وقيم `semester` المسموحة.
- هل يجب توحيدها مع `course_instructors.semester`؟
- قيم `status`.

## 4. مقارنة الخيار A بالخيار B [PROPOSED DESIGN]

**الخيار A، نسب CLO مباشرة:**
```
student_course_goal_scores (id, enrollment_id → course_enrollments, course_goal_id → course_goals, score decimal(5,2) 0–100)
UNIQUE (enrollment_id, course_goal_id)
```

**الخيار B، درجات قائمة على التقييمات:**
```
assessments              (id, course_id → courses, academic_year, semester, name, max_mark decimal(7,2) > 0, weight decimal(5,2))
assessment_course_goals  (id, assessment_id → assessments, course_goal_id → course_goals, weight decimal(5,2))
                         UNIQUE (assessment_id, course_goal_id)
student_assessment_marks (id, enrollment_id → course_enrollments, assessment_id → assessments, mark decimal(7,2) 0..max_mark)
                         UNIQUE (enrollment_id, assessment_id)
```

| المعيار | A | B |
|---|---|---|
| عدد الجداول (مع التسجيل) | 2 | 4 |
| تعقيد التنفيذ والواجهات | منخفض | متوسط |
| المرونة (تقييم واحد يغطي عدة CLOs) | ❌ | ✅ |
| قابلية التتبع (من أين جاءت نسبة CLO؟) | ❌ رقم نهائي بلا مصدر | ✅ يمكن تتبّعها إلى كل امتحان وواجب |
| إعادة الحساب بعد تعديل الأوزان | ❌ تتطلب إعادة الإدخال | ✅ تلقائية |
| التقارير (أداء تقييم معين، توزيع الدرجات) | ❌ | ✅ |
| أدلة الاعتماد الأكاديمي | ضعيفة | قوية |
| عبء إدخال المدرس | نسبة لكل CLO لكل طالب | درجة لكل تقييم لكل طالب، وهو ما يملكه المدرس فعلًا |
| التوسع المستقبلي | يحتاج إعادة تصميم للانتقال إلى B | يمكن إضافة أسئلة أو مكونات تقييم لاحقًا |

**مخاطر قاعدة بيانات مشتركة:**
- SQL Server يرفض **مسارات Cascade متعددة**. مثال: `student_assessment_marks` يصل إلى `courses` عبر `course_enrollments` وعبر `assessments`. في الخيار A، `student_course_goal_scores` يصل إلى `courses` عبر `course_goals` وعبر `course_enrollments`.
- لذلك يجب أن تكون كل المفاتيح الأجنبية الجديدة `Restrict` أو `NoAction`.
- **تحقق اتساق بين الجداول (في التطبيق):** يجب أن يكون `assessment.course_id = enrollment.course_id`، و`course_goal.course_id = assessment.course_id`، وأن يتطابق الفصل والعام بين التقييم والتسجيل. قيود FK البسيطة لا تفرض هذا.

## 5. البنية الموصى بها للسجلات الأكاديمية [RECOMMENDATION]

**التوصية: الخيار B**، للأسباب التالية:
1. **التتبع والأدلة:** نسب تحقق CLO وPLO تُستخدم عادة كأدلة اعتماد، والخيار B يحتفظ بالمصدر الخام لكل رقم.
2. **المدرس يُدخل ما يملكه فعلًا،** وهو درجات التقييمات، ولا يُطلب منه حساب نسب CLO يدويًا.
3. **تغيير الأوزان لا يتطلب إعادة إدخال البيانات.**
4. **الانتقال من A إلى B لاحقًا مكلف،** والعكس ليس مطلوبًا.

**[REQUIRES USER APPROVAL]** الخيار A مقبول فقط إذا كانت المؤسسة تجمع نسب CLO جاهزة من خارج النظام. هذا قرار عملي يعود إلى صاحب المشروع.

**البنية المقترحة كاملة (4 جداول جديدة، كلها إضافية):**

```
users ──< course_enrollments >── courses ──< assessments ──< assessment_course_goals >── course_goals
                │                                  │
                └──────< student_assessment_marks >┘
```

- لا تعديل على أي جدول أو عمود موجود.
- كل المفاتيح الأجنبية الجديدة `NOT NULL` و`Restrict`.
- **[PROPOSED DESIGN] قيود إضافية مقترحة على الجداول الموجودة** (كل منها قرار منفصل يحتاج موافقة، ويتطلب فحص البيانات من التكرار أولًا):
  - `UNIQUE(program_goal_id, course_goal_id)` على `program_goal_course_goal`.
  - `UNIQUE(course_id, instructor_id, semester)` على `course_instructors`.

## 6. تصميم حساب تحقق CLO وPLO

### 6.1 ما يوفره الموجود [CURRENT IMPLEMENTATION]
- `program_goal_course_goal` يربط CLO بـ PLO.
- `correlation_level` نص بطول 10 أحرف، **بلا أي قيم معرّفة**: لا Enum، ولا Check constraint، ولا تحقق في الكود، ولا أي كود يقرأه.
- لا توجد قاعدة عمل موثّقة في الكود لأي حساب. كل ما يلي اقتراحات.

### 6.2 تعريفات ناقصة [REQUIRES USER APPROVAL]

| # | التعريف الناقص | أمثلة شائعة (ليست قواعد قائمة) |
|---|---|---|
| D1 | قيم `CorrelationLevel` وأوزانها | `H`/`M`/`L` = 3/2/1، أو 1–3 |
| D2 | حد النجاح في CLO للطالب | 60% أو 70% |
| D3 | الهدف على مستوى الشعبة | 70% من الطلاب يتجاوزون الحد |
| D4 | معالجة الدرجة الغائبة | استبعاد، أو صفر، أو منع الحساب |
| D5 | هل يجب أن يكون مجموع أوزان التقييمات 100%؟ | — |
| D6 | المقررات المشتركة (`program_id` = null): كيف تُحتسب ضمن PLO برامج متعددة؟ | — |

### 6.3 طرق حساب مقترحة [PROPOSED DESIGN]

- **CLO للطالب الواحد:**
  `Σ (mark / max_mark) × w(assessment, clo)` مقسومًا على `Σ w(assessment, clo)`، على التقييمات المرتبطة بالـ CLO.
- **CLO للشعبة:** نسبة الطلاب الذين تجاوزوا D2، أو متوسط النسب.
- **PLO للطالب أو الشعبة:**
  `Σ CLO% × weight(correlation_level)` مقسومًا على `Σ weight`، على الـ CLOs المرتبطة بالـ PLO.
- **[RECOMMENDATION]** تُحسب النتائج عند الطلب في Service، ولا تُخزَّن في المرحلة الأولى. هذا يمنع بقاء نتائج قديمة بعد تعديل الدرجات أو الأوزان. التخزين المؤقت (Snapshots) يُقرَّر لاحقًا إن احتاجه الأداء.

### 6.4 منع الحساب من بيانات ناقصة أو خاطئة [RECOMMENDATION]

1. لا تُحسب CLO إذا لم يرتبط بها أي تقييم، وتظهر «غير قابلة للقياس» بدل 0%.
2. لا تُحسب CLO لطالب ما دامت تنقصه درجات، أو تُعلَّم «ناقصة»، حسب D4.
3. تُستبعد التسجيلات `Withdrawn`.
4. يُرفض أو يُعلَّم أي `correlation_level` خارج القيم المعتمدة في D1.
5. يجب أن يكون الـ CLO والـ PLO من نفس البرنامج، أي `courses.program_id = program_goals.program_id`. وتُعالج المقررات المشتركة حسب D6.
6. قيود قاعدة البيانات تضمن `0 ≤ mark ≤ max_mark` و`max_mark > 0` و`weight > 0`، لتجنّب القسمة على صفر.
7. تتحقق القيود الفريدة المقترحة من عدم تكرار الربط، لأن التكرار سيضاعف الوزن.

## 7. الأمان وعزل البيانات [RECOMMENDATION، لا تنفيذ]

**الوضع الحالي [CURRENT IMPLEMENTATION]:**
- الصلاحيات على مستوى الدور فقط: `AdminOnly` و`AdminOrInstructor` (`Program.cs:102-103`).
- لا يوجد أي فلترة على مستوى السجل.
- أي Instructor يعدّل أي CLO (`CourseGoalController.cs:54,85,128`).

| الدور | النطاق المقترح | مصدر النطاق |
|---|---|---|
| Student | تسجيلاته ودرجاته ونتائجه فقط، للقراءة | `course_enrollments.student_id = NameIdentifier` من الـ Cookie |
| Instructor | المقررات المعيّن عليها في فصل محدد: إدارة التقييمات وإدخال الدرجات وقراءة نتائج شعبته | `course_instructors (course_id, instructor_id, semester)` |
| ProgramCoordinator | PLOs برنامجه وربطها بالـ CLOs، وتقارير برنامجه | **[PROPOSED DESIGN]** جدول تعيين جديد `program_coordinators (user_id, program_id)` يديره Admin |
| Admin | كل شيء | — |

**لماذا لا يُعتمد `users.program_id` لصلاحيات المنسق:** هذا الحقل يختاره المستخدم بنفسه عند التسجيل العام (`UserController.cs:102,116`)، فاعتماده يعني أن أي شخص يمنح نفسه نطاق برنامج.

**منع التلاعب بالمعرّفات والروابط (IDOR):**
1. صفحات الطالب لا تقبل `studentId` من الطلب إطلاقًا. المعرّف يُؤخذ من `ClaimTypes.NameIdentifier` فقط.
2. كل طلب يحمل `enrollmentId` أو `assessmentId` أو `courseId` يُحمَّل من قاعدة البيانات **مع شرط الملكية في نفس الاستعلام**، مثل `Where(e => e.Id == id && e.StudentId == currentUserId)`، وليس بالتحميل ثم الفحص.
3. عند عدم الملكية يُعاد 404 وليس 403، حتى لا يُكشف وجود السجل.
4. التحقق من نطاق المدرس على مستوى الخادم في كل عملية كتابة، وليس بالاعتماد على إخفاء الأزرار.
5. المدرس لا يرى إلا تسجيلات المقررات المعيّن عليها، حتى في القوائم المنسدلة.

**[REQUIRES USER APPROVAL] متطلبات مسبقة تمس Authentication وAppRoles، ولا يمكن تجنبها لتفعيل الأدوار:**
- إضافة `Student` و`ProgramCoordinator` إلى `AppRoles.All`.
- مراجعة `Normalize`.
- Policies جديدة.
- توجيه بعد الدخول حسب الدور.

هذه موثّقة في `PHASE_12_2_STUDENT_ENROLLMENT_AUDIT.md`، القسم 5.

## 8. التوافق مع Dataset V1.5

**[CURRENT IMPLEMENTATION] قيد صريح: Dataset V1.5 غير متاح في المستودع.** تم البحث في المستودع كله (عدا `.git` و`bin` و`obj` و`wwwroot/lib`):
- لا توجد ملفات `.csv` أو `.xlsx` أو `.xls` أو `.sql` أو `.bak` أو `.bacpac`، ولا أي ملف باسم dataset أو seed.
- ملفات JSON الموجودة إعدادات فقط (`appsettings*.json` و`launchSettings.json` وملفات `.vs`).
- لا يوجد أي ذكر لـ "Dataset V1.5" أو "V1.5" في الكود أو التقارير. التطابق الوحيد لكلمة "dataset" في `PHASE_9_2_HISTORY_CLEANUP_PREPARATION_REPORT.md:151`، وهو عن مخزّنات أدوات فحص الأسرار، ولا علاقة له بالبيانات.

**ما لا يمكن تحديده دون الملف:** أي كيانات Dataset V1.5 تقابل الجداول الحالية، وما الذي ينقصه، وهل فيه تسجيلات أو درجات. لم يُفترض شيء من ذلك.

**ما يمكن قوله من التصميم وحده [PROPOSED DESIGN]:**
- الجداول المقترحة إضافية بالكامل، فلن تتعارض مع أي بيانات تُستورد إلى الجداول التسعة الحالية.
- **قبل أي استيراد يجب مراجعة:**
  1. تكرار الأزواج في `program_goal_course_goal` و`course_instructors`، لأنه لا يوجد Unique يمنعه.
  2. قيم `correlation_level` الواردة ومطابقتها لـ D1.
  3. صيغة `semester`.
  4. المقررات التي `program_id` فيها null والمربوطة CLOs بـ PLOs.
  5. ربط CLO وPLO من برنامجين مختلفين.
  6. قيم `users.role` غير المعروفة، لأنها ستحصل على صلاحيات Instructor (R1 في Phase 12.2).
  7. تكرار رموز المقررات، لأن `courses.code` بلا Unique.
- **[REQUIRES USER APPROVAL]** يلزم توفير ملف Dataset V1.5 أو تحديد مكانه لإكمال هذا القسم.

## 9. المخاطر والأسئلة المفتوحة والقرارات

### 9.1 المخاطر

| # | الخطر | الأثر |
|---|---|---|
| DR1 | Cascade من `programs` إلى `courses` إلى `course_goals`. إذا رُبطت جداول الدرجات بـ Cascade فستُحذف بصمت | فقدان سجلات أكاديمية |
| DR2 | مسارات Cascade متعددة | فشل الـ Migration على SQL Server |
| DR3 | عدم اتساق بين الجداول (تقييم من مقرر غير مقرر التسجيل) | نتائج خاطئة؛ لا تمنعه FK |
| DR4 | تكرار الربط في `program_goal_course_goal` | مضاعفة الأوزان |
| DR5 | `correlation_level` بلا قيم | استحالة الحساب أو نتائج عشوائية |
| DR6 | `users.program_id` يختاره المستخدم بنفسه | منح نطاق برنامج غير مستحق |
| DR7 | R1 من Phase 12.2: `Normalize` يحوّل `Student` إلى `Instructor` | طالب بصلاحيات مدرس |
| DR8 | `course_instructors` غير مستخدم وغير مُعبّأ | عزل المدرس لن يعمل قبل تعبئته وبناء واجهته |

### 9.2 أسئلة مفتوحة
1. أين ملف Dataset V1.5؟ وهل يحتوي طلابًا أو تسجيلات أو درجات؟
2. هل `courses.mark` علامة نجاح، أم يجب تجاهله في التصميم الجديد؟
3. كيف تُعامل المقررات المشتركة في حساب PLO؟
4. من ينشئ حسابات الطلاب، وكيف يُحدَّد برنامج الطالب؟

### 9.3 قرارات تحتاج موافقة [REQUIRES USER APPROVAL]

| # | القرار |
|---|---|
| A1 | اعتماد الخيار B أو الخيار A |
| A2 | صيغة `academic_year` وقيم `semester`، وتوحيدها مع `course_instructors` |
| A3 | قيم `enrollment.status` |
| A4 | قيم `CorrelationLevel` وأوزانها (D1) |
| A5 | حد نجاح CLO وهدف الشعبة (D2، D3) |
| A6 | معالجة الدرجات الغائبة (D4) ومجموع الأوزان (D5) |
| A7 | معالجة المقررات المشتركة (D6) |
| A8 | حساب النتائج عند الطلب بدل تخزينها |
| A9 | `Restrict` لكل المفاتيح الأجنبية الجديدة |
| A10 | إضافة Unique على جداول الربط الحالية، بعد فحص البيانات |
| A11 | جدول `program_coordinators` لتعيين المنسقين |
| A12 | تعديلات `AppRoles` والـ Authentication اللازمة لتفعيل الأدوار |

## 10. تأكيد عدم التعديل

- **أثناء المراجعة:** لم يُنشأ أو يُعدَّل أو يُحذف أي ملف. الأوامر المنفّذة كلها للقراءة فقط: `find` و`grep` و`ls` و`git status` و`git log`.
- **هذا التقرير** هو الملف الوحيد المُنشأ، وأُنشئ لاحقًا بطلب صريح من صاحب المشروع.
- لم يُعدَّل أي ملف كود أو تقرير سابق.
- لم يُتصل بقاعدة البيانات، ولم يُنفّذ SQL، ولم تُشغَّل Migrations أو `database update`، ولم تُنشأ ملفات Migration، ولم يُستورد أي شيء ولا Seed.
- لم يتم Stage أو Commit أو Push.
- بقيت تعديلات شجرة العمل السابقة كما هي (`Controllers/CourseController.cs` و`Views/Course/GetAllCourse.cshtml` والملفات غير المتتبَّعة).

**الحالة:** `Completed — Design Audit Only`. لم يُنفّذ أي من المقترحات.
