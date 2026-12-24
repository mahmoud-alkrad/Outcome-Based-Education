# Phase 12.1 — Student Role Foundation

Date: 2026-12-08 · Base: HEAD `e171c49` (`feature/openai-chat-integration`) · Uncommitted
Paths are relative to `Outcome-Based-Education-OBE-system-main/OBE/`.

## 1. الهدف

إضافة تعريفَي `Student` و`ProgramCoordinator` كبنية أولية للأدوار (Constants فقط)، دون تفعيل أي صلاحيات لهما في هذه المرحلة.

## 2. الملف المعدّل

- `Security/AppRoles.cs`

## 3. التغييرات

- إضافة `public const string Student = "Student";`
- إضافة `public const string ProgramCoordinator = "ProgramCoordinator";`
- إبقاء `AppRoles.All` مقتصرة على `Admin` و`Instructor`:
  ```csharp
  public static readonly IReadOnlyList<string> All = new[] { Admin, Instructor };
  ```
- عدم تعديل `Normalize`.
- عدم تعديل `AppPolicies`.

**سبب إبقاء `All` دون تغيير:** `All` تُستخدم في `AppRoles.Normalize` (المستدعاة في `UserController.cs:191` و`Program.cs:92`) وفي `UserController.SetRole` (`UserController.cs:226`). لو أُضيف الدوران إليها لأصبح بإمكان المدير تعيينهما، ولأصبح المستخدم الذي يحمل أحدهما في قاعدة البيانات يحتفظ به بدل التحويل إلى `Instructor`. هذا تغيير في السلوك خارج نطاق هذه المرحلة، لذلك أُزيلا من `All` مؤقتًا.

```diff
@@ -4,6 +4,8 @@ public static class AppRoles
 {
     public const string Admin = "Admin";
     public const string Instructor = "Instructor";
+    public const string Student = "Student";
+    public const string ProgramCoordinator = "ProgramCoordinator";
 
     /// <summary>Roles that may be assigned. Public registration always uses <see cref="Instructor"/>.</summary>
     public static readonly IReadOnlyList<string> All = new[] { Admin, Instructor };
```

## 4. التحقق

- أكّد `git diff` إضافة سطرين فقط في `AppRoles.cs`.
- Build succeeded (`dotnet build --no-restore -p:CustomAfterMicrosoftCommonTargets=`, .NET SDK 8.0.403).
- 0 Warnings.
- 0 Errors.

**ملاحظة عن بيئة البناء:** عند تشغيل البناء من طرفية VS Code فشل بالخطأ `MSB4062`. السبب أن إضافة C# Dev Kit تحقن الملف `Microsoft.NET.ProjectData.targets` عبر متغيري البيئة `CustomAfterMicrosoftCommonTargets` و`CustomAfterMicrosoftCommonCrossTargetingTargets`، وهذا الملف يتطلب .NET 10. المشكلة في البيئة وليست في الكود، وقد نجح البناء بعد إلغاء هذين المتغيرين.

**نطاق البناء:** شمل البناء شجرة العمل كما هي، بما فيها تعديلات سابقة غير مُلتزَمة (Uncommitted) لا علاقة لها بهذه المرحلة في `Controllers/CourseController.cs` و`Views/Course/GetAllCourse.cshtml`.

لم تُشغَّل اختبارات آلية (Tests).

## 5. القيود

- لم يتم تعديل Authentication.
- لم يتم تعديل قاعدة البيانات.
- لم يتم إنشاء Migrations.
- لم يتم تغيير صلاحيات Controllers.

## 6. الحالة

- **Completed — Foundation Only.**
- صلاحيات `Student` و`ProgramCoordinator` لم تُنفّذ بعد.
