using System.Net;
using System.Net.Http.Json;
using System.Text;
using Calliqo.Api.Modules.Organizations.Contracts;
using Calliqo.Api.Modules.Organizations.Domain;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Calliqo.IntegrationTests;

public sealed partial class OrganizationApiTests
{
    [Fact]
    public async Task Owner_CanRenameOnlyTheSelectedTeamsName()
    {
        using var owner = await CreateSignedInClientAsync();
        var ownerId = _currentUserId;
        var created = await CreateOrganizationAsync(owner);

        using var other = await CreateSignedInClientAsync(
            subject: Guid.NewGuid().ToString("N"));

        var otherId = _currentUserId;
        var otherCreated = await CreateOrganizationAsync(other);

        var token = await ReadCsrfTokenAsync(owner);

        using var response = await PutTeamNameAsync(
            owner,
            created.Team.Id,
            new
            {
                name = "  Renamed Varsity  ",
                id = otherCreated.Team.Id,
                organizationId = otherCreated.OrganizationId,
                userId = otherId,
                ownerUserId = otherId,
                role = "Viewer"
            },
            token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore == true);

        var renamed = await response.Content
            .ReadFromJsonAsync<TeamSummary>();

        Assert.NotNull(renamed);
        Assert.Equal(created.Team.Id, renamed.Id);
        Assert.Equal(created.OrganizationId, renamed.OrganizationId);
        Assert.Equal(
            created.Team.OrganizationName,
            renamed.OrganizationName);
        Assert.Equal("Renamed Varsity", renamed.Name);
        Assert.Equal("Owner", renamed.Role);

        Assert.Equal(
            renamed,
            await ReadTeamDetailAsync(owner, created.Team.Id));

        Assert.Equal(
            renamed,
            Assert.Single(await ReadTeamsAsync(owner)));

        Assert.Equal(
            otherCreated.Team,
            await ReadTeamDetailAsync(other, otherCreated.Team.Id));

        await using (var database = CreateContext())
        {
            var membership = await database.TeamMemberships
                .AsNoTracking()
                .SingleAsync(entry =>
                    entry.TeamId == created.Team.Id);

            Assert.Equal(ownerId, membership.UserId);
            Assert.Equal(
                created.OrganizationId,
                membership.OrganizationId);
            Assert.Equal(TeamRole.Owner, membership.Role);
        }

        using var repeated = await PutTeamNameAsync(
            owner,
            created.Team.Id,
            new { name = "Renamed Varsity" },
            token);

        Assert.Equal(HttpStatusCode.OK, repeated.StatusCode);

        Assert.Equal(
            renamed,
            await ReadTeamDetailAsync(owner, created.Team.Id));
    }

    [Theory]
    [InlineData(TeamRole.Coach)]
    [InlineData(TeamRole.Viewer)]
    public async Task CurrentNonOwnerRole_CannotRenameDespiteOwnerClaim(
        TeamRole role)
    {
        using var client = await CreateSignedInClientAsync(
            providerRole: "Owner");

        var userId = _currentUserId;
        var created = await CreateOrganizationAsync(client);

        await using (var database = CreateContext())
        {
            var changed = await database.TeamMemberships
                .Where(entry =>
                    entry.TeamId == created.Team.Id
                    && entry.UserId == userId)
                .ExecuteUpdateAsync(setters =>
                    setters.SetProperty(entry => entry.Role, role));

            Assert.Equal(1, changed);
        }

        var token = await ReadCsrfTokenAsync(client);

        using var response = await PutTeamNameAsync(
            client,
            created.Team.Id,
            new { name = "Not Allowed" },
            token);

        await AssertProblemAsync(
            response,
            HttpStatusCode.Forbidden);

        var saved = await ReadTeamDetailAsync(
            client,
            created.Team.Id);

        Assert.Equal(created.Team.Name, saved.Name);
        Assert.Equal(role.ToString(), saved.Role);
    }

