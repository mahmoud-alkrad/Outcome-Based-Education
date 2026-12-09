# Stage 1 — Read-only Import Validation Report (Dataset V1.5 → Program SE)

Date: 2026-12-10 · Branch `feature/openai-chat-integration` · HEAD `cd1f119`
Database: `OBE` on `DESKTOP-JB6SO1P`, read with `SELECT` only.

## Verdict

**Stage 1: PASS.**
- All 73 confirmed courses are valid and ready for import into program SE.
- The 5 `مراجعة` courses are excluded exactly as approved.
- No errors, no conflicts, no warnings.

**Stage 2 can begin only after** the migration gate (IP16-D5) is completed and Stage 2 is separately approved. See §8 for the other preconditions.

## 1. Scope and approvals applied

| Item | Basis |
|---|---|
| Program `SE` / Software Engineering / هندسة البرمجيات, `isActive = true` | PG1. The CSV still says `مراجعة` and calls the code "assumed"; PG1 overrides that |
| The 78 English names are approved (the CSV says `Provisional`) | EN2 and Q15.7. The CSV label is overridden, and the CSV itself is not changed |
| Import the 73 courses with status `مؤكد` | This request |
| Exclude 182108, 501334, 505453, 184113, 185110 (`مراجعة`) | This request, and Phase 13.1 |
| `Course.Mark = NULL` | MK8 |
| Program selection | **This request selects SE for all 73 courses.** It is taken as the explicit Admin selection (IM4) and has not yet been recorded in the design document (§8) |
| Not imported | CLOs, PLOs, students, enrollments, sections, assessments, marks, prerequisites, requirement rules |

## 2. Sources read (none modified)

| File | Rows | MD5 before / after |
|---|---|---|
| `OBE_Software_Engineering_Dataset_v1_5 (1).zip` → `courses.csv` | 78 | ZIP `007e4ec4…` / identical |
| same ZIP → `programs.csv` | 1 (SE) | — |
| `OBE_V1.5_Proposed_English_Course_Names.csv` | 78 | `0d83e5c4…` / identical |

- **Extraction:** the ZIP was extracted into a new, empty scratch folder and read there. The validation script lived in a separate folder.
- **Columns in `courses.csv`:** `course_code, course_name_ar, course_name_en, credit_hours, requirement_category, course_type, program, source, status, notes`.
  - There is no mark column.
  - `course_name_en` is empty in every row.

## 3. Checks and results

| # | Check | Result |
|---|---|---|
| 1 | Duplicate codes in `courses.csv` / in the names CSV | 0 / 0 |
| 2 | Every names-CSV code exists in `courses.csv`, and each of the 78 courses has an approved English name | ✅ 78/78 |
| 3 | Arabic name identical in both files | ✅ 78/78 |
| 4 | Status identical in both files | ✅ |
| 5 | Required fields (code, `name_ar`, `name_en`) not blank | ✅ (`AnyBlank` rule) |
| 6 | Leading or trailing spaces, double spaces, control or invisible characters (NBSP, zero-width, BOM, bidi marks) | ✅ none |
| 7 | Lengths against the schema and EF `HasMaxLength` (code 50, names 255) | ✅ max: code 6, Arabic 42, English 54 |
| 8 | Arabic letters inside an English name | ✅ none |
| 9 | Code format | All 6 digits. No format rule is approved (informational only) |
| 10 | **Conflicts with existing `courses.code`** (5 rows, all `TEST-…`), case-insensitive and trimmed, matching the `CI_AS` collation | ✅ **0 conflicts** (CC1, IM3) |
| 11 | Duplicate Arabic or English names among the candidates | ✅ none |
| 12 | `program` column | ✅ all `هندسة البرمجيات` |
| 13 | Excluded set equals the approved list of 5 | ✅ exactly |
| 14 | **Program SE in the database** | **Absent.** Existing programs are `TEST-OBE-P1` and `TEST-P135`. No code or name conflict, and `programs.code` has a unique index |
| 15 | `Course.Mark` | No mark in the source. The column is `decimal(18,2) NULL`; `IsValidMark(null)` is true (MK8). Stage 2 must write `NULL`, never 0 or a placeholder |
| 16 | IP16-D6 / IP16-D1 | Each course has exactly one selected program (SE). So: `ProgramId = SE.id` plus one `program_courses` link (SE, course), both in one transaction. Classification **ProgramSpecific**, from the explicit selection and not inferred from category or type (SC4, PC-R10). None of the 73 codes has an existing link or row |
| 17 | Credit hours | 3 for all 78. **Not imported:** the schema has no column for it |

