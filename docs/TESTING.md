# Testing

## Current status
AUTH-002 server-side session checkpoint (2026-12-06): current inventory is twenty-six
backend cases; owner reports the suite passed after preserving the OIDC issuer claim.
Coverage includes the prior API/persistence/auth/CSRF checks, ten focused PostgreSQL
ticket-store cases, copied-cookie rejection after logout, and a claim-mapping regression.
Owner screenshot confirms real authenticated/verified-email JSON and reports logout
success. Codex inspected source; no independent full-suite rerun is claimed.

An earlier outage test incorrectly expected NpgsqlException directly; the provider
wraps transient failures in InvalidOperationException. Its corrected assertion verifies
the inner NpgsqlException. Fabricated principals also masked default OIDC iss deletion;
claim-mapping regression coverage now preserves the validated issuer through cleanup.

Published logout checkpoint 6420a1b passed both jobs in CI run 46020088001.
Session-store checkpoint ee88df4 passed both jobs in run 47649947124, including SDK
setup, backend build and test steps, verified by remote API. Local twenty-six-case
pass is owner-reported; remote logs were not separately inspected for case counts.
Production key lifecycle, cleanup, account-wide revocation, team authorization and
real-write validation remain pending. Frontend source is unchanged.
The setup walkthroughs below are historical reference. Do not regenerate working
tests from them. UnitTest1.cs currently contains the valid WeatherForecastTests class.
## Frontend baseline — owner walkthrough
Objective: establish Vitest, DOM rendering, and user interaction assertions
using the existing starter counter. This temporary scaffold test verifies
the harness; replace it when application behavior replaces the starter.
Prerequisites: Node 26.13.0, npm 11.20.0, existing working React/Vite scaffold.

### Install dependencies and add scripts
Run from client/. These commands modify client/package.json and its lockfile.
Versions were checked against registry peer/engine metadata on 2026-11-01:
Vitest supports Vite 8/Node 26; React Testing Library supports React 19.
The explicit DOM dependency satisfies the React Testing Library peer.

```powershell
npm install --save-dev --save-exact vitest@5.0.5 jsdom@30.1.3 @testing-library/react@16.3.3 @testing-library/dom@10.4.2 @testing-library/jest-dom@7.0.1 @testing-library/user-event@14.6.8
npm pkg set 'scripts.test=vitest run' 'scripts.test:watch=vitest'
```

Vitest is the runner. jsdom supplies browser-like DOM APIs rather than a real
browser. React Testing Library renders/query components, user-event models
interactions, and jest-dom adds readable assertions. Versions are pinned at
installation; new dependency audits and actual test results remain necessary.

### Replace client/vite.config.ts
Language: TypeScript. Uses the installed Vitest and React plugin. Vitest's
defineConfig extends Vite configuration with typed test settings.

```typescript
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vitest/config'

export default defineConfig({
  plugins: [react()],
  test: {
    environment: 'jsdom',
    setupFiles: ['./src/test/setup.ts'],
  },
})
```

### Create client/src/test/setup.ts
Language: TypeScript. Registers DOM matchers and cleans rendered components
after each test. Uses explicit Vitest imports instead of test globals.

```typescript
import '@testing-library/jest-dom/vitest'
import { cleanup } from '@testing-library/react'
import { afterEach } from 'vitest'

afterEach(() => {
  cleanup()
})
```

### Create client/src/App.test.tsx
Language: TypeScript/TSX. Depends on the existing App component and installed
test libraries. Queries the button by accessible role/name, clicks it, and
checks the visible outcome without inspecting component internals.

```tsx
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import App from './App'

describe('App', () => {
  it('increments the displayed count when the button is clicked', async () => {
    const user = userEvent.setup()
    render(<App />)

    const button = screen.getByRole('button', { name: /count is 0/i })
    await user.click(button)

    expect(
      screen.getByRole('button', { name: /count is 1/i }),
    ).toBeInTheDocument()
  })
})
```

### Verify
Run from client/ after edits:

```powershell
npm run test
npm run build
npm run lint
npm audit
```

