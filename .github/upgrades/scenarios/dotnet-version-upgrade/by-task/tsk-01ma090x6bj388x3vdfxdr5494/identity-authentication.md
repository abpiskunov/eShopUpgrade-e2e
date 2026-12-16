# Identity authentication parity (Core host)

## Summary

- Core MVC now exposes `/Account/*` and `/UserInfo/Index` using MVC controllers that mirror the legacy OWIN flows (login, register, logoff, claims display) with the original validation, remember-me semantics, and redirect rules.
- Views (`Views/Account`, `Views/UserInfo`, `_LoginPartial`, `Lockout`) were ported to Razor so the Core layout can embed them without touching the shared layout or Program.cs entry point.
- Cookie auth is configured with the legacy route names, stamp validation window (30 minutes) and an explicit security-stamp validator hook so schema-owned stamps are respected.
- Host tests (`AuthenticationFlowTests`) run end-to-end form submissions (including antiforgery tokens) against the Core host by swapping the identity DbContext to an in-memory SQLite database seeded through `UserManager`. The suite covers registration success/duplicates, multiple password/login flows, remember-me persistence, anonymous vs authenticated UserInfo access, and lockout rendering. This keeps the controllers honest until we can run against a faithful SQL Server copy.

## Schema verification gap

The repo still lacks an automated way to provision a disposable SQL Server instance with the actual Identity v2 schema (table lengths/indexes). The Host tests currently exercise the exact EF Core model but on SQLite. We still need:

1. A dockerized SQL Server or LocalDB-backed fixture seeded with the legacy schema and at least one pre-existing user record captured from a real dump (with hashed password/security stamp).
2. A compatibility test that signs in using the Core host against that SQL database, then validates the same password through the legacy OWIN stack to prove hash/stamp compatibility in both directions.

Until those assets exist, cross-host schema verification remains partially blocked. The new tests and controller work keep regressions visible, but Ops must still supply the sanctioned schema snapshot before cutover. Document and track this dependency in the final integration checklist.*** End Patch