**Breakdown of the 73 accepted courses (shown for information, not imported):**
- Category: university 26, college 6, major 41.
- Type: compulsory 37, elective 36.

## 4. Counts

| | Count |
|---|---|
| Source course rows | **78** |
| **Accepted (ready)** | **73** |
| Excluded | **5** |
| Rejected (errors) | **0** |
| Errors / conflicts / warnings | **0 / 0 / 0** |
| Program rows | 1 (SE), accepted under PG1, to be created |

## 5. Excluded courses

| Code | Arabic name | Reason | Source note |
|---|---|---|---|
| 182108 | القيادة والمسؤولية المجتمعية | X-REVIEW: status `مراجعة` (decision) | The name in the screenshot is unclear |
| 501334 | النظرية الاحتسابية | X-REVIEW | Name needs a literal match with the university guide |
| 505453 | الرزم البرمجية في الرياضيات | X-REVIEW | Name reading not fully confirmed |
| 184113 | حقوق الإنسان في العصر الرقمي | X-REVIEW | Code read by OCR needs checking |
| 185110 | الثقافة الرقمية | X-REVIEW | Code needs checking (OCR) |

## 6. Informational notes on accepted courses (not errors)

These are source notes only, and none affects validity:
- **Programming 1/2 wording:** 185103 and 503222 ("المخطط يسميها برمجة 1/2").
- **Name shown in the system screenshot:** 501214 ("تطوير تطبيقات الويب (1)").
- **Code next to a name in the plan:** 503475 (Data Science).
- **Approved by the user:**
  - in the first batch: 501222, 501293, 501471, 503201, 503211, 503381, 503401, 503422, 509473
  - name corrected: 501305
  - field training at 3 hours: 503496
  - graduation-project code: 503499
  - added: 503410

## 7. Final list: 73 courses ready for import (Program SE, `Mark = NULL`)

