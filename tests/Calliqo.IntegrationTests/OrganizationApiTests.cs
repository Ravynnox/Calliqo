using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Calliqo.Api.Infrastructure.Authentication;
using Calliqo.Api.Infrastructure.Persistence;
using Calliqo.Api.Modules.Identity.Application;
using Calliqo.Api.Modules.Organizations.Contracts;
using Calliqo.Api.Modules.Organizations.Domain;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Calliqo.IntegrationTests;

public sealed partial class OrganizationApiTests :
    IClassFixture<TicketStoreDatabaseFixture>,
    IDisposable
{
    private static readonly Uri BaseAddress = new("https://localhost");

    private readonly string _subject = Guid.NewGuid().ToString("N");
    private readonly TicketStoreDatabaseFixture _fixture;
    private readonly CalliqoApiFactory _rootFactory = new();
    private readonly WebApplicationFactory<Program> _factory;

    private Guid _currentUserId;

    public OrganizationApiTests(TicketStoreDatabaseFixture fixture)
    {
        _fixture = fixture;

        _factory = _rootFactory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, configuration) =>
            {
                configuration.AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["ConnectionStrings:Calliqo"] =
                            fixture.ConnectionString
                    });
            }));
    }

    [Theory]
    [InlineData("GET", "/api/v1/auth/csrf")]
    [InlineData("POST", "/api/v1/organizations")]
    [InlineData("GET", "/api/v1/teams")]
    [InlineData(
        "GET",
        "/api/v1/teams/00000000-0000-0000-0000-000000000001")]
    [InlineData(
        "PUT",
        "/api/v1/teams/00000000-0000-0000-0000-000000000001/name")]
    [InlineData(
        "DELETE",
        "/api/v1/teams/00000000-0000-0000-0000-000000000001")]
    public async Task AnonymousRequests_ReturnUnauthorized(
        string method,
        string path)
    {
        using var client = _factory.CreateDefaultClient(BaseAddress);

        client.DefaultRequestHeaders.Accept.ParseAdd("application/json");

        using var request = new HttpRequestMessage(
            new HttpMethod(method),
            path);

        if (method == "POST")
        {
            request.Content = JsonContent.Create(new
            {
                organizationName = "Falcons",
                teamName = "Varsity"
            });
        }

        using var response = await client.SendAsync(request);

        await AssertProblemAsync(
            response,
            HttpStatusCode.Unauthorized);

        Assert.Null(response.Headers.Location);
    }

    [Fact]
    public async Task UnverifiedCoach_CannotCreateOrganization()
    {
        using var client = await CreateSignedInClientAsync(
            emailVerified: false);

        var token = await ReadCsrfTokenAsync(client);
        var before = await ReadCountsAsync();

        using var response = await PostOrganizationAsync(
            client,
            ValidRequest(),
            token);

        await AssertProblemAsync(response, HttpStatusCode.Forbidden);

        Assert.Equal(before, await ReadCountsAsync());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("invalid-token")]
    public async Task MissingOrInvalidCsrf_DoesNotCreateRecords(
        string? token)
    {
        using var client = await CreateSignedInClientAsync();

        await ReadCsrfTokenAsync(client);

        var before = await ReadCountsAsync();

        using var response = await PostOrganizationAsync(
            client,
            ValidRequest(),
            token);

        await AssertProblemAsync(response, HttpStatusCode.BadRequest);

        Assert.Equal(before, await ReadCountsAsync());
    }

    [Fact]
    public async Task AnotherBrowsersCsrfToken_DoesNotCreateRecords()
    {
        using var first = await CreateSignedInClientAsync();
        using var second = await CreateSignedInClientAsync();

        var firstToken = await ReadCsrfTokenAsync(first);
        await ReadCsrfTokenAsync(second);

        var before = await ReadCountsAsync();

        using var response = await PostOrganizationAsync(
            second,
            ValidRequest(),
            firstToken);

        await AssertProblemAsync(response, HttpStatusCode.BadRequest);

        Assert.Equal(before, await ReadCountsAsync());
    }

    [Fact]
    public async Task Creation_AssignsOwnershipToCallerAndReturnsSavedTeam()
    {
        using var actor = await CreateSignedInClientAsync();
        var actorId = _currentUserId;

        using var other = await CreateSignedInClientAsync(
            subject: Guid.NewGuid().ToString("N"));

        var otherId = _currentUserId;
        var token = await ReadCsrfTokenAsync(actor);

        using var response = await PostOrganizationAsync(
            actor,
            new
            {
                organizationName = "  Falcons Club  ",
                teamName = "  Varsity  ",
                userId = otherId,
                ownerUserId = otherId,
                role = "Viewer"
            },
            token);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore == true);

        var created = await response.Content
            .ReadFromJsonAsync<OrganizationCreatedResponse>();

        Assert.NotNull(created);
        Assert.NotEqual(Guid.Empty, created.OrganizationId);
        Assert.NotEqual(Guid.Empty, created.Team.Id);
        Assert.Equal(created.OrganizationId, created.Team.OrganizationId);
        Assert.Equal("Falcons Club", created.Team.OrganizationName);
        Assert.Equal("Varsity", created.Team.Name);
        Assert.Equal("Owner", created.Team.Role);

        Assert.Equal(
            $"/api/v1/teams/{created.Team.Id:D}",
            response.Headers.Location?.OriginalString);

        await using var database = CreateContext();

        var organization = await database.Organizations
            .AsNoTracking()
            .SingleAsync(entry => entry.Id == created.OrganizationId);

        var team = await database.Teams
            .AsNoTracking()
            .SingleAsync(entry => entry.Id == created.Team.Id);

        var organizationMembership = await database.OrganizationMemberships
            .AsNoTracking()
            .SingleAsync(entry =>
                entry.OrganizationId == created.OrganizationId);

        var teamMembership = await database.TeamMemberships
            .AsNoTracking()
            .SingleAsync(entry => entry.TeamId == created.Team.Id);

        Assert.Equal("Falcons Club", organization.Name);
        Assert.Equal("Varsity", team.Name);
        Assert.Equal(organization.Id, team.OrganizationId);

        Assert.Equal(actorId, organizationMembership.UserId);
        Assert.Equal(
            OrganizationRole.Owner,
            organizationMembership.Role);

        Assert.Equal(actorId, teamMembership.UserId);
        Assert.Equal(organization.Id, teamMembership.OrganizationId);
        Assert.Equal(TeamRole.Owner, teamMembership.Role);

        using var detail = await actor.GetAsync(
            response.Headers.Location!);

        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);

        var savedTeam = await detail.Content
            .ReadFromJsonAsync<TeamSummary>();

        Assert.NotNull(savedTeam);
        Assert.Equal(created.Team, savedTeam);
    }

    [Fact]
    public async Task Coaches_SeeOnlyTheirOwnTeams()
    {
        using var first = await CreateSignedInClientAsync();

        Assert.Empty(await ReadTeamsAsync(first));

        var firstCreated = await CreateOrganizationAsync(first);

        using var second = await CreateSignedInClientAsync(
            subject: Guid.NewGuid().ToString("N"));

        var secondUserId = _currentUserId;

        Assert.Empty(await ReadTeamsAsync(second));

        // Identical names are valid in separate organizations.
        var secondCreated = await CreateOrganizationAsync(second);

        var firstTeams = await ReadTeamsAsync(
            first,
            $"/api/v1/teams?userId={secondUserId:D}");

        var secondTeams = await ReadTeamsAsync(second);

        Assert.Equal(
            firstCreated.Team.Id,
            Assert.Single(firstTeams).Id);

        Assert.Equal(
            secondCreated.Team.Id,
            Assert.Single(secondTeams).Id);

        foreach (var (browser, inaccessibleTeamId) in new[]
        {
            (first, secondCreated.Team.Id),
            (second, firstCreated.Team.Id)
        })
        {
            using var response = await browser.GetAsync(
                $"/api/v1/teams/{inaccessibleTeamId:D}");

            await AssertProblemAsync(
                response,
                HttpStatusCode.NotFound);
        }
    }

    [Fact]
    public async Task RemovedTeamMembership_ImmediatelyRemovesTeamAccess()
    {
        using var client = await CreateSignedInClientAsync();

        var userId = _currentUserId;
        var created = await CreateOrganizationAsync(client);

        Assert.Single(await ReadTeamsAsync(client));

        await using (var database = CreateContext())
        {
            var removed = await database.TeamMemberships
                .Where(membership =>
                    membership.TeamId == created.Team.Id
                    && membership.UserId == userId)
                .ExecuteDeleteAsync();

            Assert.Equal(1, removed);
        }

        Assert.Empty(await ReadTeamsAsync(client));

        using var response = await client.GetAsync(
            $"/api/v1/teams/{created.Team.Id:D}");

        await AssertProblemAsync(response, HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("organizationName", "missing")]
    [InlineData("organizationName", "blank")]
    [InlineData("organizationName", "too-long")]
    [InlineData("teamName", "missing")]
    [InlineData("teamName", "blank")]
    [InlineData("teamName", "too-long")]
    public async Task InvalidNames_ReturnFieldErrorsWithoutCreatingRecords(
        string field,
        string variation)
    {
        using var client = await CreateSignedInClientAsync();

        var token = await ReadCsrfTokenAsync(client);
        var before = await ReadCountsAsync();

        var payload = new Dictionary<string, object?>
        {
            ["organizationName"] = "Falcons",
            ["teamName"] = "Varsity"
        };

        switch (variation)
        {
            case "missing":
                payload.Remove(field);
                break;

            case "blank":
                payload[field] = "   ";
                break;

            case "too-long":
                payload[field] = new string('x', 121);
                break;

            default:
                throw new ArgumentOutOfRangeException(
                    nameof(variation));
        }

        using var response = await PostOrganizationAsync(
            client,
            payload,
            token);

        await AssertProblemAsync(
            response,
            HttpStatusCode.BadRequest,
            field);

        Assert.Equal(before, await ReadCountsAsync());
    }

    [Theory]
    [InlineData("{", "body")]
    [InlineData(
        "{\"organizationName\":42,\"teamName\":\"Varsity\"}",
        "organizationName")]
    public async Task InvalidJson_ReturnsFieldErrorsWithoutCreatingRecords(
        string json,
        string field)
    {
        using var client = await CreateSignedInClientAsync();

        var token = await ReadCsrfTokenAsync(client);
        var before = await ReadCountsAsync();

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            "/api/v1/organizations")
        {
            Content = new StringContent(
                json,
                Encoding.UTF8,
                "application/json")
        };

        request.Headers.Add("X-CSRF-TOKEN", token);

        using var response = await client.SendAsync(request);

        await AssertProblemAsync(
            response,
            HttpStatusCode.BadRequest,
            field);

        Assert.Equal(before, await ReadCountsAsync());
    }

    [Theory]
    [InlineData(TeamRole.Owner, true)]
    [InlineData(TeamRole.Coach, true)]
    [InlineData(TeamRole.Viewer, true)]
    [InlineData(TeamRole.Viewer, false)]
    public async Task AssignedTeamRoles_CanReadTeamsWithoutBillingSetup(
    TeamRole role,
    bool emailVerified)
    {
        using var owner = await CreateSignedInClientAsync();

        var created = await CreateOrganizationAsync(owner);

        using var member = await CreateSignedInClientAsync(
            emailVerified: emailVerified,
            subject: Guid.NewGuid().ToString("N"));

        var memberId = _currentUserId;
        var now = DateTimeOffset.UtcNow;

        await using (var database = CreateContext())
        {
            database.OrganizationMemberships.Add(
                new OrganizationMembership
                {
                    OrganizationId = created.OrganizationId,
                    UserId = memberId,
                    Role = OrganizationRole.Member,
                    CreatedAtUtc = now
                });

            database.TeamMemberships.Add(
                new TeamMembership
                {
                    OrganizationId = created.OrganizationId,
                    TeamId = created.Team.Id,
                    UserId = memberId,
                    Role = role,
                    CreatedAtUtc = now
                });

            await database.SaveChangesAsync();
        }

        var listed = Assert.Single(await ReadTeamsAsync(member));

        Assert.Equal(created.Team.Id, listed.Id);
        Assert.Equal(created.OrganizationId, listed.OrganizationId);
        Assert.Equal(role.ToString(), listed.Role);

        using var response = await member.GetAsync(
            $"/api/v1/teams/{created.Team.Id:D}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var detail = await response.Content
            .ReadFromJsonAsync<TeamSummary>();

        Assert.NotNull(detail);
        Assert.Equal(created.Team.Id, detail.Id);
        Assert.Equal(created.OrganizationId, detail.OrganizationId);
        Assert.Equal(role.ToString(), detail.Role);
    }

    [Theory]
    [InlineData(OrganizationRole.Owner)]
    [InlineData(OrganizationRole.Administrator)]
    [InlineData(OrganizationRole.Member)]
    public async Task OrganizationRoleAndProviderOwnerClaim_DoNotGrantTeamAccess(
        OrganizationRole organizationRole)
    {
        using var owner = await CreateSignedInClientAsync();

        var created = await CreateOrganizationAsync(owner);

        using var organizationMember = await CreateSignedInClientAsync(
            subject: Guid.NewGuid().ToString("N"),
            providerRole: "Owner");

        var memberId = _currentUserId;

        await using (var database = CreateContext())
        {
            database.OrganizationMemberships.Add(
                new OrganizationMembership
                {
                    OrganizationId = created.OrganizationId,
                    UserId = memberId,
                    Role = organizationRole,
                    CreatedAtUtc = DateTimeOffset.UtcNow
                });

            await database.SaveChangesAsync();
        }

        Assert.Empty(await ReadTeamsAsync(organizationMember));

        using var response = await organizationMember.GetAsync(
            $"/api/v1/teams/{created.Team.Id:D}");

        await AssertProblemAsync(
            response,
            HttpStatusCode.NotFound);

        var ownersTeam = Assert.Single(await ReadTeamsAsync(owner));

        Assert.Equal(created.Team.Id, ownersTeam.Id);
    }

    [Fact]
    public async Task MultiTeamCoach_SeesOnlyAssignedTeamsAndSelectedDetails()
    {
        using var coach = await CreateSignedInClientAsync();
        var coachId = _currentUserId;

        var firstCreated = await CreateOrganizationAsync(coach);
        var secondCreated = await CreateOrganizationAsync(coach);

        using var otherCoach = await CreateSignedInClientAsync(
            subject: Guid.NewGuid().ToString("N"));

        var otherCoachId = _currentUserId;
        var otherCreated = await CreateOrganizationAsync(otherCoach);

        var assignedSiblingId = Guid.NewGuid();
        var hiddenSiblingId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        await using (var database = CreateContext())
        {
            database.Teams.AddRange(
                new Team
                {
                    Id = assignedSiblingId,
                    OrganizationId = firstCreated.OrganizationId,
                    Name = "Junior Varsity",
                    CreatedAtUtc = now
                },
                new Team
                {
                    Id = hiddenSiblingId,
                    OrganizationId = firstCreated.OrganizationId,
                    Name = "Unassigned Team",
                    CreatedAtUtc = now
                });

            database.TeamMemberships.Add(
                new TeamMembership
                {
                    OrganizationId = firstCreated.OrganizationId,
                    TeamId = assignedSiblingId,
                    UserId = coachId,
                    Role = TeamRole.Viewer,
                    CreatedAtUtc = now
                });

            await database.SaveChangesAsync();
        }

        var expectedTeams = new[]
        {
        firstCreated.Team,
        secondCreated.Team,
        new TeamSummary(
            assignedSiblingId,
            firstCreated.OrganizationId,
            firstCreated.Team.OrganizationName,
            "Junior Varsity",
            "Viewer")
    };

        var listed = await ReadTeamsAsync(
            coach,
            $"/api/v1/teams?userId={otherCoachId:D}" +
            $"&organizationId={otherCreated.OrganizationId:D}" +
            $"&teamId={otherCreated.Team.Id:D}");

        Assert.Equal(expectedTeams.Length, listed.Length);

        foreach (var expected in expectedTeams)
        {
            Assert.Contains(expected, listed);

            using var response = await coach.GetAsync(
                $"/api/v1/teams/{expected.Id:D}" +
                $"?organizationId={otherCreated.OrganizationId:D}");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var detail = await response.Content
                .ReadFromJsonAsync<TeamSummary>();

            Assert.NotNull(detail);
            Assert.Equal(expected, detail);
        }

        foreach (var inaccessibleId in new[]
        {
        hiddenSiblingId,
        otherCreated.Team.Id
    })
        {
            using var response = await coach.GetAsync(
                $"/api/v1/teams/{inaccessibleId:D}");

            await AssertProblemAsync(
                response,
                HttpStatusCode.NotFound);
        }

        Assert.Equal(
            otherCreated.Team,
            Assert.Single(await ReadTeamsAsync(otherCoach)));

        foreach (var expected in expectedTeams)
        {
            using var response = await otherCoach.GetAsync(
                $"/api/v1/teams/{expected.Id:D}");

            await AssertProblemAsync(
                response,
                HttpStatusCode.NotFound);
        }
    }

    [Fact]
    public async Task RemovingOneTeamMembership_PreservesOtherTeamAccess()
    {
        using var coach = await CreateSignedInClientAsync();
        var coachId = _currentUserId;

        var firstCreated = await CreateOrganizationAsync(coach);
        var secondCreated = await CreateOrganizationAsync(coach);

        Assert.Equal(2, (await ReadTeamsAsync(coach)).Length);

        await using (var database = CreateContext())
        {
            var removed = await database.TeamMemberships
                .Where(membership =>
                    membership.TeamId == firstCreated.Team.Id
                    && membership.UserId == coachId)
                .ExecuteDeleteAsync();

            Assert.Equal(1, removed);

            Assert.True(
                await database.OrganizationMemberships.AnyAsync(
                    membership =>
                        membership.OrganizationId ==
                            firstCreated.OrganizationId
                        && membership.UserId == coachId));
        }

        Assert.Equal(
            secondCreated.Team,
            Assert.Single(await ReadTeamsAsync(coach)));

        using var removedResponse = await coach.GetAsync(
            $"/api/v1/teams/{firstCreated.Team.Id:D}");

        await AssertProblemAsync(
            removedResponse,
            HttpStatusCode.NotFound);

        using var retainedResponse = await coach.GetAsync(
            $"/api/v1/teams/{secondCreated.Team.Id:D}");

        Assert.Equal(HttpStatusCode.OK, retainedResponse.StatusCode);

        var retainedTeam = await retainedResponse.Content
            .ReadFromJsonAsync<TeamSummary>();

        Assert.NotNull(retainedTeam);
        Assert.Equal(secondCreated.Team, retainedTeam);
    }

    [Fact]
    public async Task CreationWithForeignIds_CreatesOnlyCallerOwnedRecords()
    {
        using var owner = await CreateSignedInClientAsync();
        var ownerId = _currentUserId;

        var original = await CreateOrganizationAsync(owner);

        using var requester = await CreateSignedInClientAsync(
            subject: Guid.NewGuid().ToString("N"));

        var requesterId = _currentUserId;
        var token = await ReadCsrfTokenAsync(requester);

        using var response = await PostOrganizationAsync(
            requester,
            new
            {
                organizationName = "New Club",
                teamName = "New Team",
                organizationId = original.OrganizationId,
                teamId = original.Team.Id,
                userId = ownerId,
                ownerUserId = ownerId
            },
            token);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var created = await response.Content
            .ReadFromJsonAsync<OrganizationCreatedResponse>();

        Assert.NotNull(created);
        Assert.NotEqual(original.OrganizationId, created.OrganizationId);
        Assert.NotEqual(original.Team.Id, created.Team.Id);
        Assert.Equal(created.OrganizationId, created.Team.OrganizationId);
        Assert.Equal("New Club", created.Team.OrganizationName);
        Assert.Equal("New Team", created.Team.Name);

        Assert.Equal(
            original.Team,
            Assert.Single(await ReadTeamsAsync(owner)));

        Assert.Equal(
            created.Team,
            Assert.Single(await ReadTeamsAsync(requester)));

        await using (var database = CreateContext())
        {
            var originalOrganization = await database.Organizations
                .AsNoTracking()
                .SingleAsync(entry =>
                    entry.Id == original.OrganizationId);

            var originalTeam = await database.Teams
                .AsNoTracking()
                .SingleAsync(entry =>
                    entry.Id == original.Team.Id);

            var originalOwner = await database.TeamMemberships
                .AsNoTracking()
                .SingleAsync(entry =>
                    entry.TeamId == original.Team.Id);

            var newOwner = await database.TeamMemberships
                .AsNoTracking()
                .SingleAsync(entry =>
                    entry.TeamId == created.Team.Id);

            Assert.Equal(
                original.Team.OrganizationName,
                originalOrganization.Name);

            Assert.Equal(original.Team.Name, originalTeam.Name);
            Assert.Equal(ownerId, originalOwner.UserId);
            Assert.Equal(TeamRole.Owner, originalOwner.Role);
            Assert.Equal(requesterId, newOwner.UserId);
            Assert.Equal(TeamRole.Owner, newOwner.Role);
        }

        using var foreignResponse = await requester.GetAsync(
            $"/api/v1/teams/{original.Team.Id:D}");

        await AssertProblemAsync(
            foreignResponse,
            HttpStatusCode.NotFound);

        using var reverseResponse = await owner.GetAsync(
            $"/api/v1/teams/{created.Team.Id:D}");

        await AssertProblemAsync(
            reverseResponse,
            HttpStatusCode.NotFound);
    }

    private async Task<HttpClient> CreateSignedInClientAsync(
    bool emailVerified = true,
    string? subject = null,
    string? providerRole = null)
    {
        var cookies = new CookieContainer();

        var client = _factory.CreateDefaultClient(
            BaseAddress,
            new CookieContainerHandler(cookies));

        client.DefaultRequestHeaders.Accept.ParseAdd("application/json");

        await using var scope = _factory.Services.CreateAsyncScope();

        var context = new DefaultHttpContext
        {
            RequestServices = scope.ServiceProvider
        };

        context.Request.Scheme = "https";
        context.Request.Host = new HostString("localhost");

        var scheme = CookieAuthenticationDefaults.AuthenticationScheme;

        var identity = new ClaimsIdentity(
            [
                new Claim("iss", "https://identity.example.test/"),
            new Claim("sub", subject ?? _subject),
            new Claim("name", "Test Coach"),
            new Claim(
                "email_verified",
                emailVerified ? "true" : "false")
            ],
            scheme,
            "name",
            "roles");

        if (providerRole is not null)
        {
            identity.AddClaim(new Claim("roles", providerRole));
        }

        var provisioner = scope.ServiceProvider
            .GetRequiredService<ApplicationUserProvisioner>();

        var user = await provisioner.GetOrCreateAsync(
            new ClaimsPrincipal(identity));

        _currentUserId = user.Id;

        identity.AddClaim(new Claim(
            CalliqoClaimTypes.UserId,
            user.Id.ToString("D"),
            ClaimValueTypes.String,
            "Calliqo"));

        identity.AddClaim(new Claim(
            CalliqoClaimTypes.SessionVersion,
            user.SessionVersion.ToString(CultureInfo.InvariantCulture),
            ClaimValueTypes.String,
            "Calliqo"));

        await context.SignInAsync(
            scheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties
            {
                IsPersistent = false,
                AllowRefresh = false,
                ExpiresUtc = DateTimeOffset.UtcNow.AddMinutes(5)
            });

        Assert.True(context.Response.Headers.ContainsKey("Set-Cookie"));

        foreach (var header in context.Response.Headers.SetCookie)
        {
            if (header is not null)
            {
                cookies.SetCookies(BaseAddress, header);
            }
        }

        return client;
    }

    private static object ValidRequest() =>
        new
        {
            organizationName = "Falcons",
            teamName = "Varsity"
        };

    private static async Task<string> ReadCsrfTokenAsync(
        HttpClient client)
    {
        using var response = await client.GetAsync(
            "/api/v1/auth/csrf");

        response.EnsureSuccessStatusCode();

        Assert.True(response.Headers.CacheControl?.NoStore == true);

        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        var token = document.RootElement
            .GetProperty("requestToken")
            .GetString();

        Assert.False(string.IsNullOrWhiteSpace(token));

        return token!;
    }

    private static async Task<HttpResponseMessage> PostOrganizationAsync(
        HttpClient client,
        object payload,
        string? token)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            "/api/v1/organizations")
        {
            Content = JsonContent.Create(payload)
        };

        if (token is not null)
        {
            request.Headers.Add("X-CSRF-TOKEN", token);
        }

        return await client.SendAsync(request);
    }

    private static async Task<OrganizationCreatedResponse>
        CreateOrganizationAsync(HttpClient client)
    {
        var token = await ReadCsrfTokenAsync(client);

        using var response = await PostOrganizationAsync(
            client,
            ValidRequest(),
            token);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var created = await response.Content
            .ReadFromJsonAsync<OrganizationCreatedResponse>();

        Assert.NotNull(created);

        return created;
    }

    private static async Task<TeamSummary[]> ReadTeamsAsync(
        HttpClient client,
        string path = "/api/v1/teams")
    {
        using var response = await client.GetAsync(path);

        response.EnsureSuccessStatusCode();

        Assert.True(response.Headers.CacheControl?.NoStore == true);

        var teams = await response.Content
            .ReadFromJsonAsync<TeamSummary[]>();

        Assert.NotNull(teams);

        return teams;
    }

    private static async Task AssertProblemAsync(
        HttpResponseMessage response,
        HttpStatusCode expectedStatus,
        string? field = null)
    {
        Assert.Equal(expectedStatus, response.StatusCode);
        Assert.Equal(
            "application/problem+json",
            response.Content.Headers.ContentType?.MediaType);

        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        var root = document.RootElement;

        Assert.Equal(
            (int)expectedStatus,
            root.GetProperty("status").GetInt32());

        Assert.False(string.IsNullOrWhiteSpace(
            root.GetProperty("traceId").GetString()));

        if (field is not null)
        {
            var errors = root.GetProperty("errors");

            Assert.True(errors.TryGetProperty(field, out var messages));
            Assert.True(messages.GetArrayLength() > 0);
        }
    }

    private CalliqoDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<CalliqoDbContext>()
            .UseNpgsql(_fixture.ConnectionString)
            .Options;

        return new CalliqoDbContext(options);
    }

    private async Task<(
        int Organizations,
        int Teams,
        int OrganizationMembers,
        int TeamMembers)> ReadCountsAsync()
    {
        await using var database = CreateContext();

        return (
            await database.Organizations.CountAsync(),
            await database.Teams.CountAsync(),
            await database.OrganizationMemberships.CountAsync(),
            await database.TeamMemberships.CountAsync());
    }

    public void Dispose() => _rootFactory.Dispose();
}