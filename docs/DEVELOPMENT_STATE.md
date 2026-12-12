# Development State

## Working rules
Read AGENTS.md, this file, ROADMAP.md, ARCHITECTURE.md, DECISIONS.md,
WORK_TRACKING.md, and the active issue before work. Codex may maintain docs;
owner controls source/configuration/infrastructure and Git changes. Present
all actionable walkthroughs directly in chat for every task/document. Never
read/display actual .env or User Secrets unnecessarily.

## Current state — reviewed 2026-12-06
- OBS-001 acceptance is verified: published faddf7d and successful CI.
- Issue #8 is closed and Project card Done; both confirmed by remote read-back.
- Last completed decision task: AUTH-001 — Identity decision (#9), owner approved starting on 2026-11-06.
- Owner prefers managed sign-in and public coach registration/organization-team creation.
- Owner accepted ADR-002 on 2026-11-06: Auth0 hosted login, backend OIDC/PKCE,
  secure app cookies, eight-hour sessions and app-owned memberships. Decision
  published in 217b049. AUTH-002 is in progress; initial sign-in round trip is owner-verified.
- FND-003 second-computer verification remains explicitly deferred.

## Published foundation
- TECH-001 c06c03d: React/TypeScript/Vite and .NET 10 scaffolds, tool pins,
  baseline tests. Scoped minimatch 11.0.1 override remains under ADR-001.
- TECH-002 05e1abd: PostgreSQL Compose, private local connection configuration,
  EF/Npgsql context and probe migration, health separation, isolated persistence
  test, and owner-verified named-volume durability.
- TECH-003 a77b651: /api/v1, OpenAPI/error contract tests, and GitHub Actions.
  Run 41551585014 passed one frontend/four backend tests for that checkpoint.
- OBS-001 faddf7db0f72b49432fe872594142c640411a48e: local LGTM 0.39.0 with optional
  Compose profile and loopback ports 3000/4318; OpenTelemetry 1.20.1 packages;
  opt-in OTLP export; JSON request summaries; Activity trace-ID error correlation;
  native Npgsql traces with SQL/data-source tag cleanup; SELECT 1 readiness;
  incoming trace-ID and isolated readiness HTTP tests.

## Verified OBS-001 evidence
- https://github.com/Ravynnox/Calliqo/actions/runs/41898883349 passed both jobs
  for faddf7d. Remote logs confirm one frontend test and six backend tests passed,
  zero failed/skipped, and zero backend build warnings/errors. Lint/build passed.
- Local HEAD, origin/main, and live GitHub main matched faddf7d; working tree was
  clean before writing these post-run completion notes.
- Owner reports manual success: matching HTTP/database/log traces, latency/error
  metrics, database outage live 200/ready 503 and recovery 200, LGTM outage while
  API remains responsive at 200, and fresh exports after LGTM recovery without
  API restart. Owner also reports HTTP marker/driver-event privacy checks passed.
- Codex did not independently execute those manual checks or inspect Grafana.
- Tag cleanup does not automatically redact arbitrary future exception events.
  Reassess telemetry attributes/events as application features are introduced.
- Application secrets are not needed by CI. .env remains local/ignored; API
  configuration does not automatically read Compose .env.

## Deliberately pending
- AUTH-001 decision is accepted in decisions/ADR-002-identity.md before AUTH-002 sign-in/team
  implementation. Real request validation is tracked in AUTH-002 (#10); the
  weather days-query exercise is cancelled and must not be recreated.
- Remaining required frontend libraries and football modules follow their roadmap
  tasks; their absence is not a missed foundation walkthrough.
- Cloud provider, IaC tool/state protection, production telemetry storage/hosting,
  Grafana dashboards/alerts, backups/restore and renderer remain open. Identity
  provider/design is selected; production plan/operational fit remains a gate.
- PersistenceProbe is temporary. Remove via migration before MVP once real module
  persistence coverage replaces it. Do not rewrite published migrations.
- Local PostgreSQL bootstrap role is privileged; production requires separate
  runtime and migration/provisioning permissions.
- Main-push CI success does not verify PR-trigger behavior, required merge checks,
  production readiness, or second-computer retrieval.

## Documentation and Git
- Owner published the accepted AUTH-001 decision and OBS-001 completion notes
  in 217b0496c3a4f71feff56199df605ef5f2641e65. Local HEAD and live GitHub main
  matched on 2026-11-06; the working tree was clean before these handoff updates.
- AUTH-001 issue #9 is closed/completed and Project Done; AUTH-002 issue #10
  is open and Project In Progress. Remote read-back verified on 2026-11-27.
- Current task: AUTH-002 (#10), walkthrough approved on 2026-11-27. First checkpoint:
  Auth0 development signup/sign-in round trip now reported working; broader acceptance remains pending.
- These completion-status notes can accompany the next meaningful checkpoint;
  no separate status-only commit is required. No tests run for documentation-only work.

## AUTH-002 current checkpoint
- Screenshots show development-tagged Auth0 tenant and Calliqo Development Regular
  Web Application, email/password connection enabled, and public signup allowed.
  Owner reports URL settings and backend User Secrets saved; secrets were not inspected.
- OpenID Connect 10.0.5 reference and cookie/OIDC registration source were inspected.
  Program.cs now registers authentication, middleware, fixed-target /auth/login, and
  protected /api/v1/auth/session. Session output contains authenticated/emailVerified.
- Owner supplied initial eight-test output: both projects compiled; six tests passed,
  including anonymous-session 401/Problem Details and PKCE challenge tests; two
  persistence tests could not connect to Docker. Owner reports subsequent rerun
  passed all eight after Docker availability guidance. No independent rerun claimed.
- Owner reports manual HTTPS health success, anonymous session 401, Auth0 hosted
  login, test coach signup, and authenticated JSON after the actual callback.
  This verifies the initial provider/cookie round trip by owner report; email
  verification is now also confirmed by owner report (emailVerified true).
- Partial AUTH-002 checkpoint published: de4fd954c1081077edd998871b277f01bee32150.
  Local HEAD and live GitHub main match; working tree was clean before this update.
  CI run 46014714408 completed successfully; frontend and backend jobs verified.
  Next guided checkpoint: logout with CSRF protection, followed by session controls.
- Remaining: server-side session revocation, persisted internal users, organizations,
  memberships/permissions, entitlements, browser integration and real-write validation.
  AUTH-002 remains open/In Progress; de4fd95 is a partial implementation checkpoint.

## Resolved local execution symptoms
Smart App Control blocked the API DLL with 0x800711C7. Read-only event logs identified
policy 0283ac0f-fff1-49ae-ada1-8a933130cad6, already active in early November. SDK/runtime
matched earlier versions; DLL had no Zone.Identifier. Nov 13 update records and both
pending-restart flags were observed. Owner reports startup/HTTPS success after restart
guidance; exact cause remains unproven. Keep Smart App Control On. Earlier advice to
turn it Off was withdrawn after the owner saw a reinstall warning. No OS protection
settings or restarts were performed by Codex. Earlier Docker fixture failures are
superseded by the owner-reported successful eight-test rerun.

## Latest logout checkpoint — published and CI verified
- Logout endpoint, antiforgery configuration, Auth0 sid/client_id signout event,
  fake logout metadata and LogoutTests.cs source independently inspected.
- Codex previously ran dotnet build Calliqo.slnx --no-restore: zero warnings/errors.
  Owner reports all fourteen backend tests now pass. No independent test rerun.
- Automated cases cover anonymous confirmation, GET preserving session, missing/
  invalid/mismatched antiforgery tokens preserving session, valid browser cookie
  deletion and provider redirect. Fake provider tests do not end a real SSO session.
- Owner reports real browser outcomes: signed-out completion message, session 401,
  and Auth0 login page on next sign-in navigation. Browser/provider logout is
  verified by owner report; copied-cookie revocation is not implemented.
- Owner published logout/CSRF in 6420a1be2b8392d6be0c8493830df3b8fd12f6a4.
  Local HEAD and live GitHub main matched; working tree was clean before these notes.
  CI run 46020088001 passed frontend and backend jobs, verified by remote API.
- Next: server-side session revocation within AUTH-002. These completion notes
  can accompany its next meaningful checkpoint; no status-only commit required.
- AUTH-002 remains open/In Progress. Persisted app users, team authorization,
  entitlements, browser workflow and real-write validation also remain pending.

## Server-side session checkpoint — published and CI verified 2026-12-06
- AuthenticationSession, DbContext mapping and migration
  20261127150833_AddAuthenticationSessions are present. Prior owner-supplied output
  confirms the migration applied and fourteen baseline tests passed.
- PostgresTicketStore source inspected: random 256-bit keys, hashed lookup keys,
  per-key Data Protection payloads, expiry checks, identity binding and conditional
  renewal that cannot recreate removed rows or extend original expiration.
- Singleton ITicketStore/TimeProvider and named cookie SessionStore are now registered.
  LogoutTests uses real disposable PostgreSQL and framework-generated cookies;
  copied-cookie replay is checked before/after original-browser logout.
- Focused store suite initially had one wrong exception expectation. EF/Npgsql wraps
  transient failures in InvalidOperationException with inner NpgsqlException; test
  corrected and owner reported the twenty-four-case suite passed.
- Live callback initially failed because OIDC default claim actions remove iss.
  AuthenticationExtensions now removes that deletion action, preserving the validated
  issuer. A mapping regression test is present. Issuer/signature validation stays intact.
- Current test inventory is twenty-six cases. Owner reports tests passed after the fix;
  screenshot confirms authenticated true/emailVerified true, and owner reports successful
  logout. Codex did not rerun this suite or inspect a live Auth0 callback.
- Owner published session-store checkpoint ee88df457ea64eca3cc1f390a94a0b03f716e067.
  Local HEAD and live GitHub main matched; working tree was clean before these notes.
  CI run 47649947124 passed both jobs, including SDK setup/build/backend testing.
  Next: expired-session cleanup within AUTH-002. Account-wide revocation,
  internal users, teams/permissions, entitlements and real-write validation remain pending.
- Owner changed global.json to SDK 10.0.400 with latestFeature; read-only dotnet --version
  selected 10.0.404. SDK change is included in ee88df4; CI SDK setup passed.
  No SDK/config/source changes were made by Codex.
- Production Data Protection key persistence/protection/sharing remains a cloud/IaC gate.
  AUTH-002 remains open/In Progress; the current checkpoint does not complete it.

Pre-commit formatting check found trailing spaces on the blank line after ClaimActions.Remove(iss) in AuthenticationExtensions.cs (line 77 at review). Owner must clear that whitespace and rerun staged diff check. Codex left source unchanged. Owner staging walkthrough explicitly includes existing global.json SDK change together with session source/tests/migration and documentation; new CI verification remains pending.

Post-publication review: git show --check HEAD still finds trailing spaces on blank line 77 of AuthenticationExtensions.cs. Cosmetic only; owner can clear them in the next normal code checkpoint without rewriting published history. No source changes made by Codex. Completion notes can accompany the next meaningful commit; no status-only commit required. AUTH-002 remains open/In Progress.

## Expired-session cleanup checkpoint (2026-12-06)
Owner reports all 31 backend tests pass and the scheduled cleanup success log
appeared during the HTTPS API runtime check. Read-only inspection confirms the
cleanup method, five-minute hosted worker (500 rows per pass), shared concrete/
interface store registrations, test-host worker removal and cleanup test cases.
Codex did not rerun tests or independently observe the scheduled tick. Failure/
retry behavior is present in source but has not been manually exercised.
git diff --check passed with line-ending warnings only. The earlier trailing
spaces in AuthenticationExtensions.cs have been removed by the owner.
Cleanup source and documentation were published in eba217d15c7b99fc5aacf0d47ce778852888d22b.
Local HEAD and live GitHub main matched; the working tree was clean before these
post-publication notes. CI run 47708029347 completed successfully; both backend and frontend jobs were verified by remote API read-back. No migration or
package change was needed. Existing OTLP log filtering exports request summaries
only; cleanup console messages are not verified Grafana exports.
Cleanup checkpoint is published with successful CI. Owner approved the internal-user walkthrough on 2026-12-06. Start with the schema and database constraints, then wire validated sign-in and account/session enforcement. These post-publication notes can accompany the next meaningful commit; no status-only commit is required.
AUTH-002 remains open; account-wide revocation, disabled-account behavior,
production key configuration and broader user/team work remain pending.

## Internal-user schema checkpoint (2026-12-06)
Owner reports all 35 backend tests pass. Read-only inspection confirms ApplicationUser,
identity.users mapping and migration 20261206221555_AddApplicationUsers. Migration Up
creates only the five-column user table and unique issuer/subject index; Down drops
only that table. Schema tests cover persistence, duplicate rejection and both identity
boundaries. Codex did not rerun tests. Applying the migration to the development database
has not been independently verified or explicitly confirmed by the latest test report.
git diff --check passed with line-ending warnings only; schema and docs are uncommitted.
Next owner walkthrough: parameterized conflict-safe provisioning, post-validation OIDC
TicketReceived integration, server-assigned internal user claim, session response userId,
and seven callback/database cases (42 total expected). New login attempts for disabled
users are rejected; existing-cookie enforcement and account-wide revocation follow.
No provisioning, callback integration or new result is claimed yet. Provider email does
not merge identities; no password/profile/token storage is introduced. Existing cookies
without the new user claim require a fresh sign-in for the manual userId verification.

## Provisioning compile blocker (2026-12-08)
Read-only inspection found CalliqoClaimTypes.cs missing and Program.cs referencing
CalliqoClaimTypes.Userid instead of UserId. Owner guidance restores the shared
constant class and corrects capitalization, then reruns the solution tests.
The additional Claim constructor diagnostic may be cascading from the unresolved
type. No code changes or new build/test result claimed; 42 cases remain expected.
## User provisioning checkpoint: owner-verified (2026-12-08)
Owner reports all 42 backend tests pass and verified the same non-null internal
userId after real Auth0 logout and sign-in with the same account. Codex inspected
the provisioner, validated-ticket hook, scoped registration, shared claim constant
and session response; it did not rerun tests or independently observe the browser.
The prior missing-constant/capitalization compile blocker is resolved. The additive
user migration and tests are present; actual local migration-history output was
not inspected, while the successful provisioning round trip is owner-reported.
This verifies the internal-user sign-in checkpoint locally. New sign-ins for disabled
users are rejected by the callback; existing-cookie enforcement and account-wide
revocation remain pending. No broader authorization or production readiness claimed.
Provisioning published in eea0f23a68fe013080e148331b25c950ee3d82d5. Local HEAD,
origin/main and live GitHub main matched; working tree was clean before these
post-publication notes. CI run 48087078843 succeeded; frontend and backend jobs
were verified separately through the remote API. The owner's earlier run list
preceded the new run appearing. Published commit still contains a cosmetic
trailing-space blank line 131 in AuthenticationExtensions.cs; fix it with the next
ordinary source checkpoint without rewriting history. Code/Git remain owner-controlled.
These completion notes can accompany the next meaningful commit; no status-only
commit is required. No second-computer synchronization is claimed.
AUTH-002 stays open/In Progress. Next guided checkpoint after publication: reject
existing sessions for disabled/missing users and bind sessions to the internal ID.

## Existing-session validation checkpoint: owner-verified (2026-12-08)
Owner reports the provided automated and manual checks all work. Current source
inventory is 52 backend cases: ten new HTTP validation cases plus the existing 42.
No raw test output was supplied for this report; Codex did not rerun the suite or
independently observe the browser. Owner confirmation covers disabled session 401,
new-login 403, re-enable and successful fresh sign-in with the original user ID.
Read-only inspection confirms OnValidatePrincipal wiring, exact internal ID/issuer/
subject and enabled-user lookup, RejectPrincipal plus cookie-scheme sign-out, and
updated logout test user provisioning. HTTP tests cover active/missing/disabled
users, removal of the encountered session and copied-cookie rejection after
re-enable, plus malformed/missing/duplicate/mismatched/untrusted internal claims.
git diff --check passed with line-ending warnings only. Session validation and its
documentation are published in 359fed5a773c62d4aa7806d634c1ce021e5d4298. Local HEAD
and live GitHub main matched; the working tree was clean before these completion
notes. CI run 48093739493 passed both frontend and backend jobs, verified by remote
API read-back. No schema/package changes. Completion notes can accompany the next
meaningful owner commit; no separate status-only commit required.
This hook removes a rejected session when presented; permanent account-wide
revocation of all sessions remains pending. Old tickets without an internal ID
require fresh sign-in. No request-time user provisioning or cached account status.
AUTH-002 remains open/In Progress. Next proposed checkpoint: account-wide session revocation; obtain owner approval before its walkthrough.

## Account-wide revocation walkthrough approved (2026-12-08)
Owner approved starting account-wide revocation. Plan an additive bigint
identity.users.session_version column, default zero; trusted version claim on
validated sign-in; exact version comparison during existing-cookie validation;
and scoped UserSessionRevocation with one atomic database increment per call.
Revocation invalidates previously issued versions, including delayed cookie/ticket
writes carrying the old version. Fresh sign-ins reading the new version remain
allowed. This does not cancel already-authorized in-flight requests or end Auth0
SSO; browser self-service sign-out-everywhere and provider security-event handling
remain subsequent work. Expired/rejected ticket cleanup retains its existing role.
Owner walkthrough updates both HTTP-cookie helpers and adds ten cases: four
revocation facts, five invalid-version cases and one callback claim-replacement
case (62 total expected). Migration review/application, tests and two-browser
manual check remain pending; no implementation or new test result claimed yet.
No new package. No public endpoint accepting an arbitrary target user ID. Internal
service callers must enforce permission; a CSRF-protected self-service action follows.
The version counter must never be reset to an earlier value. Existing pre-version
cookies require fresh sign-in. Keep AUTH-002 open; owner controls source and Git.
## Revocation compile blocker (2026-12-12)
Owner supplied a failed solution build: API compiled, integration tests failed
with CS4003/CS1002 near line 447. Read-only inspection identified a stray standalone
S at line 446 in ApplicationSessionValidationTests.cs immediately before await
context.SignInAsync. Owner correction is to remove that character and rebuild.
No source changes or successful rebuild claimed. AddUserSessionVersion migration
is not present in the inspected Git status; migration/application and 62-case test
verification remain pending after the compile fix.
## Build recovered; editor diagnostics pending (2026-12-12)
Owner reports the solution build succeeds after removing the stray S; source
inspection confirms it is gone. VS Code still reports predefined System.String
missing in tests. Read-only inspection confirms net10.0 test project is included
in Calliqo.slnx, implicit usings are enabled and restore assets exist. Local SDK
selection is now 10.0.405 under the existing latestFeature policy. C# and C# Dev Kit
extensions are installed. Suspected design-time project/reference loading issue;
root cause unconfirmed. Owner guidance: save all, reload VS Code, select Calliqo.slnx
if prompted, then inspect C#/C# Dev Kit Output if unresolved. No project/package/SDK
changes made. Migration and 62-test revocation validation remain pending.
## Account-wide revocation checkpoint: owner-verified (2026-12-12)
Owner reports tests passed, migration finished and the two-browser manual check
was already completed successfully: both old sessions return 401 after the version
increment, and fresh sign-in succeeds with the original userId. Do not request a
repeat of that manual check without a new reason. Current source inventory is 62
backend cases. Codex inspected changes but did not rerun tests, inspect local
migration history or independently observe the browser.
20261212170321_AddUserSessionVersion adds only identity.users.session_version,
non-null bigint/default 0. Trusted version claims are issued on validated sign-in
and compared with the current user record. UserSessionRevocation increments the
version atomically. Tests cover account isolation, concurrent increments, a delayed
ticket write, unknown users, invalid version claims and replacement during callback.
Existing pre-version cookies require fresh sign-in. Never reset the version.
No browser self-service revocation endpoint/provider security-event integration yet.
Version revocation does not end Auth0 SSO or cancel already-authorized requests.
Stale stored tickets remain subject to rejection/removal and expiry cleanup.
Earlier syntax blocker is resolved by owner-reported successful build/tests. Editor
System.String diagnostics were not explicitly confirmed resolved; no code workaround.
Revocation is published in 76566a94293ee11cf0b3371171045df1e5d35e81. Local HEAD
and live GitHub main matched; working tree was clean before these completion notes.
CI run 49002292547 succeeded; frontend and backend jobs verified by remote API.
Published commit retains cosmetic blank-line spaces in ApplicationUser.cs line 14
and ApplicationSessionValidationTests.cs line 446; clear during a later ordinary
source checkpoint without rewriting history. These documentation notes can accompany
the next meaningful commit; no separate status-only commit needed.
This is a partial AUTH-002 checkpoint; keep the issue open. Next proposed work is
the CSRF-protected self-service sign-out-everywhere action, awaiting owner approval.
Code/Git remain owner-controlled. No second-computer synchronization is claimed.

## Self-service sign-out-everywhere checkpoint: owner-verified (2026-12-12)
Owner reports all 69 backend tests pass and confirms the new browser action:
confirmation preserves sessions, submitting completes logout, another independent
browser session returns 401, and fresh sign-in succeeds with the same userId.
Do not request a repeat of this or the earlier SQL-based check without new reason.
Read-only inspection confirms authenticated GET/POST /auth/logout-all, explicit
CSRF validation before revocation, target from validated claims, version increment,
local cookie/current Auth0 sign-out and reuse of /auth/logged-out. Seven HTTP cases
cover anonymous GET/POST, confirmation without mutation, missing/invalid/cross-browser
CSRF and caller-only revocation with copied/independent cookies and forged targets.
Codex did not rerun tests or independently observe the browser. git diff --check
passed with line-ending warnings only. No migration/package change. Self-service
logout-all and documentation are published in fba0b91037ac122eae9eadafc6cec0e204795b36.
Local HEAD and live GitHub main matched; working tree was clean before these
post-publication notes. CI run 49028048637 passed both frontend and backend jobs,
verified by remote API read-back. These notes can accompany the next meaningful
owner commit; no separate status-only commit required.
Next proposed AUTH-002 checkpoint: organization/team data model and ownership,
followed by authorized creation and real-write validation. Obtain owner approval
before that walkthrough. Provider security-event integration remains an explicit
outstanding security requirement to resolve before MVP acceptance.
No all-device Auth0 SSO logout or provider security-event integration claimed.
Keep AUTH-002 open; organization/team authorization and broader acceptance remain
pending. Source and Git changes remain owner-controlled.

## Organization/team onboarding walkthrough approved (2026-12-12)
Owner approved continuing toward visible product functionality. Current React app
is still the Vite starter; no organization/team module exists. Guided sequence:
(1) organization/team/membership schema, (2) verified-coach creation and authorized
listing endpoints with real validation/CSRF and ownership transaction, (3) React
onboarding and team dashboard with necessary frontend dependencies/proxy integration.
First schema step plans organization, organization membership, team and team membership
records. Organization roles: Owner/Administrator/Member; team roles: Owner/Coach/Viewer.
Roles are stored now; explicit permission behavior follows in server-side operations.
Team memberships carry organization ID and composite foreign keys to both their team
and organization membership, preventing cross-organization links. One user has one
membership per organization/team; names are not globally unique. UUIDs are assigned
by the application, delete behavior is restrictive, and timestamps use UTC.
No implementation/migration/new test result is claimed. Existing 69 backend cases
are the baseline for the schema step; endpoint and isolation tests must exercise
new behavior before the onboarding checkpoint is complete or published.
No cloud/provider infrastructure detour is needed for local onboarding. AUTH-002
remains open and AUTH-003 boundary acceptance still requires dedicated verification.
## Organization migration blocked by application control (2026-12-12)
Owner reports EF could not load Calliqo.Api. Read-only inspection confirms API
assembly/deps/runtimeconfig files exist and SDK selects 10.0.405. Windows Code
Integrity events 3077/3033 at 16:49:56 local time explicitly block dotnet.exe from
loading the workspace's bin/Debug/net10.0/Calliqo.Api.dll. Policy ID is
0283ac0f-fff1-49ae-ada1-8a933130cad6, matching the previous application-control
incident. This establishes an actual load block; no missing project reference
was found. Current organization model/mappings are present but no new migration
is generated. No application source or security-policy changes made by Codex.
Owner guidance: keep protection enabled, first retry DbContext discovery with
--no-build against the existing output. If the same block persists, save work
and restart Windows (prior incident recovered after restart; no guarantee/cause
claim), then retry discovery before scaffolding the migration. Check fresh events
if still blocked. Migration/application and baseline test verification remain pending.
Codex's sandbox profile lacks restored dotnet-ef, so it did not independently
reproduce the owner's EF command or install/restore a tool. CLI first-run output
was sandbox-owned; no owner security-setting changes were performed.
## Organization migration scaffold recovered (2026-12-12)
Owner reports DbContext discovery and migration scaffold commands succeeded after
restarting Windows. Do not claim restart explains the policy block or guarantees
future builds. No security-policy changes were requested/performed by Codex.
Read-only review confirms 20261212215619_AddOrganizationsAndTeams creates only the
organizations schema/four expected tables, membership/alternate keys, role checks,
indexes and restrictive identity/organization/composite team foreign keys. Down
drops only these four tables in valid dependency order. Existing tables are untouched.
Scaffold/designer/snapshot and five domain files are present. git diff --check
passed with line-ending warnings only. Development database application and the
69-test baseline rerun remain pending. Next: start PostgreSQL and run normal
(non --no-build) EF database update so the newly generated migration is compiled,
then dotnet test. Hold commit until creation/listing API behavior is covered.
## Organization schema baseline / API walkthrough (2026-12-12)
Owner reports 69 baseline tests pass after migration guidance. This report alone
is not an independent inspection of development migration history. Organization
schema source/migration are present; new creation/permission behavior is not yet
covered by that baseline. Next owner code walkthrough adds FluentValidation 12.2.0
(core package; NuGet verified), request/response contracts, scoped onboarding service,
GET /api/v1/auth/csrf, POST /api/v1/organizations, GET /api/v1/teams and GET
/api/v1/teams/{teamId}. Creation requires a verified coach and CSRF, assigns both
owner memberships server-side, and saves all four records in one EF SaveChanges
transaction. Listing/detail query current explicit team/organization memberships;
unauthorized team IDs return 404. Names are trimmed with raw input length 1..120.
Manual JSON/FluentValidation handling plans field-specific Problem Details/traceId.
API source edits are provided in chat; no implementation/new result claimed yet.
Focused ownership/isolation/CSRF/invalid-input tests follow as the next walkthrough
part before UI or publication. Existing 69 tests remain the initial regression
baseline. Keep AUTH-002 open; AUTH-003 full cross-team operation coverage remains.
## Organization API source / endpoint-test walkthrough (2026-12-12)
Owner reports preceding API regression steps succeeded. Read-only inspection
confirms contracts, FluentValidation rules, onboarding operation, four routes,
DI and Program registration are present. No independent build/test/audit rerun.
New endpoint behavior still requires focused tests. Owner walkthrough now adds
OrganizationApiTests using framework-issued cookies, real disposable PostgreSQL
and session-version claims. Nineteen planned cases cover anonymous requests,
verified-email creation, CSRF missing/invalid/cross-browser tokens, server-owned
memberships despite forged IDs/roles, trim/persist/detail behavior, two-coach list/
detail isolation, membership removal, six invalid field cases and two malformed/
wrong-type JSON cases with Problem Details/traceId and no partial records.
Expected suite after edits: 88 backend cases. No new result claimed. No additional
migration/package required for these tests. UI wiring and full AUTH-003 operation/
constraint coverage remain pending. Hold publication until these API tests pass.
## Organization/team backend checkpoint: owner-reported tests pass (2026-12-12)
Owner reports new tests pass. Inspected source inventory is 88 backend cases,
including 19 organization API cases. Codex inspected files and diffs but did not
rerun the suite or receive raw test output. Prior owner report covered initial API
build/regression/audit commands. Current git diff --check passes with line-ending
warnings only. Organization/team schema, migration, four routes, FluentValidation
12.2.0 and endpoint tests are present locally and uncommitted.
Coverage includes verified-email/CSRF creation, server-owned organization/team
memberships despite forged IDs/roles, trimmed stored names, real saved-team detail,
two-user list/detail isolation, immediate team-membership removal, six invalid-name
cases and malformed/wrong-type JSON with field errors/traceId/no partial records.
Creation uses one relational SaveChanges transaction; this suite does not inject a
mid-save database failure. Full AUTH-003 write/relationship/role coverage remains.
Next: owner stages/reviews the 23 changed/new files, commits/pushes AUTH-002 (#10)
backend checkpoint and verifies CI. Then continue the already-approved React
onboarding workflow: sign-in/session UI, create form, authorized team list/dashboard,
HTTPS/proxy integration and needed required-stack frontend libraries.
No live React onboarding or production readiness claimed. Local database migration
history was not independently inspected. Keep AUTH-002 open; no external issue/
Project mutation authorized/performed. Source and Git remain owner-controlled.