    [Fact]
    public async Task AnotherTeamsOwner_CannotRenameForeignOrMissingTeam()
    {
        using var first = await CreateSignedInClientAsync(
            providerRole: "Owner");

        var firstCreated = await CreateOrganizationAsync(first);

        using var second = await CreateSignedInClientAsync(
            subject: Guid.NewGuid().ToString("N"));

        var secondId = _currentUserId;
        var secondCreated = await CreateOrganizationAsync(second);

        var token = await ReadCsrfTokenAsync(first);

        foreach (var targetId in new[]
        {
            secondCreated.Team.Id,
            Guid.NewGuid()
        })
        {
            using var response = await PutTeamNameAsync(
                first,
                targetId,
                new
                {
                    name = "Not Allowed",
                    userId = secondId,
                    organizationId = secondCreated.OrganizationId,
                    role = "Owner"
                },
                token);

            await AssertProblemAsync(
                response,
                HttpStatusCode.NotFound);
        }

        Assert.Equal(
            firstCreated.Team,
            await ReadTeamDetailAsync(first, firstCreated.Team.Id));

        Assert.Equal(
            secondCreated.Team,
            await ReadTeamDetailAsync(second, secondCreated.Team.Id));
    }

    [Theory]
    [InlineData(OrganizationRole.Owner)]
    [InlineData(OrganizationRole.Administrator)]
    [InlineData(OrganizationRole.Member)]
    public async Task OrganizationRoleAlone_CannotRenameTeam(
        OrganizationRole role)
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
                    Role = role,
                    CreatedAtUtc = DateTimeOffset.UtcNow
                });

            await database.SaveChangesAsync();
        }

        var token = await ReadCsrfTokenAsync(organizationMember);

        using var response = await PutTeamNameAsync(
            organizationMember,
            created.Team.Id,
            new { name = "Not Allowed" },
            token);

        await AssertProblemAsync(
            response,
            HttpStatusCode.NotFound);

        Assert.Equal(
            created.Team,
            await ReadTeamDetailAsync(owner, created.Team.Id));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("invalid-token")]
    public async Task RenameWithoutValidCsrf_DoesNotChangeName(
        string? token)
    {
        using var client = await CreateSignedInClientAsync();
        var created = await CreateOrganizationAsync(client);

        await ReadCsrfTokenAsync(client);

        using var response = await PutTeamNameAsync(
            client,
            created.Team.Id,
            new { name = "Not Allowed" },
            token);

        await AssertProblemAsync(
            response,
            HttpStatusCode.BadRequest);

        Assert.Equal(
            created.Team,
            await ReadTeamDetailAsync(client, created.Team.Id));
    }

    [Fact]
    public async Task RenameWithAnotherBrowsersCsrf_DoesNotChangeName()
    {
        using var owner = await CreateSignedInClientAsync();
        var created = await CreateOrganizationAsync(owner);

        using var otherBrowser = await CreateSignedInClientAsync();

        await ReadCsrfTokenAsync(owner);
        var foreignToken = await ReadCsrfTokenAsync(otherBrowser);

        using var response = await PutTeamNameAsync(
            owner,
            created.Team.Id,
            new { name = "Not Allowed" },
            foreignToken);

        await AssertProblemAsync(
            response,
            HttpStatusCode.BadRequest);

        Assert.Equal(
            created.Team,
            await ReadTeamDetailAsync(owner, created.Team.Id));
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("blank")]
    [InlineData("long")]
    public async Task InvalidRenameName_ReturnsFieldErrorWithoutChange(
        string variation)
    {
        using var client = await CreateSignedInClientAsync();
        var created = await CreateOrganizationAsync(client);

        var payload = new Dictionary<string, object?>();

        switch (variation)
        {
            case "missing":
                break;

            case "blank":
                payload["name"] = "   ";
                break;

            case "long":
                payload["name"] = new string('x', 121);
                break;

            default:
                throw new ArgumentOutOfRangeException(
                    nameof(variation));
        }

        var token = await ReadCsrfTokenAsync(client);

        using var response = await PutTeamNameAsync(
            client,
            created.Team.Id,
            payload,
            token);

        await AssertProblemAsync(
            response,
            HttpStatusCode.BadRequest,
            "name");

        Assert.Equal(
            created.Team,
            await ReadTeamDetailAsync(client, created.Team.Id));
    }

    [Theory]
    [InlineData("{", "body")]
    [InlineData("{\"name\":42}", "name")]
    [InlineData("null", "body")]
    public async Task InvalidRenameJson_ReturnsFieldErrorWithoutChange(
        string json,
        string field)
    {
        using var client = await CreateSignedInClientAsync();
        var created = await CreateOrganizationAsync(client);
        var token = await ReadCsrfTokenAsync(client);

        using var request = new HttpRequestMessage(
            HttpMethod.Put,
            $"/api/v1/teams/{created.Team.Id:D}/name")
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

        Assert.Equal(
            created.Team,
            await ReadTeamDetailAsync(client, created.Team.Id));
    }

    [Fact]
    public async Task NonJsonRename_ReturnsUnsupportedMediaType()
    {
        using var client = await CreateSignedInClientAsync();
        var created = await CreateOrganizationAsync(client);
        var token = await ReadCsrfTokenAsync(client);

        using var request = new HttpRequestMessage(
            HttpMethod.Put,
            $"/api/v1/teams/{created.Team.Id:D}/name")
        {
            Content = new StringContent(
                "name=NotAllowed",
                Encoding.UTF8,
                "text/plain")
        };

        request.Headers.Add("X-CSRF-TOKEN", token);

        using var response = await client.SendAsync(request);

        await AssertProblemAsync(
            response,
            HttpStatusCode.UnsupportedMediaType);

        Assert.Equal(
            created.Team,
            await ReadTeamDetailAsync(client, created.Team.Id));
    }

    [Fact]
    public async Task RemovedMembership_CannotRenamePreviouslyVisibleTeam()
    {
        using var client = await CreateSignedInClientAsync(
            providerRole: "Owner");

        var userId = _currentUserId;
        var created = await CreateOrganizationAsync(client);

        Assert.Equal(
            created.Team,
            await ReadTeamDetailAsync(client, created.Team.Id));

        await using (var database = CreateContext())
        {
            var removed = await database.TeamMemberships
                .Where(entry =>
                    entry.TeamId == created.Team.Id
                    && entry.UserId == userId)
                .ExecuteDeleteAsync();

            Assert.Equal(1, removed);
        }

        var token = await ReadCsrfTokenAsync(client);

        using var response = await PutTeamNameAsync(
            client,
            created.Team.Id,
            new { name = "Not Allowed" },
            token);

        await AssertProblemAsync(
            response,
            HttpStatusCode.NotFound);

        await using var reader = CreateContext();

        var savedName = await reader.Teams
            .Where(entry => entry.Id == created.Team.Id)
            .Select(entry => entry.Name)
            .SingleAsync();

        Assert.Equal(created.Team.Name, savedName);
    }

    private static async Task<HttpResponseMessage> PutTeamNameAsync(
        HttpClient client,
        Guid teamId,
        object payload,
        string? token)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Put,
            $"/api/v1/teams/{teamId:D}/name")
        {
            Content = JsonContent.Create(payload)
        };

        if (token is not null)
        {
            request.Headers.Add("X-CSRF-TOKEN", token);
        }

        return await client.SendAsync(request);
    }

    private static async Task<TeamSummary> ReadTeamDetailAsync(
        HttpClient client,
        Guid teamId)
    {
        using var response = await client.GetAsync(
            $"/api/v1/teams/{teamId:D}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore == true);

        var team = await response.Content
            .ReadFromJsonAsync<TeamSummary>();

        Assert.NotNull(team);

        return team;
    }
}