Expected: one discovered passing test, successful production build/lint,
and no unreviewed dependency findings. npm run test exits after one run;
npm run test:watch reruns affected tests until stopped with Ctrl+C.
If a test cannot find the initial button, inspect the accessible name in App.
If document is undefined, verify the jsdom test environment. If test matchers
are missing, verify setupFiles and the jest-dom/vitest import.
Report package conflicts or newly introduced audit findings before force-fixing.

Acceptance: the user interaction test passes and existing build/lint remain
healthy. This does not verify physical browser layout, touch, team isolation,
or API behavior. Those need appropriate future tests. No coverage threshold
or placeholder assertions are introduced for this baseline.

## Git and handoff
Keep test code with its configuration and lockfile changes when the owner
reviews the TECH-001 checkpoint. Reference issue #5 in commits; do not close
it until backend baseline testing and all acceptance criteria are complete.
Codex updates this document with verified results; the owner stages, commits,
and pushes. Second-computer verification remains pending under FND-003.

## Official references
- https://vitest.dev/guide/
- https://vitest.dev/guide/environment.html
- https://testing-library.com/docs/react-testing-library/setup/

## Backend baseline — owner walkthrough
Status: implemented by the owner. One backend integration test passed;
solution build and transitive NuGet audit passed per owner-provided output.
The class is WeatherForecastTests but still resides in UnitTest1.cs; rename
the file to WeatherForecastTests.cs only as optional future cleanup.
Use xUnit and WebApplicationFactory to test the real request pipeline and
JSON serialization in memory. No running API process, database, Docker, or
browser is required. Replace this temporary forecast test when the starter
endpoint is replaced by application behavior.

Run from the repository root. These commands modify the test project and solution:

```powershell
dotnet new xunit --name Calliqo.IntegrationTests --output tests/Calliqo.IntegrationTests --framework net10.0
dotnet add tests/Calliqo.IntegrationTests/Calliqo.IntegrationTests.csproj reference server/Calliqo.Api/Calliqo.Api.csproj
dotnet add tests/Calliqo.IntegrationTests/Calliqo.IntegrationTests.csproj package Microsoft.AspNetCore.Mvc.Testing --version 10.0.13
dotnet sln Calliqo.slnx add tests/Calliqo.IntegrationTests/Calliqo.IntegrationTests.csproj
```

The template supplies xUnit runner packages. Mvc.Testing supplies the
in-memory host; 10.0.13 is a stable .NET 10 servicing version. Audit the
resulting dependencies rather than assuming they are clean.

Append this C# declaration at the very end of server/Calliqo.Api/Program.cs,
after the WeatherForecast record (do not replace the file):

```csharp
public partial class Program { }
```

This exposes the generated entry-point type to the test project without
changing endpoint behavior.

Rename tests/Calliqo.IntegrationTests/UnitTest1.cs to WeatherForecastTests.cs
and replace its complete C# contents with:

```csharp
using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace Calliqo.IntegrationTests;

public class WeatherForecastTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public WeatherForecastTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task GetWeatherForecast_ReturnsSuccessfulJsonArray()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });
        using var response = await client.GetAsync("/weatherforecast");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(JsonValueKind.Array, document.RootElement.ValueKind);
        Assert.NotEmpty(document.RootElement.EnumerateArray());

        foreach (var forecast in document.RootElement.EnumerateArray())
        {
            Assert.Equal(JsonValueKind.String, forecast.GetProperty("date").ValueKind);
            Assert.Equal(JsonValueKind.Number, forecast.GetProperty("temperatureC").ValueKind);
        }
    }
}
```

HTTPS is a logical in-memory request scheme here, avoiding redirect warnings;
it creates no real TLS listener and checks no certificate. The test checks
status, media type, JSON shape, and basic field types without asserting
random temperatures or dates. Remove the template's empty placeholder test.

Verify from repository root:

```powershell
dotnet test Calliqo.slnx
dotnet build Calliqo.slnx
dotnet list Calliqo.slnx package --include-transitive --vulnerable
```

Expected: one discovered passing backend test, successful build, and no
unreviewed audit findings. If Program is inaccessible, check the public
partial declaration was saved at the end of Program.cs. Share restore,
runtime, discovery, or test errors before proceeding. Backend checks have
now passed per owner-provided results. TECH-001 remains open until all
criteria and the owner-created code/documentation commit are verified.
Add a unit-test project when isolated business logic exists; avoid empty tests.

