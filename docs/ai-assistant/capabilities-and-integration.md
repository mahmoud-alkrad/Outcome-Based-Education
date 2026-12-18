# Capabilities and future integration

## What each capability needs

Nothing in this table works until the API connection is built. "Instructions" means the system-instructions documents are enough once a model is connected.

| Capability | Instructions | API connection | More backend work |
|---|:---:|:---:|---|
| Explain OBE, CLO, PLO, mapping and continuous improvement | Yes | Yes | None |
| Explain approved rules and say what is not built | Yes | Yes | None |
| Give page steps and explain common errors | Yes | Yes | None |
| Reply in the interface language | Yes | Yes | Pass the language from the server |
| Adapt to the user's role | Partly | Yes | Pass the role from the authenticated claims |
| Explain the page the user is on | Partly | Yes | Pass a known page name |
| Remember earlier messages in a chat | No | Yes | Conversation handling |
| Answer from real programs, courses, PLOs, CLOs and mappings | No | Yes | Read-only queries limited to the user's scope |
| Explain a student's or section's results | No | Yes | Sections, enrollment, assessments and calculation must be built first. For a closed section, read the saved CLO results (A8-E1). Saving them is approved but not built |
| Interpret achievement reports | No | Yes | The reports must be built first |
| Add, edit or delete records | No | Yes | Not planned. Needs a separate design and approval |

Instructions guide the model but do not enforce security. Data the user may not see must never be sent to the model.

## Current state

| Part | State on 2026-12-17 |
|---|---|
| Chat window (`_Layout.cshtml`, `ai-assistant.css`, `ai-assistant.js`) | Opens and closes. The input and Send button are disabled, and the script sends nothing |
| `Services/OpenAIChatService.cs` | Registered in `Program.cs`, but nothing calls it. Posts one message to the `responses` endpoint with `store = false` |
| System instructions | The service has no parameter for them |
| Chat endpoint | Does not exist |
| API key | Read from configuration `OpenAI:ApiKey`. Its value was not inspected |
| Assistant name | The window title is "OBE AI Assistant"; the approved English name is "OBE Smart Assistant". The Arabic name already matches |

## Session context placeholders

The server fills these in. Never accept them from the browser.

| Placeholder | Source | If unavailable |
|---|---|---|
| `{{ui_language}}` | `UiLanguage.Code(HttpContext)`: `ar` or `en`. Also selects the instructions file | `en`, the system default |
| `{{user_role}}` | `ClaimTypes.Role` of the signed-in user | `unknown` |
| `{{current_page}}` | A fixed list of page names. If the browser sends a page, check it against the list | `unknown` |
| `{{data_context}}` | Empty in the first release. Later, read-only results already limited to the user's scope | `none` |

Do not send names, email addresses, user IDs or marks to the model unless the question needs them and the team has approved it.

## Work needed before launch

Every item changes source code or settings and needs separate approval.

1. **Chat endpoint.** Authenticated POST with the existing antiforgery check, a message length limit and a rate limit per user.
2. **Service change.** Accept the system instructions separately from the user's message, for example in the API's instructions field, so user text is never mixed into them.
3. **Instructions loading.** Decide where the running application reads the text from. This folder is outside the `OBE` project, so it is not published with it. Use only the text between the BEGIN and END markers.
4. **Model choice.** The fallback model name in `OpenAIChatService.cs` was not checked. Confirm that it is available to the account, and set `OpenAI:Model` explicitly.
5. **Chat window.** Enable the input, send messages, show loading and error states, and add messages as plain text, never as HTML.
6. **Failure handling.** Show a clear message in both languages for a missing key, timeout, rate limit or exhausted credit.
7. **Conversation history.** Decide whether to keep it, where and for how long.
8. **Privacy.** Agree on what may be sent to an external provider and what is logged. Do not log message contents by default.
9. **Cost.** Set a spending limit and an output length limit.
10. **Role gaps.** Review the three differences listed in [role-restrictions.md](role-restrictions.md).
11. **Testing.** Run every case in [example-questions.md](example-questions.md) in both languages and for each active role.

## Suggested order

1. General help: instructions, language and role only, with no system data.
2. Read-only answers about programs, courses, PLOs, CLOs and mappings.
3. Results and reports, after those features exist.
