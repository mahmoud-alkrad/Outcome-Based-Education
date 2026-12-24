# Phase 10.4 — إصلاح OBE-19 (دقة علامات المقررات)

**المشروع:** OBE (ASP.NET Core MVC, .NET 8, EF Core 8.0.22, SQL Server)
**الفرع:** `feature/database-setup` (مبني على HEAD `0dc7052`)
**التاريخ:** 2026-11-29
**المرجع:** `PHASE_10_3_OBE19_MARK_PRECISION_INVESTIGATION_REPORT.md`
**النطاق:** OBE-19 فقط: دقة `Course.Mark` / العمود `courses.mark`

المسارات أدناه نسبية إلى `Outcome-Based-Education-OBE-system-main/OBE/` ما لم يُذكر غير ذلك.

---

## 1. المشكلة قبل الإصلاح

بحسب تقرير Phase 10.3:

- العمود `courses.mark` معرّف بالنوع `decimal(18, 0)` في النموذج والـ Migration والـ Snapshot. الـ scale = 0، فلا يمكن تخزين أي كسر عشري.
- التطبيق كان يقبل العلامات العشرية في كل المراحل حتى قاعدة البيانات:
  - حقل الإدخال بلا `step`.
  - فحص المتصفح الأصلي لا يعمل، لأن زر الحفظ خارج الـ form.
  - الـ Validation على الخادم يفحص فقط القيمة الفارغة والحد 10¹⁸.
- النتيجة: يظهر للمستخدم "Saved Successfully!" بينما تُخزَّن العلامة `87.5` كعدد صحيح (87 أو 88؛ لم يُتحقق من سلوك التقريب في وقت التشغيل).
- الخطر الأهم: إذا كان التخزين يقرّب، فإن `49.5` تُحفظ `50` وتُعرض كنجاح، لأن عتبة النجاح في الواجهة هي 50.

## 2. الملفات التي تم تعديلها / إنشاؤها

| الملف | النوع | التغيير |
|---|---|---|
| `Models/AppDbContext.cs` | معدّل | نوع العمود `decimal(18, 0)` ← `decimal(18, 2)` (السطر 106) مع تعليق (السطر 104) |
| `Migrations/AppDbContextModelSnapshot.cs` | معدّل | `HasColumnType("decimal(18, 2)")` (السطر 129) |
| `Migrations/20261129194000_Obe19MarkPrecision.cs` | **جديد** | Migration بعملية `AlterColumn` واحدة |
| `Migrations/20261129194000_Obe19MarkPrecision.Designer.cs` | **جديد** | نموذج الهدف للـ Migration (BuildTargetModel) |
| `Validation/InputValidation.cs` | معدّل | الحد الأقصى، فحص المنازل العشرية، رسالة الخطأ |
| `Views/Course/GetAllCourse.cshtml` | معدّل | `step="0.01"` وفحص المنازل العشرية في الطرف العميل |
| `PHASE_10_4_OBE19_MARK_PRECISION_FIX_REPORT.md` (جذر المستودع) | **جديد** | هذا التقرير |

**لم يُعدَّل:** `Models/Course.cs` (النوع `decimal?` مناسب أصلًا)، و`Controllers/CourseController.cs`، و`InitialCreate` وملف الـ Designer الخاص به، وأي ملف آخر.

## 3. التغييرات بالتفصيل

### 3.1 اختيار الدقة: `decimal(18, 2)`

اقترح الطلب `decimal(18,2)` ما لم توجد أسباب تقنية موثقة لغيره، وقد اعتُمد.

| البديل | سبب عدم اختياره الآن |
|---|---|
| `decimal(5,2)` (مفضّل في تقرير 10.3) | يتطلب **قرارًا تجاريًا** بأن العلامة من 100، وفحص بيانات بأن لا قيمة مخزنة ≥ 1000. لم يُتخذ هذا القرار بعد |
| `decimal(20,2)` | أوسع من اللازم. فائدته الوحيدة حفظ 18 خانة صحيحة لا معنى لها لعلامة |

**المحذور الوحيد في `(18,2)`:** عدد الخانات الصحيحة يقل من 18 إلى 16. أي قيمة مخزنة ≥ 10¹⁶ ستُفشل `ALTER COLUMN`، فالعملية ذرّية تفشل كاملة ولا تتغير البيانات. هذا لا يمس أي علامة واقعية، ويغطيه الفحص المسبق في §5.