Reference: https://learn.microsoft.com/en-us/aspnet/core/test/integration-tests?view=aspnetcore-10.0

## Latest published verification — 2026-11-06
OBS-001 checkpoint faddf7d passed both jobs in CI run 41898883349: one frontend
test and six backend tests, zero failed/skipped, zero backend warnings/errors.
Earlier pending-OBS-CI notes above are historical. Runtime telemetry manual
checks remain owner-reported rather than independently executed by Codex.

## Planned AUTH-002 ticket-store tests (2026-11-29)
Owner walkthrough creates TicketStoreDatabaseFixture.cs and PostgresTicketStoreTests.cs. Tests use PostgreSQL 18.6, a per-test manual clock and ephemeral encryption keys. Ten new cases target recovery/revocation/expiry/renewal/identity/encryption/database failure/invalid expiry; twenty-four total backend cases are expected after these edits. No new result is claimed. This test-only ephemeral key setup must not become the production key configuration; cloud key persistence/protection/sharing remains a hosting/IaC requirement. Store activation and copied-cookie HTTP replay tests follow.

## Session-store activation checkpoint (2026-12-06)
Owner reports twenty-four tests pass after asserting the EF/Npgsql transient-failure wrapper and inner provider exception. Pending walkthrough updates LogoutTests to use disposable PostgreSQL and cookie SignInAsync, then adds an HTTP copied-cookie replay-after-logout case. Expected total twenty-five; no new result claimed. Other anonymous endpoint tests retain their fake database setting because they do not retrieve authenticated tickets. No production login backdoor or raw cookie values are exposed by test helpers.

