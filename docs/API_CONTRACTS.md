# API Contracts — TECH-003

> Review 2026-11-02: TECH-003 is complete in published a77b651 with successful CI. Error handling, /api/v1 routing, and OpenAPI test are implemented. Earlier checkpoint failure/pending notes below are historical. Weather validation is cancelled; real validation belongs to AUTH-002. OBS-001 is complete in faddf7d. AUTH-002 current additions are described below.


## AUTH-002 initial authentication endpoints (local checkpoint)
- GET /auth/login: anonymous navigation initiates backend OIDC Code + PKCE;
  fixed post-sign-in destination /api/v1/auth/session; excluded from OpenAPI.
- GET /api/v1/auth/session: requires Calliqo cookie; returns 200 JSON with
  authenticated true and emailVerified boolean. Anonymous access returns 401
  Problem Details with traceId and no login redirect. Response has no provider tokens.
- /signin-oidc is handled by the OIDC middleware, not a business API endpoint.
- Tests cover anonymous session and PKCE challenge; owner reports actual Auth0
  signup/sign-in/email verification succeeded. Cookie sessions now reference
  PostgreSQL-protected tickets; removed/expired records reject subsequent access.
  Team access and account-wide revocation remain pending. No production-readiness claim.

## AUTH-002 logout endpoints (local checkpoint)
- GET /auth/logout requires authentication and returns a non-cached confirmation
  form with an antiforgery token. It does not end the session.
- POST /auth/logout requires authentication and explicit antiforgery validation;
  missing/invalid/mismatched tokens return 400 Problem Details without signing out.
  Valid submission deletes the browser session cookie and redirects to Auth0 OIDC
  logout, supplying client_id and the sid logout hint when available.
- /signout-callback-oidc is handled by OIDC middleware; its fixed destination is
  GET /auth/logged-out, an anonymous non-cached completion message.
- Logout routes are excluded from OpenAPI. Owner reports fourteen tests and real
  provider/browser logout checks passed. The local session-store checkpoint adds
  copied-cookie rejection after logout, with owner-reported passing tests; account-wide
  revocation and production key lifecycle remain pending.