**دقة 2 منازل عشرية:** تغطي العلامات الجزئية الشائعة (`.5`، `.25`، `.75`).

### 3.2 النموذج والـ Snapshot

```diff
 // Models/AppDbContext.cs
+            // OBE-19: scale 2 so fractional marks (e.g. 87.5) are stored; was decimal(18, 0), which dropped the fraction.
             entity.Property(e => e.Mark)
-                .HasColumnType("decimal(18, 0)")
+                .HasColumnType("decimal(18, 2)")
                 .HasColumnName("mark");

 // Migrations/AppDbContextModelSnapshot.cs
                     b.Property<decimal?>("Mark")
-                        .HasColumnType("decimal(18, 0)")
+                        .HasColumnType("decimal(18, 2)")
                         .HasColumnName("mark");
```

### 3.3 الـ Validation على الخادم (`Validation/InputValidation.cs`)

| السطر | قبل | بعد |
|---|---|---|
| 8-9 | `"Please enter a valid mark / يرجى إدخال علامة صحيحة"` | `"Please enter a valid mark (at most 2 decimal places) / يرجى إدخال علامة صحيحة (بحد أقصى منزلتين عشريتين)"` |
| 38 | `MarkColumnLimit = 10¹⁸` (18 خانة صحيحة) | `MarkColumnLimit = 10¹⁶` (16 خانة صحيحة، بما يطابق `decimal(18, 2)`) |
| 39 | — | `MarkMaxDecimals = 2` |
| 54-57 | `mark.HasValue && Math.Abs(mark.Value) < MarkColumnLimit` | يضاف شرط `decimal.Round(mark.Value, MarkMaxDecimals) == mark.Value` |

**السلوك الناتج (بحسب الكود، دون تشغيل):**

| القيمة | النتيجة |
|---|---|
| `87.5`، `87.50`، `87.500` | مقبولة وتُخزَّن بدقة. `87.500` تساوي `87.50` في المقارنة، وتخزينها في scale 2 بلا فقد |
| `87.555` | **مرفوضة (400)** برسالة العلامة، بدل أن تقرّبها قاعدة البيانات بصمت |
| فارغة أو غير رقمية | مرفوضة كما كانت (400) |

حالة الحد التي ذكرها تقرير 10.3 (V-5) لم تعد ممكنة: أي قيمة أقل من 10¹⁶ ولها منزلتان عشريتان كحد أقصى تتسع في `decimal(18,2)`، فلا يحدث تجاوز عند التخزين.

**لم يُضف أي نطاق (مثل 0–100).** لا يوجد قرار تجاري بذلك، وإضافته تغيير سلوك خارج نطاق الدقة (انظر §6).

`Controllers/CourseController.cs` لم يُعدَّل. يستدعي `IsValidMark` و`InvalidMarkMessage` في السطرين 35 و37، فيحصل على القواعد الجديدة تلقائيًا في الإنشاء والتعديل.

### 3.4 واجهة الإدخال (`Views/Course/GetAllCourse.cshtml`)

```diff
-                            <input type="number" id="Mark" required>
+                            <input type="number" id="Mark" required step="0.01">
 ...
-            if (mark.trim() === '' || isNaN(Number(mark))) {
-                alert('Please enter a valid mark / يرجى إدخال علامة صحيحة');
+            // OBE-19: at most 2 decimal places, as the server requires (courses.mark is decimal(18, 2)).
+            const markNum = Number(mark);
+            if (mark.trim() === '' || isNaN(markNum) || Math.round(markNum * 100) / 100 !== markNum) {
+                alert('Please enter a valid mark (at most 2 decimal places) / يرجى إدخال علامة صحيحة (بحد أقصى منزلتين عشريتين)');
                 return;
             }
```

- **`step="0.01"` (السطر 138):** المتصفح لم يعد يعتبر `87.5` قيمة غير مطابقة للخطوة، وأزرار الزيادة والنقصان تعمل بخطوة 0.01. لم يُضف `min` و`max`، لعدم وجود قرار بنطاق العلامة.
- **الفحص في الطرف العميل (296-300):** يطابق فحص الخادم ويعطي رسالة فورية قبل الإرسال. الخادم يبقى هو المرجع.
- **حد معروف في الفحص العميل:** طريقة `Math.round(x*100)/100` تعتمد على أعداد JavaScript العائمة. قد ترفض أعدادًا صحيحة ضخمة جدًا (أكبر تقريبًا من 9×10¹³) رغم أن الخادم يقبلها. هذا غير واقعي لعلامة، والخادم لا يتأثر.