## Expired-session cleanup verification (2026-12-06)
Owner reports 31 backend cases passing after adding five cleanup cases. Coverage
includes physical deletion at expiration, active-session preservation, bounded
batches and invalid batch sizes. Read-only inspection confirms the test additions
and explicit cleanup-worker removal from the API test host. Codex did not rerun
the suite. Owner subsequently confirmed the scheduled cleanup success log appeared
during the API runtime check. Codex did not independently observe it; worker failure/
retry behavior has not been manually verified. Published eba217d; CI 47708029347 passed both backend/frontend jobs, verified by remote API.
## Internal-user schema verification (2026-12-06)
Owner reports all 35 backend tests pass after adding four identity.users cases.
Codex inspected schema tests and migration but did not rerun them. Development
migration application is separate from disposable-container migration coverage.
Next callback/database tests are planned for repeated/concurrent sign-in, same-email
identity separation, replacement of upstream internal-ID claims, disabled sign-in
and missing issuer/subject. Expected future total: 42; no such result claimed yet.
## User provisioning tests (2026-12-08)
Owner reports all 42 backend cases pass after restoring CalliqoClaimTypes and
correcting UserId capitalization. Codex inspected wiring but did not rerun tests.
Owner subsequently verified a real Auth0 sign-in and the same internal userId after logout/re-login. Browser verification is owner-reported; Codex did not independently observe it. Published eea0f23; CI run 48087078843 passed both frontend/backend jobs, verified by remote API.
## Existing-session validation checkpoint (2026-12-08)
Owner reports all prescribed automated/manual checks work. Source inventory totals
52 backend cases, including ten new HTTP cases. Codex inspected the validator,
registration and test changes but did not rerun tests or receive raw output.
Owner confirmation covers local disable/session 401, sign-in 403 and re-enable/
fresh-login recovery. Test source covers copied-cookie rejection after the rejected
session has been removed, even after re-enable. Published 359fed5; CI 48093739493 passed frontend/backend jobs, verified by remote API.
## Account-wide revocation tests/migration checkpoint (2026-12-12)
Owner reports tests pass and migrations are finished. Ten added cases are present,
bringing the source inventory to 62; no raw output supplied or independent rerun.
Migration review confirms only the default-zero bigint session_version column is
added. Owner confirmed the two-browser check already passed: both old sessions return 401 and a fresh sign-in succeeds with the original userId. Codex did not independently observe it. Published 76566a9; CI 49002292547 passed frontend/backend jobs, verified by remote API.
## Self-service logout-all tests (2026-12-12)
Owner reports all 69 backend tests pass. Seven added HTTP cases cover anonymous
GET/POST, confirmation without mutation, invalid/missing/cross-browser CSRF and
successful caller-only revocation including copied cookies and forged targets.
Codex inspected endpoint/test source but did not rerun the suite. Owner confirmed the new real-browser button completes logout, the second session returns 401, and fresh login succeeds with the same userId. Published fba0b9; CI 49028048637 passed frontend/backend jobs, verified by remote API.
Earlier SQL-based two-browser revocation check is already owner-verified.
## Organization API test walkthrough (2026-12-12)
Owner reports initial API regression steps succeeded. OrganizationApiTests is
provided in chat as a complete new file with 19 cases (88 total expected).
Disposable PostgreSQL applies all migrations; test-only framework cookie issuance
includes internal user ID, session version and verified-email status. Tests cover
creation/ownership, no partial records on invalid requests, CSRF, real request
validation and two-user team reads/removal. No new suite result claimed yet.
These tests do not by themselves finish all AUTH-003 cross-team operation coverage.
## Organization API test result (2026-12-12)
Owner reports tests pass after adding OrganizationApiTests; source inventory totals
88 backend cases. Codex inspected the 19 added cases without rerunning or receiving
raw output. Verified behavior by owner report includes creation/ownership/validation/
CSRF and two-coach team read isolation/removal. These do not complete AUTH-003's
full writes/relationships/role matrix or live React onboarding. Published fb4d8fe; CI 49033874772 passed frontend/backend jobs, verified by remote API.
## Frontend HTTPS connection (2026-12-13)
Owner reports automated tests passed and confirms the HTTPS5173 browser flow:
root -> Auth0 sign-in -> frontend root -> authenticated session JSON; CSRF logout
-> frontend root -> session 401. Codex inspected redirect/proxy source but did not
rerun tests or observe the browser. New React onboarding UI/tests remain pending.
## Dependency fix verification (2026-12-13)
Owner output: minimatch 11.0.10; cross-spawn 7.1.2; full npm audit zero findings;
frontend build/lint and one starter test pass. Eight new session/team screen cases
are proposed in chat and are not implemented/verified yet. No backend rerun needed
for these frontend dependency changes. Codex did not independently rerun commands.
## React workspace and creation follow-up (2026-12-13)
Inspected eight session/list/detail RTL cases; owner reports the screen walkthrough
works and full audit is still zero. No independent rerun or fresh raw output.
Eight proposed form/CSRF/error/retry/duplicate-submit cases follow in chat. Expected
sixteen frontend cases is not a verified result. Live creation and persistence
checks remain pending; backend authorization is covered separately, not established
by mocked frontend HTTP tests.
## React onboarding owner-verified checkpoint (2026-12-13)
Owner reports clean build/lint/frontend tests/audit after the event-handler refs
correction, and successful real browser organization creation. Source inventory is
16 cases: eight workspace and eight creation cases. Earlier expected/pending notes
are historical. Codex reviewed source and ran git diff --check (passed), but did
not rerun tests/audit or observe browser/database contents. No new backend rerun
was necessary for this frontend change. New CI verification follows owner commit
and push; no published result or full AUTH-002/AUTH-003 acceptance is claimed.
## React onboarding CI (2026-12-13)
Published commit 218cdf795f233b1a236370eada1138d4b99daa07 passed workflow 49122824549;
Frontend checks and Backend checks both succeeded, verified by GitHub API read-back.
https://github.com/Ravynnox/Calliqo/actions/runs/49122824549.
No new local rerun or independent browser observation. Test counts were not read
from this run's logs. Prior owner-reported clean local checks/live creation stand.
## Planned AUTH-002 role/entitlement matrix (2026-12-13)
Current source inventory: 88 backend cases. Next owner test-only walkthrough adds
seven PostgreSQL API cases: four authorized membership/role/email combinations,
and three organization-only roles plus provider Owner claim denial combinations.
No runtime result or new test implementation claimed. Expected total: 95.
See TEAM_ACCESS.md. Frontend checks need no repeat for this backend-test-only step.
## AUTH-002 final role/entitlement tests verified (2026-12-13)
Codex reran the backend suite outside the sandbox with approved Docker/logging
access: 95 passed, zero failed/skipped, 14 seconds test duration, exit 0. Both
projects compiled with --no-restore. First sandbox attempt failed from denied
Docker pipe/Event Log access and is superseded by this successful verification.
Seven new cases are present. Frontend unchanged; no repeat frontend checks needed.
Publication and new CI remain pending. Full AUTH-003 coverage is not claimed.
## Final AUTH-002 CI verified (2026-12-13)
Commit 527d974572764182ec1d8cead3228319306a4352 is published on main. Workflow
49124287415 passed Frontend checks and Backend checks (API read-back verified).
https://github.com/Ravynnox/Calliqo/actions/runs/49124287415.
This supplements the independently passing 95-backend run and prior React checks;
no independent browser observation or new local rerun. Acceptance docs are committed
in 527d974. Remote issue/Project wrap-up awaits explicit authorization.
## AUTH-003 first checkpoint planned (2026-12-13)
Verified baseline 95 backend cases. Three new current-API cases are supplied in
chat for multi-team selection/sibling denial, selective revocation and foreign-ID
creation without changing other teams. Expected total 98 is pending implementation
and execution. Database relationship/restrictive-delete cases follow. No frontend
change or rerun needed. Owner confirmed future real update/delete tests remain required before AUTH-003 closure.
## AUTH-003 API checkpoint result and constraint plan (2026-12-13)
Owner reports 98 backend cases pass; three API cases inspected. Codex did not rerun.
Six proposed OrganizationBoundaryTests cases follow in chat, reusing Testcontainers
and migrated schema with fresh contexts and real PostgreSQL errors. Expected total
104 is pending implementation/run. Current checkpoint remains uncommitted. Original
future update/delete authorization acceptance remains open per owner instruction.
## Boundary test SQLSTATE expectation correction (2026-12-13)
Owner output: 102 passed/two failed out of104. Parent RESTRICT deletes returned
23001, while the original helper expected23503. Use explicit RestrictViolation for
that theory and retain ForeignKeyViolation for invalid insert/update cases. Exact
constraint-name/state checks remain. Corrected rerun pending; no passing104 result
claimed and no production issue established by these assertion failures.
## AUTH-003 partial checkpoint owner-reported passing (2026-12-13)
Owner reports104 tests pass after the RESTRICT SQLSTATE correction. Source inventory
confirmed104 and exact23503/23001 expectations, constraint names and state reloads
were inspected. Codex did not rerun this suite. Three API/six database cases are
ready for owner publication with accumulated docs; no production changes. Keep
future real HTTP update/delete authorization coverage open. CI remains pending.
## AUTH-003 partial checkpoint CI success (2026-12-13)
Commit cc0886f7265860ac9b767b6bf53e1f70ae2d38a6 is published on main. Workflow
49127964349 completed successfully; Frontend checks and Backend checks both
succeeded, independently read-back verified through the GitHub connector.
https://github.com/Ravynnox/Calliqo/actions/runs/49127964349.
No new local104-case rerun or job-log count extraction. Owner's passing report and
inspected104-case inventory remain the count evidence. Issue#11 remains open for
future real update/delete authorization coverage; this is partial completion.
## Team-name editing checkpoint (reviewed 2026-12-19)
Backend implementation adds19 API cases to the104 published baseline: one anonymous
PUT row plus18 cases in OrganizationApiTests.TeamSettings.cs. Source inventory123;
owner reports suite passes. Codex did not rerun the backend suite. Tests cover owner
trimmed saved rename/extra-field protection, current Coach/Viewer denial despite
provider Owner claim, foreign/missing teams, organization-only roles, absent/invalid/
foreign CSRF, invalid names/JSON/content type, removed membership and persisted
state unchanged on rejected writes.
React has15 new cases (31 total): saved trimmed rename/list consistency; two
non-owner roles; blank input; server field error; fresh CSRF on deliberate retry;
PUT403/404; GET404; two401 stages; pending/network failure; dirty refetch preservation;
cancel; invalid ID. Codex executed npm.cmd run build, npm.cmd run lint and npm.cmd
run test in client on2026-12-19. All succeeded: three test files,31 cases, no failures.
Owner previously reported the real browser checks work; no independent browser
observation. No dependency changes or new audit result.
Git diff --check still flags spaces on otherwise blank source lines:
OrganizationContracts.cs:17 and Program.cs:44. Owner cleanup is pending. No need
to rerun functional suites solely for that whitespace cleanup. Owner publication
and CI remain pending; actual deletion authorization keeps AUTH-003 open.