| # | Code | Arabic name | English name (EN2) | Category | Type |
|---|---|---|---|---|---|
| 1 | 185101 | مقدمة في تكنولوجيا المعلومات | Introduction to Information Technology | متطلبات كلية | إجباري |
| 2 | 185102 | أساليب البحث العلمي | Scientific Research Methods | متطلبات كلية | إجباري |
| 3 | 185103 | لغة برمجة (1) | Programming Language (1) | متطلبات كلية | إجباري |
| 4 | 185104 | تفاضل وتكامل (1) | Calculus (1) | متطلبات كلية | إجباري |
| 5 | 185105 | الإحصاء والاحتمالات (1) | Statistics and Probability (1) | متطلبات كلية | إجباري |
| 6 | 185106 | جبر خطي | Linear Algebra | متطلبات كلية | إجباري |
| 7 | 501214 | تطوير تطبيقات الويب | Web Application Development | متطلبات تخصص | إجباري |
| 8 | 501222 | تفاعل الإنسان مع الحاسوب | Human-Computer Interaction | متطلبات تخصص | إجباري |
| 9 | 501241 | تراكيب بيانات | Data Structures | متطلبات تخصص | إجباري |
| 10 | 501291 | الرياضيات المتقطعة | Discrete Mathematics | متطلبات تخصص | إجباري |
| 11 | 501292 | تحليل الخوارزميات وتصميمها | Analysis and Design of Algorithms | متطلبات تخصص | إجباري |
| 12 | 501293 | تصميم المنطق الرقمي | Digital Logic Design | متطلبات تخصص | إجباري |
| 13 | 501305 | تنظيم ومعمارية الحاسوب | Computer Organization and Architecture | متطلبات تخصص | إجباري |
| 14 | 501317 | البرمجة المرئية | Visual Programming | متطلبات تخصص | إجباري |
| 15 | 501471 | نظم التشغيل | Operating Systems | متطلبات تخصص | إجباري |
| 16 | 501491 | تطبيقات قواعد البيانات | Database Applications | متطلبات تخصص | إجباري |
| 17 | 503201 | أساسيات هندسة البرمجيات | Fundamentals of Software Engineering | متطلبات تخصص | إجباري |
| 18 | 503211 | مواصفات البرمجيات وتصميمها | Software Specification and Design | متطلبات تخصص | إجباري |
| 19 | 503222 | لغة البرمجة (2) | Programming Language (2) | متطلبات تخصص | إجباري |
| 20 | 503323 | تطوير البرمجيات وتوثيقها | Software Development and Documentation | متطلبات تخصص | إجباري |
| 21 | 503333 | البرمجة الكينونية | Object-Oriented Programming | متطلبات تخصص | إجباري |
| 22 | 503341 | أساسيات قواعد البيانات | Fundamentals of Databases | متطلبات تخصص | إجباري |
| 23 | 503361 | أمن المعلومات والبرمجيات | Information and Software Security | متطلبات تخصص | إجباري |
| 24 | 503381 | تحليل وتصميم النظم | Systems Analysis and Design | متطلبات تخصص | إجباري |
| 25 | 503401 | إدارة المشاريع البرمجية | Software Project Management | متطلبات تخصص | إجباري |
| 26 | 503422 | فحص البرمجيات وضمان جودتها | Software Testing and Quality Assurance | متطلبات تخصص | إجباري |
| 27 | 503475 | علم البيانات | Data Science | متطلبات تخصص | إجباري |
| 28 | 503496 | التدريب الميداني | Field Training | متطلبات تخصص | إجباري |
| 29 | 503499 | مشروع التخرج | Graduation Project | متطلبات تخصص | إجباري |
| 30 | 508352 | الذكاء الاصطناعي | Artificial Intelligence | متطلبات تخصص | إجباري |
| 31 | 509473 | الشبكات وتراسل البيانات | Computer Networks and Data Communication | متطلبات تخصص | إجباري |
| 32 | 181107 | التربية الوطنية | National Education | متطلبات جامعة | إجباري |
| 33 | 181108 | العلوم العسكرية | Military Science | متطلبات جامعة | إجباري |
| 34 | 181109 | مهارات في الاتصال والتواصل | Communication Skills | متطلبات جامعة | إجباري |
| 35 | 183108 | الريادة والابتكار | Entrepreneurship and Innovation | متطلبات جامعة | إجباري |
| 36 | 183109 | المهارات الحياتية | Life Skills | متطلبات جامعة | إجباري |
| 37 | 505203 | معادلات تفاضلية عادية (1) | Ordinary Differential Equations (1) | متطلبات تخصص | اختياري |
| 38 | 505321 | تحليل عددي (1) | Numerical Analysis (1) | متطلبات تخصص | اختياري |
| 39 | 501361 | الرسم بالحاسوب | Computer Graphics | متطلبات تخصص | اختياري |
| 40 | 501482 | النظم الموزعة | Distributed Systems | متطلبات تخصص | اختياري |
| 41 | 501451 | الأنظمة الخبيرة | Expert Systems | متطلبات تخصص | اختياري |
| 42 | 501212 | الوسائط المتعددة | Multimedia | متطلبات تخصص | اختياري |
| 43 | 501474 | الحوسبة السحابية | Cloud Computing | متطلبات تخصص | اختياري |
| 44 | 505102 | تفاضل وتكامل (2) | Calculus (2) | متطلبات تخصص | اختياري |
| 45 | 503466 | أدوات هندسة البرمجيات | Software Engineering Tools | متطلبات تخصص | اختياري |
| 46 | 503335 | نمذجة البرمجيات | Software Modeling | متطلبات تخصص | اختياري |
| 47 | 503491 | موضوعات خاصة في هندسة البرمجيات | Special Topics in Software Engineering | متطلبات تخصص | اختياري |
| 48 | 503477 | بروتوكولات تراسل البيانات | Data Communication Protocols | متطلبات تخصص | اختياري |
| 49 | 507203 | مقدمة في إنترنت الأشياء | Introduction to the Internet of Things | متطلبات تخصص | اختياري |
| 50 | 509201 | أساسيات الأمن السيبراني | Fundamentals of Cybersecurity | متطلبات تخصص | اختياري |
| 51 | 508472 | معالجة الصور | Image Processing | متطلبات تخصص | اختياري |
| 52 | 181110 | تاريخ الحضارة العربية الإسلامية | History of Arab-Islamic Civilization | متطلبات جامعة | اختياري |
| 53 | 181112 | تاريخ الأردن الحديث | Modern History of Jordan | متطلبات جامعة | اختياري |
| 54 | 181114 | مدخل إلى المستقبل | Introduction to the Future | متطلبات جامعة | اختياري |
| 55 | 181115 | الثقافة الجمالية | Aesthetic Culture | متطلبات جامعة | اختياري |
| 56 | 181116 | القدس 5000 عام | Jerusalem: 5000 Years | متطلبات جامعة | اختياري |
| 57 | 182109 | الرياضة في حياتنا (القيم الأولمبية سابقًا) | Sports in Our Lives (formerly Olympic Values) | متطلبات جامعة | اختياري |
| 58 | 182110 | التربية المدنية | Civic Education | متطلبات جامعة | اختياري |
| 59 | 183110 | تحليل المشكلات واتخاذ القرارات | Problem Analysis and Decision-Making | متطلبات جامعة | اختياري |
| 60 | 183111 | التنمية والسياحة | Development and Tourism | متطلبات جامعة | اختياري |
| 61 | 183112 | مبادئ الحوكمة الرشيدة ومكافحة الفساد | Principles of Good Governance and Anti-Corruption | متطلبات جامعة | اختياري |
| 62 | 187113 | الجودة وسلامة المرضى والسيطرة على العدوى | Quality, Patient Safety, and Infection Control | متطلبات جامعة | اختياري |
| 63 | 188101 | مهارات اللغة الإنجليزية (1) | English Language Skills (1) | متطلبات جامعة | اختياري |
| 64 | 188103 | المدخل إلى اللغة الإسبانية | Introduction to the Spanish Language | متطلبات جامعة | اختياري |
| 65 | 188104 | المدخل إلى اللغة الألمانية | Introduction to the German Language | متطلبات جامعة | اختياري |
| 66 | 188105 | المدخل إلى اللغة التركية | Introduction to the Turkish Language | متطلبات جامعة | اختياري |
| 67 | 188106 | المدخل إلى اللغة الروسية | Introduction to the Russian Language | متطلبات جامعة | اختياري |
| 68 | 188107 | المدخل إلى اللغة الفرنسية | Introduction to the French Language | متطلبات جامعة | اختياري |
| 69 | 182111 | التربية الإعلامية | Media Education | متطلبات جامعة | اختياري |
| 70 | 182112 | تربية حل النزاعات وقبول الآخر | Conflict Resolution Education and Acceptance of Others | متطلبات جامعة | اختياري |
| 71 | 182113 | التربية الأخلاقية والقيم الإنسانية | Moral Education and Human Values | متطلبات جامعة | اختياري |
| 72 | 188108 | المدخل إلى اللغة الصينية | Introduction to the Chinese Language | متطلبات جامعة | اختياري |
| 73 | 503410 | برمجة التطبيقات الخلوية | Mobile Application Programming | متطلبات تخصص | إجباري |