### 3.5 العمليات الحسابية والعرض

لم يحتج أي منها إلى تعديل:
- **لا توجد عمليات حسابية على العلامات.**
- عتبة النجاح `< 50` (السطر 218) تعمل مع القيم العشرية كما هي.
- العرض يستخدم `String(value)`، فتظهر `87.5` كما هي.
- تعبئة نافذة التعديل (السطر 269) تضع القيمة العشرية في الحقل الذي أصبح يقبلها.

## 4. الـ Migration التي تم إنشاؤها

**`Migrations/20261129194000_Obe19MarkPrecision.cs`**، **ولم تُطبَّق على أي قاعدة بيانات.**

```csharp
protected override void Up(MigrationBuilder migrationBuilder)
{
    migrationBuilder.AlterColumn<decimal>(
        name: "mark", table: "courses",
        type: "decimal(18, 2)", nullable: true,
        oldClrType: typeof(decimal), oldType: "decimal(18, 0)", oldNullable: true);
}

protected override void Down(MigrationBuilder migrationBuilder)
{
    migrationBuilder.AlterColumn<decimal>(
        name: "mark", table: "courses",
        type: "decimal(18, 0)", nullable: true,
        oldClrType: typeof(decimal), oldType: "decimal(18, 2)", oldNullable: true);
}
```

**كُتبت يدويًا ولم تُولَّد بـ `dotnet ef migrations add`.** الأمر يبني المشروع تلقائيًا، والبناء ممنوع في هذه المرحلة. لضمان مطابقتها لما يولّده EF:

- **ملف الـ Designer** اشتُق آليًا من الـ Snapshot المحدَّث:
  - أُضيف `using Microsoft.EntityFrameworkCore.Migrations;`.
  - أُضيف `[Migration("20261129194000_Obe19MarkPrecision")]`.
  - غُيّر اسم الصنف إلى `Obe19MarkPrecision`، واسم الدالة إلى `BuildTargetModel`.
- **تحقق نصي (مقارنة ملفات، لا بناء):**
  - الـ Designer الجديد يختلف عن Designer الـ `InitialCreate` في **3 أسطر فقط**: معرّف الـ Migration، واسم الصنف، ونوع `Mark`.
  - جسم الـ Designer الجديد **مطابق تمامًا** للـ Snapshot المحدَّث.
  - تحققتُ قبل التعديل أن الـ Snapshot الأصلي مطابق لـ Designer الـ `InitialCreate`، أي لا توجد تغييرات نموذج سابقة غير مسجلة.
- **التنسيق:** UTF-8 مع BOM ونهايات CRLF، مثل ملفات الـ Migration الموجودة.
- **المعرّف** `20261129194000` يأتي بعد `20261121224914_InitialCreate`، فالترتيب صحيح.

**يجب التحقق منها في المرحلة النهائية:**
- `dotnet build`.
- `dotnet ef migrations list`: يجب أن تظهر.
- `dotnet ef migrations has-pending-model-changes`: يجب ألا توجد تغييرات معلّقة.
- `dotnet ef migrations script 20261121224914_InitialCreate 20261129194000_Obe19MarkPrecision`: يجب أن يحتوي على `ALTER TABLE [courses] ALTER COLUMN [mark] decimal(18, 2) NULL;` وإدخال سجل الـ history فقط.

## 5. نقاط تحتاج قرارًا أو معالجة لاحقة