## Team-name checkpoint published CI (2026-12-19)
Commit66eb910c0c3a56f306a3884d79b5dbea7fd1a503 is on live main. Workflow50477993378
completed successfully for this SHA with both Backend checks and Frontend checks
successful, verified by connector read-back. No CI job-log case-count extraction or
new local rerun. Prior independent frontend31 passing and owner-reported backend123
passing/browser results stand. git show --check HEAD still finds the two documented
blank-line spaces; cosmetic cleanup can join next meaningful change.

## Planned team-deletion checks (2026-12-19)
Published backend123 baseline. New partial OrganizationApiTests.TeamDeletion.cs
provides15 cases plus one anonymous DELETE InlineData in existing file: expected139
backend cases, not executed. Success covers multiple target memberships, sibling/
foreign retention, repeat404 and preserved organization/memberships/session. Denials
cover Coach/Viewer, foreign/missing IDs, three organization-only roles, missing/
invalid/foreign CSRF and removed membership with unchanged persisted state. Last-team
unverified Owner is permitted while organization remains. Two fault-injection cases
stop parent deletion after real child deletion, verifying PostgreSQL transaction
rollback and FK-conflict mapping/unexpected-error propagation. These injections do
not prove actual concurrent races or future football FK behavior. Frontend deletion
and its tests follow backend verification. No new suite run by Codex.

