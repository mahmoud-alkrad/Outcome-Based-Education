# Phase G-13 — Active Database Connection Identification

Date: 2026-11-30 · Branch: `feature/database-setup` @ `de529b9` · Mode: **read-only file inspection**

**What this phase did not do:**
- no database connection, SQL, migration, build, test or app run
- no change to source, configuration or Git
- no credential printed

**How the configuration was read:** every configuration value went through a filter that output **only**:
- the server and database names
- the authentication mode
- whether a user-ID or password key is present (yes/no)
- the names of any other keys

No credential value was ever displayed.

## 1. Result

| Item | Value |
|---|---|
| **Server** | `DESKTOP-JB6SO1P`. This is **this machine** (`COMPUTERNAME` = `DESKTOP-JB6SO1P`): the default SQL Server instance `MSSQLSERVER`, with no instance name |
| **Database** | **`OBE`** |
| Authentication | **Windows integrated** (`Integrated Security=True`). **No** `User Id` or `Password` key is present |
| Other connection keys | `TrustServerCertificate` (name only) |
| Configuration key | `ConnectionStrings:MvcTest` |
| **Source** | `appsettings.json` (the **only** source that defines it) |
| DbContext | `OBE.Models.AppDbContext`, the **only** `DbContext` in the project. It is registered once in `Program.cs:41` with `AddDbContext<AppDbContext>(o => o.UseSqlServer(connectionString))`, and `connectionString = builder.Configuration.GetConnectionString("MvcTest")` (`Program.cs:18`) |
| Configured database is `OBE` or `OBE_Phase10_2_Test`? | **`OBE`.** `OBE_Phase10_2_Test` is not referenced by any configuration source |
| **Unambiguous?** | **Yes.** There is one DbContext, one connection-string name, one defining source, and no overrides |

This confirms the G-12 inference from SQL usage statistics, which also pointed to `OBE`.

## 2. Configuration sources and precedence

ASP.NET Core loads these sources in the order below. Each later source overrides the earlier ones.

| # | Source | Defines `ConnectionStrings:MvcTest`? | Notes |
|---|---|---|---|
| 1 | `appsettings.json` (tracked in Git) | ✅ **Yes:** server `DESKTOP-JB6SO1P`, database `OBE`, integrated security | Top-level keys: `ConnectionStrings`, `Logging`, `AllowedHosts` |
| 2 | `appsettings.Development.json` (tracked) | ❌ No | Only `Logging`. The environment is `Development` in every launch profile |
| 3 | User Secrets (`UserSecretsId` `982d1eee-8740-4a54-8454-da17afdd90a4`, loaded only in Development) | ❌ No | The secrets folder **does not exist** on this machine (`%APPDATA%\Microsoft\UserSecrets\982d1eee-…`). Nothing was read |
| 4 | Environment variables (process, user and machine scopes) | ❌ No | No `ConnectionStrings__*`, `Security__*`, `ErrorHandling__*`, `ASPNETCORE_*` or `DOTNET_ENVIRONMENT` variable is set persistently |
| 5 | `launchSettings.json` profile variables | ❌ No | `http`, `https` and `IIS Express` each set only `ASPNETCORE_ENVIRONMENT=Development`. There are no command-line arguments |
| 6 | Command-line arguments | ❌ No | — |

**Effective value:** source 1. `appsettings.json` supplies the connection, and nothing overrides it.

**Other settings:** no file sets `Security:MigrateLegacyPasswordsOnStartup` or `ErrorHandling:ShowDeveloperExceptionPage`, so both default to `false`. The override in G-04 and G-11 matched the default.

## 3. Mismatches and observations

1. **The code comment and error text do not match the actual setup.**
   - `Program.cs:16–17` says the connection string comes from "User Secrets in Development, environment variable `ConnectionStrings__MvcTest` elsewhere". The startup error tells the developer to run `dotnet user-secrets set …`.
   - In practice, **no User Secrets exist**, and the value comes from the tracked `appsettings.json`.
   - This is not a security problem, because the string has **no password**: it uses Windows authentication.
   - It also differs from Phase 1 (OBE-03), which removed the connection string from `appsettings.json`. A credential-free one has since been added back. This report did not check when; doing so needs Git history, which this phase excluded.
2. **The machine name is in a tracked, pushed file.** `appsettings.json` is on `origin/feature/database-setup`, so the local hostname `DESKTOP-JB6SO1P` is visible on GitHub.
   - It is low sensitivity (no credential).
   - Earlier phases (9.2, 9.3) withheld hostnames from reports, and this one is now public.
   - The string only works for Windows users on this machine who are authorized on the local SQL Server. On any other machine, the server name will not resolve to a usable instance.
3. **`OBE_Phase10_2_Test` is not configured anywhere.**
   - To use it, `ConnectionStrings:MvcTest` must be overridden. The least invasive ways are a User Secrets entry or a `ConnectionStrings__MvcTest` environment variable, both of which beat `appsettings.json`.
   - Its schema is **one migration behind** (`InitialCreate` only; `courses.mark` is `decimal(18,0)`; G-12 §5).
4. **The configured database `OBE` matches the current model.** Both migrations are applied and `mark` is `decimal(18,2)` (G-12 §5). It is empty.
5. **There is only one DbContext and one connection string.** The duplicate `ObeContext` was removed in Phase 7 (OBE-20). No `OnConfiguring` override exists (OBE-09), so nothing in code can silently replace the configured connection.

## 4. Files and locations inspected

- `Outcome-Based-Education-OBE-system-main/OBE/appsettings.json`: values filtered as described above
- `Outcome-Based-Education-OBE-system-main/OBE/appsettings.Development.json`
- `Outcome-Based-Education-OBE-system-main/OBE/Properties/launchSettings.json`: profile environment variables and arguments only
- `Outcome-Based-Education-OBE-system-main/OBE/Program.cs`: lines 14–42 (configuration and DbContext registration)
- `Outcome-Based-Education-OBE-system-main/OBE/OBE.csproj`: `UserSecretsId`
- A `grep` for `DbContext`, `AddDbContext`, `UseSqlServer` and `GetConnectionString` across `*.cs`
- The User Secrets folder: existence check only (absent)
- Environment variables (process, user and machine): matching names only, with connection values filtered
- `$env:COMPUTERNAME`
- The only Git command was a read-only `git ls-files` to confirm the config files are tracked

## 5. Conclusion

The OBE application is configured, without ambiguity, to use:
- database **`OBE`**
- on the local default SQL Server instance **`DESKTOP-JB6SO1P`**
- with **Windows authentication**
- from the tracked `appsettings.json`, with no User Secrets or environment override

`OBE_Phase10_2_Test` is not used unless the configuration is deliberately overridden.

Stopped after G-13.