| # | النقطة | النوع |
|---|---|---|
| 1 | **التحقق من الـ Migration** بالأوامر في §4 (بناء، list، has-pending-model-changes، script) | فحص في المرحلة النهائية |
| 2 | **فحص البيانات قبل التطبيق** (قراءة فقط، على كل بيئة): `SELECT COUNT(*) FROM courses WHERE ABS(mark) >= 10000000000000000`، ويجب أن تكون النتيجة 0 وإلا يفشل `ALTER`. ومعه `MIN`/`MAX`/عدد القيم `NULL` للتوثيق | قبل التطبيق |
| 3 | **التطبيق:** نسخة احتياطية كاملة، والتحقق من `__EFMigrationsHistory`، وتجربة على قاعدة اختبار منفصلة، ثم التطبيق في نافذة صيانة. ويُنشر الكود والـ schema معًا: الـ schema أولًا، أو في الوقت نفسه | قبل التطبيق |
| 4 | **`Down` يفقد البيانات:** الرجوع إلى `decimal(18,0)` يقرّب كل كسر حُفظ بعد الترقية. يجب أخذ نسخة احتياطية قبل أي rollback | تنبيه |
| 5 | **قرار تجاري: نطاق العلامة.** هل العلامة من 100؟ إن كان كذلك يُضاف فحص 0–100 على الخادم و`min="0" max="100"` في الحقل، ويمكن لاحقًا تضييق العمود إلى `decimal(5,2)` | يحتاج قرارك |
| 6 | **ثقافة الخادم (P-3 في تقرير 10.3):** التطبيق لا يحدد culture، وربط `decimal?` يتبع ثقافة الخادم. على خادم فاصله العشري `,` قد تُرفض `87.5` أو تُقرأ خطأً. لم يُعالَج هنا لأنه إعداد على مستوى التطبيق. يُقترح التحقق من ثقافة خادم النشر، أو تحديد ثقافة ثابتة في مرحلة منفصلة | يحتاج قرارًا |
| 7 | **سلوك التقريب الحالي (R-0):** لم يُقَس هل كانت `87.5` تُخزَّن 87 أم 88. يفيد ذلك في تقدير أثر البيانات القديمة إن وُجدت. أي كسر فُقد سابقًا **لا يُستعاد** بهذه الـ Migration | معلومة / اختياري |
| 8 | **اختبارات الانحدار** R-1…R-13 من تقرير 10.3 (§10) تنطبق، مع تعديل R-5 وR-10 لأن فحص النطاق لم يُضف: القيم السالبة وما فوق 100 ما زالت مقبولة | فحص في المرحلة النهائية |

## 6. ما لم يُغيَّر عمدًا (خارج النطاق)

- لا فحص لنطاق العلامة (0–100)، ولا `min`/`max` في الحقل: يحتاج قرارًا (النقطة 5).
- لا تغيير في إعدادات الـ culture (النقطة 6).
- لا تغيير في عتبة النجاح أو منطق العرض.
- `EditCourse` ما زال يعيد `Ok(course)` بالقيمة الموجودة في الذاكرة. بعد الإصلاح أصبحت هذه القيمة مطابقة لما يُخزَّن، لأن الـ Validation يمنع أكثر من منزلتين عشريتين.

## 7. تأكيد السلامة

- **لم يتم الاتصال بأي Database.**
- **لم تُطبَّق أي Migration**، ولم يُشغَّل `database update`. لم يُستخدم `dotnet ef` إطلاقًا في هذه المرحلة.
- **لم تُشغَّل أي Tests أو سيناريوهات.**
- **لم يُشغَّل Build** ولا أي فحص شامل.
- لم تُعرض أو تُقرأ أي credentials أو connection strings أو secrets.
- لا Commit ولا Push.

## 8. Git (عند كتابة التقرير)

**معدّلة (غير مضافة للـ index):**
- `Outcome-Based-Education-OBE-system-main/OBE/Migrations/AppDbContextModelSnapshot.cs`
- `Outcome-Based-Education-OBE-system-main/OBE/Models/AppDbContext.cs`
- `Outcome-Based-Education-OBE-system-main/OBE/Validation/InputValidation.cs`
- `Outcome-Based-Education-OBE-system-main/OBE/Views/Course/GetAllCourse.cshtml`

**جديدة (untracked):**
- `Outcome-Based-Education-OBE-system-main/OBE/Migrations/20261129194000_Obe19MarkPrecision.cs`
- `Outcome-Based-Education-OBE-system-main/OBE/Migrations/20261129194000_Obe19MarkPrecision.Designer.cs`
- `PHASE_10_4_OBE19_MARK_PRECISION_FIX_REPORT.md`
- `PHASE_10_3_OBE19_MARK_PRECISION_INVESTIGATION_REPORT.md`: من المرحلة السابقة، ما زال غير مُضاف

لا يوجد شيء في الـ index، ولم يُنفَّذ أي Commit أو Push.
