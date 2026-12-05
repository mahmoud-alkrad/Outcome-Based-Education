# Phase 8: Git Cleanup and Safe Repository Preparation

**Date:** 2026-11-29
**Branch:** `feature/database-setup` (HEAD `d1a4b4e`, up to date with `origin/feature/database-setup`)
**Scope:** Stop Git from tracking IDE and build artifacts. No commit, push, history rewrite, source change or database change was made.

## Summary

- I removed 188 IDE and build artifact files from the Git index with `git rm --cached`. The count and the paths match the Phase 7 findings exactly. Every file is still on disk.
- The only staged changes are those 188 index deletions. Nothing is unstaged, nothing is untracked except this report, and HEAD has not moved.
- The root `.gitignore` ignores all four artifact paths, so they cannot be added again by accident.
- **History risk (high):** The first commit, `e14abb8 init project`, is already on `origin/main`. It contains a literal SQL Server username and password in 3 files. Untracking files does not remove them from history. **You should change that SQL password.** See [Git history risks](#git-history-risks-and-recommendations).
- **History risk (medium):** The same commit, and every commit after it, contains 2 Visual Studio Copilot chat session files and 2 Copilot code-index databases. These hold private IDE conversation content. I found no literal credentials in them.

## 1. Initial Git status

```
On branch feature/database-setup
Your branch is up to date with 'origin/feature/database-setup'.
nothing to commit, working tree clean
```

- Git root: `C:/Users/User/Downloads/Outcome-Based-Education-OBE-system-main`. The project lives in the subfolder `Outcome-Based-Education-OBE-system-main/`. In this report, `<P>` stands for that subfolder.
- Remote `origin` is GitHub. Both `main` and `feature/database-setup` were already pushed.
- History has 8 commits across all refs.

## 2. Artifact files identified

`git ls-files -ci --exclude-standard` listed **188** tracked files that the current `.gitignore` ignores. This is the same as Phase 7.

| Scope | Files |
|---|---|
| `<P>/OBE/bin/` | 121 |
| `<P>/OBE/obj/` | 48 |
| `<P>/.vs/` | 18 |
| `<P>/OBE/OBE.csproj.user` | 1 |
| **Total** | **188** |

**Files outside these four scopes: 0.** No source file, view, migration, `wwwroot` asset, report, `appsettings*.json` (the source copies), `launchSettings.json` or `.csproj` is on the list. The full list is in the [Appendix](#appendix-files-removed-from-git-tracking-188).

## 3. Files removed from Git tracking

Command:

```
git rm -r --cached --quiet "<P>/.vs" "<P>/OBE/bin" "<P>/OBE/obj" "<P>/OBE/OBE.csproj.user"
```

- Staged: **188 × `D`** (index deletions only).
- The sorted list of staged paths matches the sorted list of artifacts from step 2 exactly (`diff` returned no differences).

## 4. Local files remain

I ran `[ -e "$f" ]` on all 188 paths after the cleanup. **0 are missing.** `--cached` changed only the index. Visual Studio state, build output and the user file are all still on disk.

## 5. `.gitignore` verification

- `git ls-files -ci --exclude-standard` after the cleanup: **0** files.
- `git add --dry-run` on the four paths: **0** files would be added. They are ignored.
- `git check-ignore -v` names the rule that covers each scope:

| Path | Rule |
|---|---|
| `<P>/.vs/OBE/v17/.suo` | `.gitignore:6 .vs/` |
| `<P>/OBE/bin/Debug/net8.0/appsettings.json` | `.gitignore:15 [Bb]in/` |
| `<P>/OBE/obj/project.assets.json` | `.gitignore:16 [Oo]bj/` |
| `<P>/OBE/OBE.csproj.user` | `.gitignore:9 *.user` |

I did not change `.gitignore`.

## 6. Sensitive-data review (paths only; no values printed)

I searched every tracked file (`git grep`) and every historical version of the config and DbContext files. Values were redacted or measured by length only, never printed.

### Current tree (HEAD)

| Path | Finding | Risk |
|---|---|---|
| `<P>/OBE/appsettings.json` | Connection string `MvcTest` with `Server=`, `Database=OBE` and `Trusted_Connection=True` (Windows authentication). **No username or password.** The server value is a machine or host name, 15 characters long. | Low. It reveals an internal host name only. |
| `<P>/OBE/bin/Debug/net8.0/appsettings.json` | Build copy of the file above. Same content. | Low. **Now untracked.** |
| `<P>/OBE/appsettings.Development.json` | No connection string or credentials. | None |
| `<P>/OBE/Program.cs` | Reads the connection string from configuration (User Secrets or environment variable). The matches are comments and API names only. | None |
| `<P>/OBE/Security/UserPasswordService.cs`, `Controllers/UserController.cs`, `Models/AppDbContext.cs`, `Migrations/…InitialCreate.cs` | The word "password" appears as code identifiers or column names. No literal values. | None |
| `<P>/.vs/OBE/config/applicationhost.config` | IIS Express template. The matches are handler and module names. No credentials. | None. **Now untracked.** |
| `<P>/OBE/wwwroot/lib/bootstrap/**`, `jquery/**` | Third-party library code (for example `token` used as an identifier). | None |
| `PHASE_*_REPORT.md`, `PROJECT_AUDIT.md` | These describe credential issues. They do not contain values. | None |

### Copilot and IDE data under `.vs/` (now untracked)

| Path | What it is | Finding |
|---|---|---|
| `<P>/.vs/OBE/copilot-chat/2faa3ed3/sessions/47f069cc-…` | Copilot chat session, about 36 KB, binary-serialized | Private conversation content. There are 3 mentions of "token" and no credential patterns. |
| `<P>/.vs/OBE/copilot-chat/2faa3ed3/sessions/b08c765b-…` | Copilot chat session, about 38 KB | Private conversation content. There are 20 mentions of "password" and 2 email-like strings with placeholder-style domains. No `Password=<value>` patterns matched. |
| `<P>/.vs/OBE/CopilotIndices/…/CodeChunks.db` | SQLite index of source code chunks, about 815 KB | A copy of the source code. No credential patterns. |
| `<P>/.vs/OBE/CopilotIndices/…/SemanticSymbols.db` | SQLite symbol index, about 152 KB | Code symbols only. No credential patterns. |
| `<P>/.vs/OBE/v17/.suo`, `DocumentLayout*.json`, `FileContentIndex/*.vsidx` | IDE layout and search indexes | These can reveal local paths and the names of files that were open. Low risk. |

**Assessment:** The chat sessions are private conversations about this codebase, including discussion of passwords and security. Pattern matching found no literal secrets in them. Binary serialization limits what pattern matching can detect, so treat these files as **medium** risk: private content that has already been published to the remote.

### Git history

| Commit | Path | Finding |
|---|---|---|
| `e14abb8 init project` (on `origin/main`) | `<P>/OBE/appsettings.json` | Connection string with **literal `User Id` (2 characters) and `Password` (5 characters)**: SQL Server authentication. |
| `e14abb8` | `<P>/OBE/bin/Debug/net8.0/appsettings.json` | Same credentials (build copy). |
| `e14abb8` | `<P>/OBE/Models/AppDbContext.cs` | Same credentials, hard-coded in `OnConfiguring`. |
| `e14abb8` | `<P>/OBE/Models/ObeContext.cs` | Same credentials, hard-coded (scaffolded context, later removed). |
| `e14abb8` → `d1a4b4e` | `<P>/.vs/OBE/copilot-chat/**`, `CopilotIndices/**` | Copilot chat and index data, present in every commit. |
| `b9452b0` and later | `appsettings.json` | Switched to `Trusted_Connection`. No credentials. |

## 7. Git history risks and recommendations

**I did not rewrite history or force-push**, as you instructed. These risks remain until you act on them.

1. **Change the SQL Server password (do this first).** The username and password from `e14abb8` are on GitHub in `origin/main` and in every branch built on it. A 2-character username usually means the built-in `sa` account. A 5-character password is weak and should be considered compromised.
   - Change the password for that SQL login, or disable the login if the app now uses Windows authentication.
   - If the same password is used anywhere else, change it there too.
   - Check whether that SQL Server can be reached from outside your network.
2. **Check the GitHub repository's visibility.** `gh` is not installed, so I could not check it. If the repository is public, assume the credentials and Copilot chats have been seen or copied. Changing the password (step 1) is the fix that matters. Rewriting history afterwards does not take the data back from anyone who already copied it.
3. **Optional: purge the data from history.** This is a separate, deliberate decision, and it needs a force-push.
   - Tools: `git filter-repo` (recommended) or BFG. Remove `.vs/` and `OBE/bin/` and `OBE/obj/` from every commit, and replace the credential strings.
   - Afterwards, force-push all branches. Every collaborator must clone the repository again. If the repository is public, ask GitHub Support to clear cached views.
   - Do this only after the password is changed, and only with everyone who has a clone informed.
   - If the repository is private and has few collaborators, changing the password alone may be enough.
4. **Turn on GitHub secret scanning and push protection** for the repository (Settings → Code security), so new credentials are blocked before they are pushed.
5. **Keep credentials out of source.** `Program.cs` already reads the connection string from User Secrets or environment variables. You could also remove the internal server name from `appsettings.json`. That is a configuration change, so I did not make it.

## 8. Final staged change summary

```
Changes to be committed:  188 deletions (index only)
  121  <P>/OBE/bin/**
   48  <P>/OBE/obj/**
   18  <P>/.vs/**
    1  <P>/OBE/OBE.csproj.user
Changes not staged:       0
Untracked:                PHASE_8_GIT_CLEANUP_REPORT.md (this report; not staged)
HEAD:                     d1a4b4e (unchanged; no new commit)
```

This report is not staged. Add it yourself if you want it in the commit.

## 9. Commands executed

Read-only inspection:

```
git status
cat .gitignore
git rev-parse --show-toplevel
git ls-files -ci --exclude-standard            # count, scope grouping, out-of-scope check
git grep -I -c -i -E "<secret patterns>"       # counts per file only
git ls-files | grep -i "appsettings|secrets|.env|..."
git show <commit>:<file> | grep -c / grep -o   # values redacted or measured by length only
git log --all --oneline -G "(Password|Pwd|User Id|uid)\s*=" -i
git log --all --name-only -G "(Password|Pwd)\s*=" -i
git log --all --oneline -- "<P>/.vs/OBE/copilot-chat"
git rev-list --all --count; git branch -a; git remote -v
file / stat / grep -a -c on the .vs Copilot files # keyword counts only
```

The one command that changed the index:

```
git rm -r --cached --quiet "<P>/.vs" "<P>/OBE/bin" "<P>/OBE/obj" "<P>/OBE/OBE.csproj.user"
```

Verification:

```
git diff --cached --name-status        # 188 × D
diff <artifacts-before> <staged-list>  # identical
git diff --name-only                   # 0 unstaged
git ls-files -ci --exclude-standard    # 0
[ -e path ] for all 188 paths          # 0 missing
git add --dry-run <4 paths>            # 0 would be added
git check-ignore -v <samples>
git rev-parse --short HEAD             # d1a4b4e
git status
```

## 10. Confirmations

- No commit was created. HEAD is still `d1a4b4e`.
- Nothing was pushed or force-pushed.
- Git history was not rewritten.
- No local files were deleted. All 188 still exist.
- No application source code, views, migrations, configuration, `.gitignore`, authentication, authorization or business logic was changed.
- The database was not touched.
- No unrelated changes were staged. The working tree was clean before I started.
- No secret values appear in this report or were printed during the review.

## Recommended next step before pushing

1. **Change the exposed SQL Server password** (section 7, step 1).
2. Review the staged changes with `git status` and `git diff --cached --stat`. Then commit them yourself, adding this report if you want it included, for example:
   `git commit -m "Stop tracking IDE and build artifacts (OBE-27)"`
3. Push `feature/database-setup` normally (no force).
4. Decide separately whether to purge history (section 7, step 3). That depends on whether the repository is public.

## Appendix: files removed from Git tracking (188)

Paths are relative to `<P>/`.

<details>
<summary>Show all 188 paths</summary>

```
.vs/OBE/CopilotIndices/17.14.1431.25910/CodeChunks.db
.vs/OBE/CopilotIndices/17.14.1431.25910/SemanticSymbols.db
.vs/OBE/DesignTimeBuild/.dtbcache.v2
.vs/OBE/FileContentIndex/596956e7-1bdf-4f42-9708-2c23f8625a67.vsidx
.vs/OBE/FileContentIndex/66fdaad8-d82f-42e5-99b0-bfaf1348e2d1.vsidx
.vs/OBE/FileContentIndex/735e0df3-ea43-4881-b176-0a747b59f69e.vsidx
.vs/OBE/FileContentIndex/9c164c63-5f73-4aba-a219-e89275fbf6be.vsidx
.vs/OBE/FileContentIndex/ca9f6b03-bf36-48c6-98f3-fb2ac08cc68f.vsidx
.vs/OBE/config/applicationhost.config
.vs/OBE/copilot-chat/2faa3ed3/sessions/47f069cc-2736-4046-857d-24333dac8738
.vs/OBE/copilot-chat/2faa3ed3/sessions/b08c765b-d98b-4115-bc9e-83c3d6ac1ab6
.vs/OBE/v17/.futdcache.v2
.vs/OBE/v17/.suo
.vs/OBE/v17/DocumentLayout.backup.json
.vs/OBE/v17/DocumentLayout.json
.vs/ProjectEvaluation/obe.metadata.v9.bin
.vs/ProjectEvaluation/obe.projects.v9.bin
.vs/ProjectEvaluation/obe.strings.v9.bin
OBE/OBE.csproj.user
OBE/bin/Debug/net8.0/Azure.Core.dll
OBE/bin/Debug/net8.0/Azure.Identity.dll
OBE/bin/Debug/net8.0/Humanizer.dll
OBE/bin/Debug/net8.0/Microsoft.Bcl.AsyncInterfaces.dll
OBE/bin/Debug/net8.0/Microsoft.CodeAnalysis.CSharp.Workspaces.dll
OBE/bin/Debug/net8.0/Microsoft.CodeAnalysis.CSharp.dll
OBE/bin/Debug/net8.0/Microsoft.CodeAnalysis.Workspaces.dll
OBE/bin/Debug/net8.0/Microsoft.CodeAnalysis.dll
OBE/bin/Debug/net8.0/Microsoft.Data.SqlClient.dll
OBE/bin/Debug/net8.0/Microsoft.EntityFrameworkCore.Abstractions.dll
OBE/bin/Debug/net8.0/Microsoft.EntityFrameworkCore.Design.dll
OBE/bin/Debug/net8.0/Microsoft.EntityFrameworkCore.Relational.dll
OBE/bin/Debug/net8.0/Microsoft.EntityFrameworkCore.SqlServer.dll
OBE/bin/Debug/net8.0/Microsoft.EntityFrameworkCore.dll
OBE/bin/Debug/net8.0/Microsoft.Extensions.Caching.Memory.dll
OBE/bin/Debug/net8.0/Microsoft.Extensions.DependencyInjection.Abstractions.dll
OBE/bin/Debug/net8.0/Microsoft.Extensions.DependencyInjection.dll
OBE/bin/Debug/net8.0/Microsoft.Extensions.DependencyModel.dll
OBE/bin/Debug/net8.0/Microsoft.Extensions.Logging.Abstractions.dll
OBE/bin/Debug/net8.0/Microsoft.Extensions.Logging.dll
OBE/bin/Debug/net8.0/Microsoft.Extensions.Options.dll
OBE/bin/Debug/net8.0/Microsoft.Identity.Client.Extensions.Msal.dll
OBE/bin/Debug/net8.0/Microsoft.Identity.Client.dll
OBE/bin/Debug/net8.0/Microsoft.IdentityModel.Abstractions.dll
OBE/bin/Debug/net8.0/Microsoft.IdentityModel.JsonWebTokens.dll
OBE/bin/Debug/net8.0/Microsoft.IdentityModel.Logging.dll
OBE/bin/Debug/net8.0/Microsoft.IdentityModel.Protocols.OpenIdConnect.dll
OBE/bin/Debug/net8.0/Microsoft.IdentityModel.Protocols.dll
OBE/bin/Debug/net8.0/Microsoft.IdentityModel.Tokens.dll
OBE/bin/Debug/net8.0/Microsoft.SqlServer.Server.dll
OBE/bin/Debug/net8.0/Microsoft.Win32.SystemEvents.dll
OBE/bin/Debug/net8.0/Mono.TextTemplating.dll
OBE/bin/Debug/net8.0/OBE.deps.json
OBE/bin/Debug/net8.0/OBE.dll
OBE/bin/Debug/net8.0/OBE.exe
OBE/bin/Debug/net8.0/OBE.pdb
OBE/bin/Debug/net8.0/OBE.runtimeconfig.json
OBE/bin/Debug/net8.0/OBE.staticwebassets.endpoints.json
OBE/bin/Debug/net8.0/OBE.staticwebassets.runtime.json
OBE/bin/Debug/net8.0/System.ClientModel.dll
OBE/bin/Debug/net8.0/System.CodeDom.dll
OBE/bin/Debug/net8.0/System.Composition.AttributedModel.dll
OBE/bin/Debug/net8.0/System.Composition.Convention.dll
OBE/bin/Debug/net8.0/System.Composition.Hosting.dll
OBE/bin/Debug/net8.0/System.Composition.Runtime.dll
OBE/bin/Debug/net8.0/System.Composition.TypedParts.dll
OBE/bin/Debug/net8.0/System.Configuration.ConfigurationManager.dll
OBE/bin/Debug/net8.0/System.Drawing.Common.dll
OBE/bin/Debug/net8.0/System.Formats.Asn1.dll
OBE/bin/Debug/net8.0/System.IdentityModel.Tokens.Jwt.dll
OBE/bin/Debug/net8.0/System.Memory.Data.dll
OBE/bin/Debug/net8.0/System.Runtime.Caching.dll
OBE/bin/Debug/net8.0/System.Security.Cryptography.ProtectedData.dll
OBE/bin/Debug/net8.0/System.Security.Permissions.dll
OBE/bin/Debug/net8.0/System.Windows.Extensions.dll
OBE/bin/Debug/net8.0/appsettings.Development.json
OBE/bin/Debug/net8.0/appsettings.json
OBE/bin/Debug/net8.0/cs/Microsoft.CodeAnalysis.CSharp.Workspaces.resources.dll
OBE/bin/Debug/net8.0/cs/Microsoft.CodeAnalysis.CSharp.resources.dll
OBE/bin/Debug/net8.0/cs/Microsoft.CodeAnalysis.Workspaces.resources.dll
OBE/bin/Debug/net8.0/cs/Microsoft.CodeAnalysis.resources.dll
OBE/bin/Debug/net8.0/de/Microsoft.CodeAnalysis.CSharp.Workspaces.resources.dll
OBE/bin/Debug/net8.0/de/Microsoft.CodeAnalysis.CSharp.resources.dll
OBE/bin/Debug/net8.0/de/Microsoft.CodeAnalysis.Workspaces.resources.dll
OBE/bin/Debug/net8.0/de/Microsoft.CodeAnalysis.resources.dll
OBE/bin/Debug/net8.0/es/Microsoft.CodeAnalysis.CSharp.Workspaces.resources.dll
OBE/bin/Debug/net8.0/es/Microsoft.CodeAnalysis.CSharp.resources.dll
OBE/bin/Debug/net8.0/es/Microsoft.CodeAnalysis.Workspaces.resources.dll
OBE/bin/Debug/net8.0/es/Microsoft.CodeAnalysis.resources.dll
OBE/bin/Debug/net8.0/fr/Microsoft.CodeAnalysis.CSharp.Workspaces.resources.dll
OBE/bin/Debug/net8.0/fr/Microsoft.CodeAnalysis.CSharp.resources.dll
OBE/bin/Debug/net8.0/fr/Microsoft.CodeAnalysis.Workspaces.resources.dll
OBE/bin/Debug/net8.0/fr/Microsoft.CodeAnalysis.resources.dll
OBE/bin/Debug/net8.0/it/Microsoft.CodeAnalysis.CSharp.Workspaces.resources.dll
OBE/bin/Debug/net8.0/it/Microsoft.CodeAnalysis.CSharp.resources.dll
OBE/bin/Debug/net8.0/it/Microsoft.CodeAnalysis.Workspaces.resources.dll
OBE/bin/Debug/net8.0/it/Microsoft.CodeAnalysis.resources.dll
OBE/bin/Debug/net8.0/ja/Microsoft.CodeAnalysis.CSharp.Workspaces.resources.dll
OBE/bin/Debug/net8.0/ja/Microsoft.CodeAnalysis.CSharp.resources.dll
OBE/bin/Debug/net8.0/ja/Microsoft.CodeAnalysis.Workspaces.resources.dll
OBE/bin/Debug/net8.0/ja/Microsoft.CodeAnalysis.resources.dll
OBE/bin/Debug/net8.0/ko/Microsoft.CodeAnalysis.CSharp.Workspaces.resources.dll
OBE/bin/Debug/net8.0/ko/Microsoft.CodeAnalysis.CSharp.resources.dll
OBE/bin/Debug/net8.0/ko/Microsoft.CodeAnalysis.Workspaces.resources.dll
OBE/bin/Debug/net8.0/ko/Microsoft.CodeAnalysis.resources.dll
OBE/bin/Debug/net8.0/pl/Microsoft.CodeAnalysis.CSharp.Workspaces.resources.dll
OBE/bin/Debug/net8.0/pl/Microsoft.CodeAnalysis.CSharp.resources.dll
OBE/bin/Debug/net8.0/pl/Microsoft.CodeAnalysis.Workspaces.resources.dll
OBE/bin/Debug/net8.0/pl/Microsoft.CodeAnalysis.resources.dll
OBE/bin/Debug/net8.0/pt-BR/Microsoft.CodeAnalysis.CSharp.Workspaces.resources.dll
OBE/bin/Debug/net8.0/pt-BR/Microsoft.CodeAnalysis.CSharp.resources.dll
OBE/bin/Debug/net8.0/pt-BR/Microsoft.CodeAnalysis.Workspaces.resources.dll
OBE/bin/Debug/net8.0/pt-BR/Microsoft.CodeAnalysis.resources.dll
OBE/bin/Debug/net8.0/ru/Microsoft.CodeAnalysis.CSharp.Workspaces.resources.dll
OBE/bin/Debug/net8.0/ru/Microsoft.CodeAnalysis.CSharp.resources.dll
OBE/bin/Debug/net8.0/ru/Microsoft.CodeAnalysis.Workspaces.resources.dll
OBE/bin/Debug/net8.0/ru/Microsoft.CodeAnalysis.resources.dll
OBE/bin/Debug/net8.0/runtimes/unix/lib/net6.0/Microsoft.Data.SqlClient.dll
OBE/bin/Debug/net8.0/runtimes/unix/lib/net6.0/System.Drawing.Common.dll
OBE/bin/Debug/net8.0/runtimes/win-arm/native/Microsoft.Data.SqlClient.SNI.dll
OBE/bin/Debug/net8.0/runtimes/win-arm64/native/Microsoft.Data.SqlClient.SNI.dll
OBE/bin/Debug/net8.0/runtimes/win-x64/native/Microsoft.Data.SqlClient.SNI.dll
OBE/bin/Debug/net8.0/runtimes/win-x86/native/Microsoft.Data.SqlClient.SNI.dll
OBE/bin/Debug/net8.0/runtimes/win/lib/net6.0/Microsoft.Data.SqlClient.dll
OBE/bin/Debug/net8.0/runtimes/win/lib/net6.0/Microsoft.Win32.SystemEvents.dll
OBE/bin/Debug/net8.0/runtimes/win/lib/net6.0/System.Drawing.Common.dll
OBE/bin/Debug/net8.0/runtimes/win/lib/net6.0/System.Runtime.Caching.dll
OBE/bin/Debug/net8.0/runtimes/win/lib/net6.0/System.Security.Cryptography.ProtectedData.dll
OBE/bin/Debug/net8.0/runtimes/win/lib/net6.0/System.Windows.Extensions.dll
OBE/bin/Debug/net8.0/tr/Microsoft.CodeAnalysis.CSharp.Workspaces.resources.dll
OBE/bin/Debug/net8.0/tr/Microsoft.CodeAnalysis.CSharp.resources.dll
OBE/bin/Debug/net8.0/tr/Microsoft.CodeAnalysis.Workspaces.resources.dll
OBE/bin/Debug/net8.0/tr/Microsoft.CodeAnalysis.resources.dll
OBE/bin/Debug/net8.0/zh-Hans/Microsoft.CodeAnalysis.CSharp.Workspaces.resources.dll
OBE/bin/Debug/net8.0/zh-Hans/Microsoft.CodeAnalysis.CSharp.resources.dll
OBE/bin/Debug/net8.0/zh-Hans/Microsoft.CodeAnalysis.Workspaces.resources.dll
OBE/bin/Debug/net8.0/zh-Hans/Microsoft.CodeAnalysis.resources.dll
OBE/bin/Debug/net8.0/zh-Hant/Microsoft.CodeAnalysis.CSharp.Workspaces.resources.dll
OBE/bin/Debug/net8.0/zh-Hant/Microsoft.CodeAnalysis.CSharp.resources.dll
OBE/bin/Debug/net8.0/zh-Hant/Microsoft.CodeAnalysis.Workspaces.resources.dll
OBE/bin/Debug/net8.0/zh-Hant/Microsoft.CodeAnalysis.resources.dll
OBE/obj/Debug/net8.0/.NETCoreApp,Version=v8.0.AssemblyAttributes.cs
OBE/obj/Debug/net8.0/ApiEndpoints.json
OBE/obj/Debug/net8.0/OBE.AssemblyInfo.cs
OBE/obj/Debug/net8.0/OBE.AssemblyInfoInputs.cache
OBE/obj/Debug/net8.0/OBE.GeneratedMSBuildEditorConfig.editorconfig
OBE/obj/Debug/net8.0/OBE.GlobalUsings.g.cs
OBE/obj/Debug/net8.0/OBE.MvcApplicationPartsAssemblyInfo.cache
OBE/obj/Debug/net8.0/OBE.RazorAssemblyInfo.cache
OBE/obj/Debug/net8.0/OBE.RazorAssemblyInfo.cs
OBE/obj/Debug/net8.0/OBE.assets.cache
OBE/obj/Debug/net8.0/OBE.csproj.AssemblyReference.cache
OBE/obj/Debug/net8.0/OBE.csproj.BuildWithSkipAnalyzers
OBE/obj/Debug/net8.0/OBE.csproj.CoreCompileInputs.cache
OBE/obj/Debug/net8.0/OBE.csproj.FileListAbsolute.txt
OBE/obj/Debug/net8.0/OBE.csproj.Up2Date
OBE/obj/Debug/net8.0/OBE.dll
OBE/obj/Debug/net8.0/OBE.genruntimeconfig.cache
OBE/obj/Debug/net8.0/OBE.pdb
OBE/obj/Debug/net8.0/OBE.sourcelink.json
OBE/obj/Debug/net8.0/apphost.exe
OBE/obj/Debug/net8.0/ref/OBE.dll
OBE/obj/Debug/net8.0/refint/OBE.dll
OBE/obj/Debug/net8.0/rjimswa.dswa.cache.json
OBE/obj/Debug/net8.0/rjsmcshtml.dswa.cache.json
OBE/obj/Debug/net8.0/rjsmrazor.dswa.cache.json
OBE/obj/Debug/net8.0/rpswa.dswa.cache.json
OBE/obj/Debug/net8.0/scopedcss/Views/Shared/_Layout.cshtml.rz.scp.css
OBE/obj/Debug/net8.0/scopedcss/bundle/OBE.styles.css
OBE/obj/Debug/net8.0/scopedcss/projectbundle/OBE.bundle.scp.css
OBE/obj/Debug/net8.0/staticwebassets.build.endpoints.json
OBE/obj/Debug/net8.0/staticwebassets.build.json
OBE/obj/Debug/net8.0/staticwebassets.build.json.cache
OBE/obj/Debug/net8.0/staticwebassets.development.json
OBE/obj/Debug/net8.0/staticwebassets.pack.json
OBE/obj/Debug/net8.0/staticwebassets.references.upToDateCheck.txt
OBE/obj/Debug/net8.0/staticwebassets.removed.txt
OBE/obj/Debug/net8.0/staticwebassets.upToDateCheck.txt
OBE/obj/Debug/net8.0/staticwebassets/msbuild.OBE.Microsoft.AspNetCore.StaticWebAssets.props
OBE/obj/Debug/net8.0/staticwebassets/msbuild.build.OBE.props
OBE/obj/Debug/net8.0/staticwebassets/msbuild.buildMultiTargeting.OBE.props
OBE/obj/Debug/net8.0/staticwebassets/msbuild.buildTransitive.OBE.props
OBE/obj/Debug/net8.0/swae.build.ex.cache
OBE/obj/OBE.csproj.EntityFrameworkCore.targets
OBE/obj/OBE.csproj.nuget.dgspec.json
OBE/obj/OBE.csproj.nuget.g.props
OBE/obj/OBE.csproj.nuget.g.targets
OBE/obj/project.assets.json
OBE/obj/project.nuget.cache
```

</details>
