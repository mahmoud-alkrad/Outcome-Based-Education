# Capabilities and future integration

## What each capability needs

The first version uses Google Gemini and answers general questions only, without any data from the system. The code builds, and a first manual test was partly successful (see "Current state"). "Instructions" means that instructions are enough once a model is connected.

| Capability | Instructions | API connection | More backend work |
|---|:---:|:---:|---|
| Explain OBE, CLO, PLO, mapping and continuous improvement | Yes | Yes | None |
| Explain approved rules and say what is not built | Yes | Yes | None |
| Give page steps and explain common errors | Yes | Yes | None |
| Reply in the language of the question | Yes | Yes | In the first version. The interface language is used when the question's language is unclear |
| Adapt to the user's role | Partly | Yes | In the first version. The role comes from the authenticated claims |
| Explain the page the user is on | Partly | Yes | Pass a known page name |
| Remember earlier messages in a chat | No | Yes | Conversation handling |
| Answer from real programs, courses, PLOs, CLOs and mappings | No | Yes | Read-only queries limited to the user's scope |
| Explain a student's or section's results | No | Yes | Sections, enrollment, assessments and calculation must be built first. For a closed section, read the saved CLO results (A8-E1). Saving them is approved but not built |
| Interpret achievement reports | No | Yes | The reports must be built first |
| Add, edit or delete records | No | Yes | Not planned. Needs a separate design and approval |

Instructions guide the model but do not enforce security. Data the user may not see must never be sent to the model.

## Current state

| Part | State on 2026-12-18 |
|---|---|
| Chat window (`_Layout.cshtml`, `ai-assistant.css`, `ai-assistant.js`) | Shown to Admin only. Sends questions, shows waiting and error states, and writes all text with `textContent` |
| `Controllers/AssistantController.cs` | `POST /Assistant/Ask`, policy `AdminOnly`, with the project's global antiforgery check |
| `Services/GeminiChatService.cs` | Calls Gemini `generateContent`. Has no database access |
| `Services/AssistantInstructions.md` | Short instructions, embedded in the application |
| `Services/OpenAIChatService.cs` | Kept unchanged and still registered in `Program.cs`, but nothing uses it |
| Build and tests | Build succeeded on 2026-12-18. First manual test with `gemini-3.8-flash`: the Arabic question was answered after about 44 seconds; the English question got no answer within the 60-second limit. The cause is not known yet |
| Assistant name | The window title is "OBE AI Assistant"; the approved English name is "OBE Smart Assistant". The Arabic name already matches |

## Gemini setup

Each developer stores their own key with User Secrets, which are loaded in the Development environment only. Run this in the `OBE` project folder:

```
dotnet user-secrets set "Gemini:ApiKey" "<your key>"
```

On a server, use the environment variable `Gemini__ApiKey`. Never put the key in `appsettings*.json`, because those files are in Git.

`Gemini:Model` is optional. The default is `gemini-3.8-flash`. The service sends the thinking level `low`, so choose a model that accepts it.

The key is sent only from the server, in the `x-goog-api-key` header. It is never in a URL, the page or the script, and the header is hidden in the HttpClient logs.

## Limits

| Limit | Value |
|---|---|
| Who can use it | Admin only, for now. Public registration creates Instructor accounts, so adding Instructor would open the assistant to anyone who registers |
| Messages | 10 per minute for each user. Counted in memory, so the count restarts with the application and is separate on each server instance |
| Question length | 2000 characters |
| Output | 2048 tokens for each answer |
| History | None. Each question is independent, and nothing is saved |
| Logs | Status codes and error types only, never the key, questions or answers |

## Privacy and the Free Tier

- The assistant sends Google the question, the fixed instructions, the user's role and the interface language. It reads nothing from the database.
- On the Free Tier, Google uses submitted content to improve its products, and human reviewers may read it. Do not enter student names, marks or confidential data. The window shows this warning, but the system cannot stop a user from typing such data.
- Google's terms require users to be 18 or older and exclude applications likely to be used by people under 18. Review this before opening the assistant to students.
- On 2026-12-18, Google listed `gemini-3.8-flash` input and output as free of charge on the Free Tier. Not every Gemini model is free, and this can change. Check the [pricing page](https://aistudio.google.com/docs/pricing).
- Free Tier limits apply to the whole Google project, not to each key or user. See the project's limits in [AI Studio](https://aistudio.google.com/rate-limit).

## Why there is a separate instructions file

`system-instructions.en.md` and `system-instructions.ar.md` are the full reference, about 40,000 to 50,000 characters each. Sending one with every question would use many tokens, and the `docs` folder is missing when the `OBE` folder is copied or published alone. `Services/AssistantInstructions.md` is a short version inside the project. It tells the model to refer detailed questions to the project documentation instead of guessing. When an approved rule changes, check both.

## Session context placeholders

The server fills these in. Never accept them from the browser. The first version uses only `{{ui_language}}` and `{{user_role}}`; the others belong to the full reference instructions.

| Placeholder | Source | If unavailable |
|---|---|---|
| `{{ui_language}}` | `UiLanguage.Code(HttpContext)`: `ar` or `en`. The first version uses one instructions file for both | `en`, the system default |
| `{{user_role}}` | `ClaimTypes.Role` of the signed-in user | `unknown` |
| `{{current_page}}` | A fixed list of page names. If the browser sends a page, check it against the list | `unknown` |
| `{{data_context}}` | Empty in the first release. Later, read-only results already limited to the user's scope | `none` |

Do not send names, email addresses, user IDs or marks to the model unless the question needs them and the team has approved it.

## Work needed before launch

Each item needs separate approval.

1. **Response time and remaining checks.** Find out why answers are slow, then repeat both questions and check the limits, the error messages and access by other roles.
2. **Token use.** Measure it against the project's Free Tier limits.
3. **Role gaps.** Review the three differences listed in [role-restrictions.md](role-restrictions.md) before adding any role other than Admin.
4. **Terms and privacy.** Confirm the university's position on Google's terms.
5. **Cost.** Set a spending limit if billing is ever enabled.
6. **Testing.** Run the cases in [example-questions.md](example-questions.md) in both languages. Many of them expect detailed rules that the short instructions leave out, so decide which ones apply to the first version.

## Suggested order

1. General help: instructions, language and role only, with no system data.
2. Read-only answers about programs, courses, PLOs, CLOs and mappings.
3. Results and reports, after those features exist.