## Status
Error responses and versioned routing/OpenAPI checkpoints passed per owner.
The owner confirmed tests pass after correcting both forecast caller URLs.
Weather-validation exercise is cancelled; API_VALIDATION.md records its disposition.
Validation demonstration is transferred to AUTH-002 (#10), on a real endpoint.
Historical TECH-003 baseline (published 05e1abd/a77b651; CI subsequently passed). Baseline endpoint paths:
/api/v1/weatherforecast, /health/live, /health/ready, and Development
/openapi/v1.json. No API source or test changes were applied by Codex.
## Proposed conventions
- Business REST endpoints use /api/v1. A literal route group is sufficient
  initially; add a versioning package only when requirements justify it.
- Health endpoints stay outside the business API prefix.
- Return explicit request/response DTOs rather than persistence entities.
- JSON uses camelCase; timestamps are UTC and IDs are opaque values.
- Success responses use meaningful HTTP status codes and DTOs without a
  mandatory universal envelope. Errors use Problem Details.
- Validation failures use 400 with field-specific errors; unknown resources
  use 404, authenticated permission failures 403, missing authentication 401,
  conflicting writes 409, and unexpected failures 500. Team visibility rules
  are refined and tested in AUTH tasks; conventions do not implement security.
- Paginated list contracts will define defaults, upper bounds, stable sorting,
  and filters when actual list endpoints are added. Do not invent unused APIs.
- Describe status codes, validation, and payloads in OpenAPI and test them.

## Error response contract
Use ASP.NET Core's built-in Problem Details services, plus a traceId extension
for correlating requests with logs. Errors use application/problem+json when
the client accepts JSON. Avoid returning exception messages, stack traces,
secrets, or SQL details. Expected error fields are type, title, status, and
traceId; detail/instance and validation errors are present when appropriate.
No blanket conversion of all exceptions into client-validation failures.

## Checkpoint 1 — owner edits to Program.cs
Destination: server/Calliqo.Api/Program.cs. Language: C#. Built into ASP.NET
Core; no additional NuGet dependency is needed.
After AddOpenApi and before builder.Build, add:

```csharp
builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = context =>
    {
        context.ProblemDetails.Extensions["traceId"] =
            context.HttpContext.TraceIdentifier;
    };
});
```

Immediately after var app = builder.Build(), add:

```csharp
app.UseExceptionHandler();
app.UseStatusCodePages();
```

Exception handling has access to the registered Problem Details service.
Status-code pages fill otherwise empty error responses, including unmatched
routes. Existing health responses already have a body and remain unchanged.
The API routes are not being renamed during this first checkpoint.

## Create tests/Calliqo.IntegrationTests/ApiErrorTests.cs
Language: C#. Uses the existing xUnit/Mvc.Testing dependencies. This test
verifies the HTTP error contract for an unknown route, not framework internals.

```csharp
using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace Calliqo.IntegrationTests;

public sealed class ApiErrorTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public ApiErrorTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task UnknownRoute_ReturnsProblemDetailsWithTraceId()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });
        client.DefaultRequestHeaders.Accept.ParseAdd("application/json");

        using var response = await client.GetAsync("/api/v1/does-not-exist");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(404, document.RootElement.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(
            document.RootElement.GetProperty("traceId").GetString()));
    }
}
```

## Verify checkpoint 1
With Docker Desktop running for the existing persistence test, run from
repository root:

```powershell
dotnet build Calliqo.slnx
dotnet test Calliqo.slnx
```

Expected: warning-free build and three passing backend tests. No packages
changed, so another audit is not needed solely for these source edits.
If JSON is missing, check services and middleware placement and saved files.
The unknown-route test does not prove a real versioned business endpoint
exists, nor does it exercise an unexpected 500 failure. Record that limit.
Do not add a public throw endpoint just to exercise exception handling.

## Remaining TECH-003 checkpoints
1. Move the starter contract into /api/v1 and document OpenAPI output.
2. Weather-validation exercise cancelled on 2026-11-02; demonstrate request
   validation on the first real sign-in/team endpoint under AUTH-002 (#10).
3. Add CI through owner-created .github/workflows configuration: frontend
   npm ci/test/build/lint and .NET restore/build/test using pinned tool inputs.
   Linux runner must support Docker for isolated Testcontainers tests.
4. Verify CI run results and API documentation. CI needs no development
   .env, User Secrets, or production credentials for the isolated tests.
5. Owner reviews/commits/pushes code and docs with #7; close only when all
   acceptance criteria and remote checks are verified.

Current status: both foundation checkpoints passed per owner. Weather-validation
work is cancelled; real validation is tracked under AUTH-002. CI is pending.
No workflow, API/test source, packages, Git commits, or branches were changed by Codex.

Reference: https://learn.microsoft.com/en-us/aspnet/core/fundamentals/error-handling?view=aspnetcore-10.0

## Checkpoint 2 — versioned route and OpenAPI contract
Status: owner implemented this checkpoint. Supplied 2026-11-02 output shows
a successful build and four tests: three passed, one failed. UnitTest1.cs
requests /api/v1/weatherforecas (missing final t), producing 404; the HTTP
sample has the same typo. Correct both to /api/v1/weatherforecast and rerun
the tests. The OpenAPI contract test passed. No new package
is needed. Introduce one literal version prefix, sufficient for the initial
API; simultaneous version negotiation/provider selection is not required yet.

### Program.cs
Immediately before the existing weatherforecast MapGet in
server/Calliqo.Api/Program.cs, insert this complete C# declaration:

```csharp
var api = app.MapGroup("/api/v1")
    .WithGroupName("v1");
```

Change that handler's receiver from app.MapGet to api.MapGet, retaining its
relative /weatherforecast path and body. Change its WithName value from
GetWeatherForecast to GetWeatherForecastV1. Keep operational health mappings
on app, outside this business API group. WithGroupName associates the route
with the existing default v1 OpenAPI document.

### Update existing callers
In tests/Calliqo.IntegrationTests/UnitTest1.cs, change the forecast GetAsync
path to /api/v1/weatherforecast. In server/Calliqo.Api/Calliqo.Api.http,
update the sample GET path to /api/v1/weatherforecast as well.
The browser sample URL becomes http://localhost:5033/api/v1/weatherforecast.
The development document remains /openapi/v1.json.

### Create tests/Calliqo.IntegrationTests/OpenApiTests.cs
Language: C#. Uses existing xUnit, Mvc.Testing, and framework JSON APIs.
The test explicitly chooses Development because OpenAPI is exposed only there.

```csharp
using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace Calliqo.IntegrationTests;

public sealed class OpenApiTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public OpenApiTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Document_DescribesVersionedForecastEndpoint()
    {
        using var application = _factory.WithWebHostBuilder(builder =>
            builder.UseEnvironment("Development"));
        using var client = application.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });

        using var response = await client.GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var paths = document.RootElement.GetProperty("paths");
        Assert.True(paths.TryGetProperty("/api/v1/weatherforecast", out var endpoint));
        var operation = endpoint.GetProperty("get");
        Assert.Equal("GetWeatherForecastV1", operation.GetProperty("operationId").GetString());
        Assert.False(paths.TryGetProperty("/weatherforecast", out _));
    }
}
```

### Verify from repository root
With Docker Desktop running for the existing persistence test:

```powershell
dotnet build Calliqo.slnx
dotnet test Calliqo.slnx
```

Expected: warning-free build and four passing backend tests. Forecast tests
now verify the versioned endpoint; the new test verifies it is advertised in
OpenAPI with the expected operation ID and without the old unversioned path.
Request-validation demonstration is deferred to AUTH-002 (#10) on a real endpoint.
No application, test, HTTP example, or configuration file has been changed by Codex.

References:
- https://learn.microsoft.com/en-us/aspnet/core/fundamentals/minimal-apis/route-handlers?view=aspnetcore-10.0
- https://learn.microsoft.com/en-us/aspnet/core/fundamentals/openapi/include-metadata?view=aspnetcore-10.0

## Latest checkpoint update — 2026-11-02
Owner reports all four existing tests pass after caller URL corrections. Earlier
failure notes are historical. The weather-validation exercise is cancelled;
[disposition](API_VALIDATION.md) replaces its walkthrough. Real validation and
contract tests are tracked under AUTH-002 (#10). TECH-003 remains open for CI
and publication. Existing weather coverage stays until real endpoints replace it.

## Organization/team onboarding contract (local implementation)
Implemented locally under AUTH-002 on 2026-12-12. Owner reports the endpoint suite passes (88-case overall inventory); Codex inspected source without rerunning. Published fb4d8fe; CI run 49033874772 passed both jobs, verified by remote API. React onboarding is now implemented locally; owner reports successful browser creation and clean frontend checks. React integration is published in 218cdf7; CI 49122824549 passed both jobs.
- Authenticated GET /api/v1/auth/csrf: no-store JSON requestToken; existing cookie
  and X-CSRF-TOKEN request-header contract are reused.
- POST /api/v1/organizations: organizationName and teamName, both required strings
  with raw length at most 120, whitespace-only rejected and stored names trimmed.
  Verified email, authenticated current user and valid CSRF required. No caller-
  supplied user IDs/roles. Creates organization/team and both owner memberships
  atomically. Returns 201 with organizationId and team summary; Location points
  to GET /api/v1/teams/{teamId}. Invalid fields/types/JSON return 400 Problem Details
  with errors and traceId. Non-JSON content returns 415. Unverified email gets 403.
- GET /api/v1/teams: only current memberships; summary id, organizationId,
  organizationName, name and role. Empty array when no accessible teams.
- GET /api/v1/teams/{teamId}: same membership filtering; inaccessible/missing IDs
  get 404 without disclosing another team's details.
The current read permission includes Owner, Coach and Viewer. Roles do not grant
access to another team's football data; future writes require explicit permission
checks. Initial entitlement assumption remains authorized-team access without billing.
Focused endpoint tests are present and owner-reported passing. React integration is owner-verified and published in 218cdf7 with successful CI 49122824549; broader AUTH-003 write/relationship/role coverage remains pending.
## Team-name update contract (implemented locally; reviewed 2026-12-19)
PUT /api/v1/teams/{teamId}/name accepts JSON {name}: nonblank string, raw length
at most120, stored trimmed. Requires a valid session, current team Owner with
matching organization membership, and CSRF. Returns200 TeamSummary; anonymous401,
readable non-owner403, missing/inaccessible404, invalid JSON/name/CSRF400,
non-JSON415. Name errors use errors.name; malformed/null body uses errors.body.
Problem Details include traceId; handler responses set no-store. Only Name changes;
request IDs, roles and ownership fields cannot reassign the team. The SQL UPDATE
includes exact team/organization/current caller Owner predicates. Concurrent valid
renames use last-write-wins. No migration, new dependency or Auth0 change.
React exposes an owner-only edit link and /teams/:teamId/settings route, validates
names, obtains fresh CSRF per attempt, refreshes user-scoped detail/list queries,
and handles400/401/403/404/network outcomes without automatic mutation retries.
Owner reports browser checks work. Codex ran frontend build, lint and31 tests on
2026-12-19: all passed. Backend123-case passing result is owner-reported; source
inventory confirmed. Source/docs publication and new CI remain pending. AUTH-003
stays open for actual deletion endpoint authorization.

## Team deletion (implemented locally; reviewed 2026-12-19)
DELETE /api/v1/teams/{teamId}: no body; valid session/current explicit team Owner,
matching organization membership and X-CSRF-TOKEN required.204 with no response
body/no-store. Anonymous401; readable non-owner403; missing/inaccessible/repeated
request404; invalid CSRF400; known constraint/serialization/deadlock conflict409
Problem Details. Selected path ID determines target; query IDs cannot redirect it.
Selected team/team memberships removed atomically. Organization/accounts/org
memberships/sibling/foreign teams remain; last-team deletion retains organization.
React requires typed-name confirmation and fresh CSRF per deliberate attempt.
DELETE success requires204 without JSON parsing. Conflict/uncertain outcomes require
read/reconfirmation before another attempt; no automatic write retry. The shared
private HTTP helper returns Response, with a separate JSON wrapper for existing
contracts. Source/frontend checks reviewed: independent build/lint/46 tests pass;
backend139 and working browser are owner-reported. Publication/CI pending.
