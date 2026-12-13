# AUTH-002 — Sign-in and teams

GitHub issue: [#10](https://github.com/Ravynnox/Calliqo/issues/10)

## Objective
Provide secure sign-in and authorized team access.

## Roadmap status
In progress, ready for owner publication of final acceptance evidence. Current-operation acceptance checks are locally verified; new test/docs commit and its CI result remain pending. Full AUTH-003 isolation and production gates remain separate.

## Dependencies
[AUTH-001 (#9)](https://github.com/Ravynnox/Calliqo/issues/9), [TECH-003 (#7)](https://github.com/Ravynnox/Calliqo/issues/7)

## Acceptance criteria
- [x] Coaches sign in and select only authorized teams. Published API/React checkpoints and owner browser checks; see evidence below.
- [x] Organizations, memberships, explicit permissions, and team ownership are enforced for current creation/list/detail operations; role matrix verified in the 95-test run.
- [x] Initial subscription entitlements assume authorized teams are subscribed without payment integration; assigned-role API tests verify access without billing setup.
- [x] Critical authentication and authorization paths are tested: 95 backend cases pass; 16 frontend cases were verified in the published React checkpoint.
- [x] First real sign-in/team request endpoint validates input: valid requests succeed; malformed/invalid fields return 400 Problem Details with field-specific errors and traceId; contract tests cover both outcomes (transferred from TECH-003 #7 on 2026-11-02).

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

## Logout checkpoint — published and CI verified
- Source inspection confirms GET confirmation and POST logout, secure antiforgery
  cookie, explicit validation and Auth0 client_id/sid logout hint with SaveTokens false.
- Prior Codex no-restore solution build passed with zero warnings/errors; owner
  reports fourteen backend tests pass after adding six logout cases.
- Owner reports real provider logout returns the completion message, protected
  session returns 401, and subsequent login shows the Auth0 login page.
- No copied-cookie/server-side revocation is implemented or verified.
- Logout/CSRF published in 6420a1be2b8392d6be0c8493830df3b8fd12f6a4; local HEAD
  and live GitHub main matched. CI run 46020088001 passed both jobs, verified by API.
- Next: server-side session revocation. Keep this issue open; broader criteria pending.

## Durable session checkpoint — published and CI verified
- Migration 20261127150833_AddAuthenticationSessions creates the identity session table;
  prior supplied output confirms successful local application and baseline tests.
- PostgresTicketStore and cookie SessionStore registration are present. Key hashing,
  protected tickets, expiry/renewal limits, account identity binding and deletion are
  exercised by focused PostgreSQL tests. No in-memory identity fallback is configured.
- Logout tests now issue cookies through the framework and use real PostgreSQL. A
  copied-cookie test verifies 200 before logout and 401 for the same copy afterward.
- OIDC issuer deletion caused a live callback failure; ClaimActions.Remove(iss) now
  preserves the validated issuer, with a mapping regression test. No issuer fallback
  or validation bypass was introduced.
- Current inventory: twenty-six test cases; owner reports tests passed. Screenshot
  shows authenticated true/emailVerified true; owner confirms successful logout.
  Codex inspected source but did not rerun the full suite or observe the live callback.
- Published ee88df457ea64eca3cc1f390a94a0b03f716e067; local HEAD/live GitHub main
  matched. CI run 47649947124 passed both frontend/backend jobs, including SDK setup.
  Includes owner SDK change 10.0.400/latestFeature; local selection was 10.0.404.
- Next: expired-session cleanup. A cosmetic trailing-space blank line remains in
  AuthenticationExtensions.cs for the next ordinary checkpoint; no history rewrite.
- Remaining: expired-session cleanup, account-wide revocation/disabled-account behavior,
  durable production key configuration, internal users, organizations/teams,
  memberships/permissions, entitlements, browser workflows and real-write validation.
- Keep AUTH-002 open; no production readiness or full task completion is claimed.

## Expired-session cleanup checkpoint (2026-12-06)
Cleanup method, five-minute hosted worker, DI wiring and test-host exclusion are
present. Owner reports all 31 backend tests pass; Codex did not rerun them.
Owner confirmed the scheduled cleanup success log appeared. Manual worker failure/
retry behavior remains unverified. Published eba217d; CI 47708029347 passed both backend/frontend jobs, verified by remote API.
Keep issue open; this does not complete broader AUTH-002 acceptance.
## Internal-user walkthrough approved (2026-12-06)
Owner approved starting persisted internal users. First step plans identity.users
with an internal UUID, unique issuer/subject mapping, creation time and disabled
flag. Four database cases target persistence, duplicate identity rejection and
independent issuer/subject boundaries (35 total backend cases expected). No schema
or test result claimed yet. Sign-in provisioning, disabled-user enforcement and
account-wide revocation follow; the first schema step alone does not enable them.
## Internal-user schema evidence and provisioning plan (2026-12-06)
Owner reports 35 backend cases passing. Model, mapping, additive user migration and
four schema cases were inspected; development database migration application remains
unconfirmed in the latest report. Next walkthrough covers validated-callback user
provisioning, conflict handling, trusted internal IDs and seven new cases. Expected
42 cases is a plan, not a result. Existing-session disabled checks/revocation follow;
keep AUTH-002 open and hold publication until the sign-in checkpoint is verified.
## User provisioning checkpoint (2026-12-08)
Owner reports 42 tests pass. Provisioner, validated-ticket hook, internal-ID claim
and session output are present; preceding missing-constant/capitalization blocker
is resolved in inspected source. Owner verified a real Auth0 round trip with stable userId across logout/re-login. Migration history was not independently inspected. Published eea0f23; CI run 48087078843 passed both jobs, verified by API. Cosmetic source whitespace can be cleared in the next ordinary checkpoint. Existing
cookie enforcement and account-wide revocation follow; keep this issue open.
## Existing-session enforcement checkpoint (2026-12-08)
Validator, cookie registration and logout-test identity updates are present. Source
inventory is 52 cases; owner reports all provided automated/manual checks work.
Codex inspected code without rerunning tests or independently observing browser
behavior. Account-disabled 401, new-login 403 and re-enable/fresh-login recovery
are owner-confirmed. Diff check passed. Published 359fed5; CI run 48093739493 passed both jobs, verified by remote API.
The hook removes encountered rejected sessions; permanent account-wide revocation
of unpresented sessions follows. No migration/package change. Keep issue open.

## Account-wide revocation plan (2026-12-08)
Owner approved the walkthrough: user session-version counter, additive migration,
server-issued version claim, cookie comparison and atomic revocation operation.
Ten new cases planned (62 backend total); no new implementation/result claimed.
Two-browser local check will bump only the owner's test account version and verify
both old sessions fail while a fresh sign-in succeeds. No counter reset. Browser
self-service endpoint/CSRF tests and provider-event integration remain subsequent.
## Revocation test/migration evidence (2026-12-12)
Owner reports passing tests and completed migrations. AddUserSessionVersion and
ten new cases were inspected (62-case inventory); Codex did not rerun or inspect
local migration history. Owner confirmed the two-browser invalidation/fresh-login check already passed. Published 76566a9; CI 49002292547 passed both jobs, verified by remote API. Cosmetic source whitespace can be cleared in the next ordinary checkpoint. Keep AUTH-002 open.
## Self-service logout-all test checkpoint (2026-12-12)
GET confirmation and CSRF-protected POST /auth/logout-all are present. Owner
reports 69 backend tests pass and confirms new browser action verification (logout, second-session 401, fresh-login stable ID). Codex inspected source without rerunning/observing the browser. Published fba0b9; CI 49028048637 passed both jobs, verified by remote API. No migration.
Keep issue open; no all-device Auth0 SSO logout/provider-event integration claimed.
## Organization/team onboarding sequence approved (2026-12-12)
Owner approved starting the product workflow. First schema step: organizations,
organization memberships, teams and team memberships with composite organization
boundary constraints. Next: transactional verified-coach creation, authorized team
listing and input/CSRF contract tests; then React onboarding/dashboard. No schema
implementation or new result claimed. Existing 69 tests are the baseline, not
new organization/team behavior coverage. Hold publication until API behavior is
exercised. Role definitions alone do not implement permission enforcement.
## Organization/team schema scaffold (2026-12-12)
Owner reports EF discovery/scaffolding recovered after Windows restart. Reviewed
migration 20261212215619_AddOrganizationsAndTeams: four additive tables, membership
keys, roles and composite organization-boundary constraints; valid Down ordering.
Database application and 69-test baseline rerun remain pending. No organization
creation/authorization behavior or UI completion claimed. Hold publication until
creation/listing API tests cover the new behavior; AUTH-002 remains open.
## Schema regression result / API plan (2026-12-12)
Owner reports 69 baseline tests pass. Next walkthrough plans verified-coach,
CSRF-protected organization-plus-first-team creation with server-owned roles and
transactional persistence, authorized team list/detail, and a CSRF token endpoint.
FluentValidation 12.2.0/manual JSON error handling is planned. No API implementation
or new behavior verification claimed. Focused endpoint tests follow before the
React onboarding screen and publication; do not close AUTH-002 from baseline tests.
## Organization/team backend test checkpoint (2026-12-12)
Owner reports endpoint tests pass; inspected inventory is 88 backend cases with
19 new organization API cases. Schema/migration, verified-coach/CSRF creation,
server-owned memberships, authorized team list/detail and field-specific Problem
Details are present. Tests cover forged IDs/roles, two-user read isolation and
membership removal. Codex did not rerun. Diff check passed. Published fb4d8fe; CI 49033874772 passed both jobs, verified by remote API. React onboarding remains pending. AUTH-003 full write/relationship/role coverage
and remaining AUTH-002 acceptance are not claimed complete. Keep issue open.
## React connection checkpoint planned (2026-12-12)
Owner approved frontend onboarding continuation. First connect local HTTPS5173,
host-preserving Vite auth/API proxies and exact Auth05173 allowlists; backend
login/logout return to /. Keep certificate/key files ignored, proxy TLS verified
and test/build independent of certificates. Existing 88 backend/one frontend
checks plus front-origin login/session/logout manual validation are expected;
no new implementation or results claimed. React form/dashboard follows.
## React connection source and test report (2026-12-13)
Owner reports all tests passed. Inspected source confirms fixed root redirects
for login and logout completion, host-preserving HTTPS Vite proxies, and ignored
local certificate paths. No independent test rerun or current count supplied.
Frontend-origin browser login/session/logout and saved Auth0 allowlists remain
unverified. Verify this round trip before replacing the starter with onboarding.
Changes are local/uncommitted; task remains open.
## Frontend connection browser check passed (2026-12-13)
Owner confirms frontend-origin sign-in/root return, authenticated session JSON,
logout/root return and post-logout 401 all passed. Prior automated checks also
reported passing. React onboarding/form/team dashboard remains the next approved
work; client still contains the Vite starter. No new commit/CI verification claimed.
## React workspace and creation continuation (2026-12-13)
Owner reports working React sign-in/team screens and zero audit findings. Source
and eight RTL cases inspected; Codex did not rerun. Next chat walkthrough provides
shadcn setup and organization/first-team form, CSRF POST, inline server validation,
saved-team navigation and eight additional cases. Implementation/live creation/
publication remain pending; keep issue open.
## React onboarding locally verified, publication pending (2026-12-13)
React sign-in/session, authorized team list/overview and organization/first-team
creation are present, with required frontend libraries, fresh CSRF/inline errors,
401 handling and pending-submit protection. Owner reports clean checks including
zero audit findings and successful live organization creation. Inspected frontend
inventory: 16 cases. Codex did not rerun/observe browser behavior; diff check passed.
Next: owner commit/push source/config/docs, then CI verification. Keep issue open;
remaining explicit permission/entitlement criteria and AUTH-003 are not completed
by this frontend checkpoint. No remote issue/Project mutation performed.
## React onboarding published / CI success (2026-12-13)
Published 218cdf795f233b1a236370eada1138d4b99daa07; local HEAD and live GitHub main
matched. CI 49122824549 passed both frontend/backend jobs, API read-back verified:
https://github.com/Ravynnox/Calliqo/actions/runs/49122824549.
Working tree was clean before post-CI notes. React onboarding publication is no
longer pending. Keep AUTH-002 open for remaining acceptance review; broader
permissions/entitlements/AUTH-003 are not declared complete. No issue/Project writes.
## Remaining acceptance review (2026-12-13)
Sign-in/team selection and real request validation are evidenced by published
218cdf7/fb4d8fe, passing CI and owner browser checks. Current explicit team read
permission and the no-billing MVP entitlement rule are described in TEAM_ACCESS.md.
Seven role/entitlement cases are provided in chat but not yet implemented/run;
remaining permission/critical-path/entitlement checkboxes stay open until verified.
No new production billing or football-write implementation is needed for this
current-operation checkpoint. Broader AUTH-003 remains planned. Live GitHub issue
#10 is open but its body is stale; refresh on authorized task wrap-up. No external
issue/Project write performed. Expected 95 backend cases after owner edits.
## Final current-operation acceptance checks passed (2026-12-13)
Codex reviewed the seven new cases and test helper change, then ran
`dotnet test .\Calliqo.slnx --no-restore --verbosity quiet --logger 'console;verbosity=quiet'`
outside the sandbox with approved access. Result: 95 passed, zero failed/skipped,
14 seconds reported test duration; command exit 0. Initial sandbox attempt could
not access Docker/Windows logging and is not a passing run or application failure.
No application source or Git changes performed by Codex. Role/entitlement cases
are now implemented and verified. The current AUTH-002 criteria are locally met;
commit this evidence and the tests, verify CI, then obtain authorization for remote
issue/Project synchronization and closure. Keep status In progress until published.
AUTH-003's broader cross-team operation/relationship coverage and production gates
are separate; this verification does not declare them complete.