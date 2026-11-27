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
  /signout-callback-oidc is registered but application logout remains pending.
- OpenID Connect 10.0.5 and authentication-registration source observed. Program.cs
  wiring/login/protected session source independently inspected.
- Owner reported build and vulnerability check passed. Supplied test attachment
  289bf763-3aac-4755-ab11-4e51f5a27ece shows six of eight passed, two Docker fixture
  failures; owner reports subsequent full rerun passed all eight.
- Owner reports actual browser flow: anonymous session 401, hosted Auth0 login,
  test coach signup, callback and authenticated JSON; emailVerified true confirmed by owner report.
- Next: owner publishes a partial AUTH-002 checkpoint referencing #10; verify CI
  before continuing with logout/CSRF and session controls. Keep this issue open.
- Remaining: logout with CSRF protection, session revocation, persisted app users,
  organizations/teams, memberships/permissions, entitlements, browser workflow,
  real-write validation/error contracts and broader authorization coverage.
- No production readiness, complete AUTH-002 acceptance, or implementation publication
  is claimed. Keep issue open; owner controls source/configuration and Git changes.

## Resolved development blockers
Initial Smart App Control DLL block was followed by owner-reported successful HTTPS
retry after pending-restart guidance. Keep Smart App Control On; Off advice was
withdrawn after owner observed a reinstall warning. Exact cause unproven. Docker
availability initially blocked two tests; owner reports full eight-test rerun passed.