The machine-readable results (78 rows with decision and reason) are in the session scratchpad: `C:\Users\User\AppData\Local\Temp\claude\s\885055917501\scratchpad\st1\stage1_results.csv`.

## 8. Requirements before Stage 2 (data is not the blocker)

| # | Requirement | Status |
|---|---|---|
| B1 | **Migration gate IP16-D5 (IP14):** `courses.program_id` is still `ON DELETE CASCADE` (verified in `sys.foreign_keys`). Once SE has 73 courses, deleting SE would depend only on the link check | **Required** (reviewed migration, backup, separate approval) |
| B2 | **Separate approval for Stage 2** | Required |
| B3 | **Stage 2 implementation does not exist.** No import code yet. It must: create SE, then the courses, then the links (IM5); in one transaction (IM6) with rollback (IM7); with pre- and post-import reports (IM8); duplicate re-check inside the transaction (IM3) | Required |
| B4 | IP9 (mechanism, staging, who runs it) and IP10 (report storage) | Pending decisions |
| B5 | A fresh, verified full backup immediately before Stage 2 | Required |
| B6 | Record this request's program selection (SE for all 73) and the SE approval in the design document | Recommended |
| B7 | CC2 (unique index on `courses.code`) does not exist yet (CC6). Stage 2 must re-check codes inside its transaction | Warning |
| B8 | Credit hours, category, type, prerequisites and requirement rules have no columns and will not be imported (scope item IP11) | Informational |

## 9. Restrictions kept

- **Database:** no INSERT, UPDATE or DELETE. SELECT and read-only metadata queries only.
  - All 11 tables in `OBE` have identical row counts and checksums to the end of Phase 16.4.
  - One SELECT was first rejected for naming a non-existent column (`is_active`; the column is `isActive`), so nothing ran. It was then re-run.
- **Unchanged:** schema, migrations, code, Authentication, CSV and ZIP (MD5 identical).
- **Git:** status identical to before Stage 1, apart from this report. No stage, commit, push, reset or clean.

**Status:** stopped after the report. Stage 2 not started.
