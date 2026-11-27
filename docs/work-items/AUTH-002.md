# AUTH-002 — Sign-in and teams

GitHub issue: [#10](https://github.com/Ravynnox/Calliqo/issues/10)

## Objective
Provide secure sign-in and authorized team access.

## Roadmap status
In progress. Owner approved the walkthrough on 2026-11-27. Initial Auth0 signup/sign-in and authenticated session are owner-verified; broader task acceptance remains pending.

## Dependencies
[AUTH-001 (#9)](https://github.com/Ravynnox/Calliqo/issues/9), [TECH-003 (#7)](https://github.com/Ravynnox/Calliqo/issues/7)

## Acceptance criteria
- [ ] Coaches sign in and select only authorized teams.
- [ ] Organizations, memberships, explicit permissions, and team ownership are enforced.
- [ ] Initial subscription entitlements assume authorized teams are subscribed without payment integration.
- [ ] Critical authentication and authorization paths are tested.
- [ ] First real sign-in/team request endpoint validates input: valid requests succeed; malformed/invalid fields return 400 Problem Details with field-specific errors and traceId; contract tests cover both outcomes (transferred from TECH-003 #7 on 2026-11-02).

## Evidence and remaining work
Owner approved starting on 2026-11-27. Provider setup instructions are delivered in chat; screenshots now show a development tenant and Calliqo Development Regular Web Application. The owner reports callback/logout URLs saved; screenshots show the email/password connection enabled and Disable Sign Ups off. Backend OIDC/cookie wiring is present and the owner reports successful real signup/sign-in with authenticated session JSON. Request-validation demonstration was transferred from TECH-003 (#7) on 2026-11-02; the weather exercise is cancelled. If endpoint sequencing changes, explicitly transfer this criterion to the first real write endpoint before closing AUTH-002.

## Project placement
In Progress following dependency completion and owner task approval.

## Repository context
- [Roadmap](https://github.com/Ravynnox/Calliqo/blob/main/docs/ROADMAP.md)
- [Development state](https://github.com/Ravynnox/Calliqo/blob/main/docs/DEVELOPMENT_STATE.md)
- [Working instructions](https://github.com/Ravynnox/Calliqo/blob/main/AGENTS.md)

Snapshot: 2026-11-27. Local documentation changes must be committed and pushed by the owner before GitHub links reflect them.

## Checkpoint evidence and next action
- Provider: development tenant, Regular Web Application, hosted email/password signup.
- Non-secret domain: dev-74aa32ajutu4eh4e.us.auth0.com.
- Public client ID: FFYyp3MhzSiHuFKd1wQO6eNf0EscsMQ1.
- Owner reports backend User Secrets saved; secret contents were not inspected.
- HTTPS origin https://localhost:7253; callback /signin-oidc; logout callback
  /signout-callback-oidc is registered and provider logout is owner-verified.
- OpenID Connect 10.0.5 and authentication-registration source observed. Program.cs
  wiring/login/protected session source independently inspected.
- Owner reported build and vulnerability check passed. Supplied test attachment
  289bf763-3aac-4755-ab11-4e51f5a27ece shows six of eight passed, two Docker fixture
  failures; owner reports subsequent full rerun passed all eight.
- Owner reports actual browser flow: anonymous session 401, hosted Auth0 login,
  test coach signup, callback and authenticated JSON; emailVerified true confirmed by owner report.
- Published partial checkpoint de4fd954c1081077edd998871b277f01bee32150; local HEAD
  and live GitHub main match. CI run 46014714408 passed both frontend/backend jobs;
  verified by remote API read-back. Next: logout/CSRF and session controls. Keep open.
- Remaining: server-side session revocation, persisted app users,
  organizations/teams, memberships/permissions, entitlements, browser workflow,
  real-write validation/error contracts and broader authorization coverage.
- No production readiness or complete AUTH-002 acceptance is claimed. Keep issue open;
  owner controls source/configuration and Git changes.

## Resolved development blockers
Initial Smart App Control DLL block was followed by owner-reported successful HTTPS
retry after pending-restart guidance. Keep Smart App Control On; Off advice was
withdrawn after owner observed a reinstall warning. Exact cause unproven. Docker
availability initially blocked two tests; owner reports full eight-test rerun passed.

## Logout checkpoint — owner-verified, publication pending
- Source inspection confirms GET confirmation and POST logout, secure antiforgery
  cookie, explicit validation and Auth0 client_id/sid logout hint with SaveTokens false.
- Prior Codex no-restore solution build passed with zero warnings/errors; owner
  reports fourteen backend tests pass after adding six logout cases.
- Owner reports real provider logout returns the completion message, protected
  session returns 401, and subsequent login shows the Auth0 login page.
- No copied-cookie/server-side revocation is implemented or verified.
- Next: publish a partial logout/CSRF checkpoint referencing #10, verify CI, then
  continue session revocation. Keep this issue open; broader criteria remain pending.