## Deletion suite execution blocked (2026-12-19)
Owner run --no-build failed before test discovery with0x800711C7 loading
Calliqo.IntegrationTests.dll; total0 tests ran. This is not a failing assertion or
missing-test-package diagnosis. CodeIntegrity3077/3033 confirm enforcement by the
same policy recorded in prior incidents. Backend139 remains unverified. Preserve
Smart App Control; owner restart then Docker/build/test is the next diagnostic step
(previous restart recovery is not a guarantee). No Codex suite rerun/source change.

## Deletion backend passing; frontend checks planned (2026-12-19)
Owner reports139 backend cases pass; inspected inventory139. Prior load failure is
followed by a passing owner run; cause not inferred. Codex did not rerun backend.
Git diff --check now passes. React walkthrough adds15 cases to31 baseline: expected46,
not an executed result. Cover owner exact confirmation/204 and cache/list retention;
two non-owner roles; cancel;400 CSRF deliberate retry with fresh token; two401 stages;
PUT-independent DELETE403/404; inaccessible team GET;409 refresh/reconfirmation;
pending duplicate/network ambiguity; late completion preserving other-team route;
invalid ID; unexpected200 requiring recheck. Empty204 mock must use null body.
Shared request-helper refactor requires all existing frontend tests to pass too.
Browser cancellation/deletion/reload/other-team/old-URL checks remain pending, using
an expendable team only. No new local frontend checks performed by Codex.

## Browser login database availability failure (2026-12-19)
Owner login callback500 is traced to Npgsql refused connection127.0.0.1:5432 during
user provisioning. Read-only Compose inspection confirms development postgres is
Exited255; cause unknown. Separate temporary Testcontainers DBs explain why139
integration tests can pass independently. Owner Compose startup/readiness/fresh
sign-in retry remains. Codex ran frontend build after deletion UI additions: pass.
No new frontend lint/test run or successful deletion browser observation claimed.

## AUTH-003 deletion verification ready for publication (2026-12-19)
Codex ran frontend lint and tests: passed; four files/46 cases. Earlier independent
frontend build after these additions passed. No new backend rerun: owner reports139
passing and source inventory matches. New deletion tests cover exact confirmation,
204/no JSON, scope/cache preservation, roles/direct routes/cancel, CSRF recovery,
401 stages,403/404/409, pending/network uncertainty, invalid ID, unexpected200 and
completion after navigation. Owner reports browser working; no independent browser
observation. git diff --check passes. Readiness probe could not reach API7253 during
review, so live-service readiness remains independently unverified. Publication and
new CI remain before completion. No extra audit/dependency changes or reruns.
