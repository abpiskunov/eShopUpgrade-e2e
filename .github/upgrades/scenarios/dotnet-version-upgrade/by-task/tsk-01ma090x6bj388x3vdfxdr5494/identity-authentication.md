# Identity authentication parity (Core host)

## Summary

- `/Account/*` and `/UserInfo/Index` run on ASP.NET Core MVC with the legacy validation rules, remember-me semantics, redirect filters, antiforgery handling, and localized views. The controllers continue to honor `PasswordSignInAsync(... shouldLockout: false)`, five-attempt/five-minute lockouts and the `/Account/Login` routes the legacy client expects.
- Cookie authentication now wires the Identity Application, External, TwoFactorUserId and TwoFactorRememberMe schemes so the built-in security-stamp validator can sign out every ticket without custom hacks. Stamp validation still runs every 30 minutes in production, but Host tests override it to `TimeSpan.Zero` so we can deterministically prove stamp invalidation.
- The legacy MVC host explicitly disables EF6 initializers for both Catalog and Identity contexts (`Global.asax.cs`), and the Core host never calls `Database.Migrate()` or `EnsureCreated()`, so both hosts stay DML-only as required by the Identity schema owner.

## Schema provenance and ownership

| Writer | Toolchain | Where it runs | Evidence |
| --- | --- | --- | --- |
| Legacy MVC host startup | EF6 initializer (disabled) | `eShopLegacyMVC.Legacy/Global.asax.cs:80-87` sets `Database.SetInitializer<ApplicationDbContext>(null);` so the rollback host cannot issue DDL. |
| ASP.NET Core host startup | EF Core `LegacyIdentityDbContext` (no migrations) | `eShopLegacyMVC/Identity/IdentityServiceCollectionExtensions.cs` registers the DbContext for DI but never calls `Database.Migrate()`; the host relies on the shared schema and runs DML only. |
| Identity schema provisioning | Operator-controlled existing runbook (owner confirmation required before deployment) | Work-item retained instructions require the existing Identity schema provisioning to stay separately controlled. This task keeps both hosts/tooling DML-only so the designated operator can continue to run the sanctioned writer; confirming which runbook owns the schema is a deployment prerequisite outside this change. |

- Physical schema fingerprint: `.github/upgrades/scenarios/dotnet-version-upgrade/by-task/tsk-01ma090x6bj388x3vdfxdr5494/identity-schema-fingerprint.txt`. Captured by running `dotnet run --project tools/LegacyIdentityVerifier -- dump-schema --connection "Data Source=(LocalDb)\MSSQLLocalDB; Initial Catalog=Microsoft.eShopOnContainers.Services.IdentityDb; Integrated Security=True" --output <path>`, which interrogates the actual legacy database the hosts share. The SQL fixture and `IdentitySqlCompatibilityTests.SchemaFixtureMatchesLegacySnapshot` compare every column and non-primary-key index against this snapshot.
- `tools/LegacyIdentityVerifier` only supports read-only fingerprints and password verification. The former `dump-legacy-schema` command (which could create schema using the application connection) has been removed so schema creation can run only through disposable fixtures explicitly provisioned by the test harness.
- The disposable SQL fixture (`IdentitySchemaScripts`) mirrors that snapshot (column set, lengths and index names) so SQL compatibility tests exercise Core against the authoritative schema, not a hand-written substitute.

## Focused authentication tests

`eShopLegacyMVC.Host.Tests/AuthenticationFlowTests` now exercise every required flow through antiforgery-protected form posts:

| Scenario | Coverage |
| --- | --- |
| Registration success + duplicate email | `Register_CreatesUserAndSignsIn`, `Register_DuplicateEmailShowsValidationError` |
| Password policy enforcement | `Register_RejectsPasswordsThatViolatePolicy` (uppercase/digit enforcement) |
| Login success/invalid credentials | `Login_SucceedsWithLocalReturnUrl`, `Login_InvalidCredentialsReturnError`, `Login_RejectsNonLocalReturnUrl` |
| Lockout rendering | `Login_ReturnsLockoutViewWhenUserLocked` |
| Remember-me persistence | `Login_RememberMeIssuesPersistentCookie` |
| Logoff clears cookie | `LogOff_RevokesAuthenticationCookie` |
| Anonymous vs authenticated UserInfo | `UserInfo_RequiresAuthentication`, `UserInfo_ShowsClaimsForAuthenticatedUser` |
| Security-stamp invalidation | `SecurityStampChange_RejectsExistingCookie` |

Run locally with `dotnet test eShopLegacyMVC.Host.Tests/eShopLegacyMVC.Host.Tests.csproj`. Tests run against an in-memory SQLite store for fast iteration, and disable stamp caching so invalid cookies are rejected immediately.

## SQL Server interoperability proof

`IdentitySqlCompatibilityTests` provisions a disposable SQL Server schema that mirrors the legacy Identity v2 layout, using SqlLocalDB + `IdentitySchemaScripts`. The helper:

1. Installs and starts SqlLocalDB on demand (no Docker/LocalDB prerequisites).
2. Creates a dedicated database per test via `IdentitySqlDatabase`, applying the captured table definitions, key lengths and indexes.
3. Seeds users/roles with the legacy PBKDF2 (Identity v2) hasher.
4. Spins up the ASP.NET Core host against that database (via `SqlServerHostApplicationFactory`) and runs the end-to-end flows.
5. Drops the database after each test to leave no residue.

Covered evidence:

| Test | Guarantee |
| --- | --- |
| `CoreAuthenticatesLegacyCredentialsWithoutChangingHash` | Core host signs in a pre-existing legacy user, leaves the stored hash/security stamp unchanged, and keeps legacy role assignments intact. Schema fingerprints (information_schema + sys.indexes) are captured before/after the Core session and must match byte-for-byte. |
| `LegacyVerifierAcceptsCoreGeneratedHashes` | Register/sign-in through Core against SQL Server, then verify the stored hash using the legacy Identity v2 PBKDF2 implementation to prove backward compatibility. |
| `SchemaMetadataRemainsStableDuringCoreWrites` | Executes Core register/login flows and asserts that every Identity table column/index definition remains identical to the baseline fingerprint. |

To rerun the compatibility suite (Windows only): `dotnet test eShopLegacyMVC.Host.Tests/eShopLegacyMVC.Host.Tests.csproj --filter IdentitySqlCompatibilityTests`. SqlLocalDB installs automatically if missing.

## Operations hand-off

- Identity SQL schema changes remain under the operator-confirmed provisioning process outside this repository. Both hosts keep `Database.SetInitializer` disabled / omit runtime migrations so only that sanctioned writer can perform DDL.
- Cross-host compatibility evidence lives in `IdentitySqlCompatibilityTests` logs; archive the `identity-authentication` scenario artefacts when final validation runs so ops can re-run them before cutover.
- Final composition must still configure a shared ASP.NET Core data-protection key ring so cookies issued by one Core instance survive restarts/scale-out. That work happens in the composition task once the hosts run side-by-side.
