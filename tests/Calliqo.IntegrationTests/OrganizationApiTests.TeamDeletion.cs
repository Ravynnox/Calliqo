using System.Data.Common;
using System.Net;
using Calliqo.Api.Infrastructure.Persistence;
using Calliqo.Api.Modules.Organizations.Application;
using Calliqo.Api.Modules.Organizations.Contracts;
using Calliqo.Api.Modules.Organizations.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;
using Xunit;

namespace Calliqo.IntegrationTests;

public sealed partial class OrganizationApiTests
{
    [Fact]
    public async Task Owner_DeletesOnlySelectedTeamAndItsMemberships()
    {
        using var owner = await CreateSignedInClientAsync();
        var ownerId = _currentUserId;
        var created = await CreateOrganizationAsync(owner);

        using var other = await CreateSignedInClientAsync(
            subject: Guid.NewGuid().ToString("N"));

        var otherId = _currentUserId;
        var otherCreated = await CreateOrganizationAsync(other);

        var siblingId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        await using (var database = CreateContext())
        {
            database.Teams.Add(new Team
            {
                Id = siblingId,
                OrganizationId = created.OrganizationId,
                Name = "Junior Varsity",
                CreatedAtUtc = now
            });

            database.OrganizationMemberships.Add(
                new OrganizationMembership
                {
                    OrganizationId = created.OrganizationId,
                    UserId = otherId,
                    Role = OrganizationRole.Member,
                    CreatedAtUtc = now
                });

            database.TeamMemberships.AddRange(
                new TeamMembership
                {
                    OrganizationId = created.OrganizationId,
                    TeamId = created.Team.Id,
                    UserId = otherId,
                    Role = TeamRole.Coach,
                    CreatedAtUtc = now
                },
                new TeamMembership
                {
                    OrganizationId = created.OrganizationId,
                    TeamId = siblingId,
                    UserId = ownerId,
                    Role = TeamRole.Owner,
                    CreatedAtUtc = now
                },
                new TeamMembership
                {
                    OrganizationId = created.OrganizationId,
                    TeamId = siblingId,
                    UserId = otherId,
                    Role = TeamRole.Viewer,
                    CreatedAtUtc = now
                });

            await database.SaveChangesAsync();
        }

        var before = await ReadCountsAsync();
        var token = await ReadCsrfTokenAsync(owner);

        using var response = await DeleteSelectedTeamAsync(
            owner,
            created.Team.Id,
            token,
            $"?teamId={otherCreated.Team.Id:D}" +
            $"&organizationId={otherCreated.OrganizationId:D}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore == true);
        Assert.Equal(
            string.Empty,
            await response.Content.ReadAsStringAsync());

        var after = await ReadCountsAsync();

        Assert.Equal(before.Organizations, after.Organizations);
        Assert.Equal(before.Teams - 1, after.Teams);
        Assert.Equal(
            before.OrganizationMembers,
            after.OrganizationMembers);
        Assert.Equal(before.TeamMembers - 2, after.TeamMembers);

        await using (var database = CreateContext())
        {
            Assert.False(await database.Teams.AnyAsync(
                team => team.Id == created.Team.Id));

            Assert.False(await database.TeamMemberships.AnyAsync(
                membership => membership.TeamId == created.Team.Id));

            Assert.True(await database.Organizations.AnyAsync(
                organization =>
                    organization.Id == created.OrganizationId));

            Assert.True(await database.OrganizationMemberships.AnyAsync(
                membership =>
                    membership.OrganizationId == created.OrganizationId
                    && membership.UserId == ownerId));

            Assert.True(await database.OrganizationMemberships.AnyAsync(
                membership =>
                    membership.OrganizationId == created.OrganizationId
                    && membership.UserId == otherId));
        }

        var remaining = Assert.Single(await ReadTeamsAsync(owner));
        Assert.Equal(siblingId, remaining.Id);
        Assert.Equal("Junior Varsity", remaining.Name);

        Assert.Equal(
            "Junior Varsity",
            (await ReadTeamDetailAsync(other, siblingId)).Name);

        Assert.Equal(
            otherCreated.Team,
            await ReadTeamDetailAsync(other, otherCreated.Team.Id));

        using var deletedDetail = await owner.GetAsync(
            $"/api/v1/teams/{created.Team.Id:D}");

        await AssertProblemAsync(
            deletedDetail,
            HttpStatusCode.NotFound);

        using var session = await owner.GetAsync(
            "/api/v1/auth/session");

        Assert.Equal(HttpStatusCode.OK, session.StatusCode);

        using var repeated = await DeleteSelectedTeamAsync(
            owner,
            created.Team.Id,
            token);

        await AssertProblemAsync(
            repeated,
            HttpStatusCode.NotFound);

        Assert.Equal(after, await ReadCountsAsync());
    }

    [Theory]
    [InlineData(TeamRole.Coach)]
    [InlineData(TeamRole.Viewer)]
    public async Task CurrentNonOwner_CannotDeleteDespiteOwnerClaim(
        TeamRole role)
    {
        using var client = await CreateSignedInClientAsync(
            providerRole: "Owner");

        var userId = _currentUserId;
        var created = await CreateOrganizationAsync(client);

        await using (var database = CreateContext())
        {
            var changed = await database.TeamMemberships
                .Where(membership =>
                    membership.TeamId == created.Team.Id
                    && membership.UserId == userId)
                .ExecuteUpdateAsync(setters =>
                    setters.SetProperty(
                        membership => membership.Role,
                        role));

            Assert.Equal(1, changed);
        }

        var before = await ReadCountsAsync();
        var token = await ReadCsrfTokenAsync(client);

        using var response = await DeleteSelectedTeamAsync(
            client,
            created.Team.Id,
            token);

        await AssertProblemAsync(response, HttpStatusCode.Forbidden);
        Assert.Equal(before, await ReadCountsAsync());

        await AssertDeletionTargetIntactAsync(created);

        Assert.Equal(
            role.ToString(),
            (await ReadTeamDetailAsync(client, created.Team.Id)).Role);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Owner_CannotDeleteForeignOrMissingTeam(
        bool missing)
    {
        using var first = await CreateSignedInClientAsync(
            providerRole: "Owner");

        var firstCreated = await CreateOrganizationAsync(first);

        using var second = await CreateSignedInClientAsync(
            subject: Guid.NewGuid().ToString("N"));

        var secondCreated = await CreateOrganizationAsync(second);
        var targetId = missing
            ? Guid.NewGuid()
            : secondCreated.Team.Id;

        var before = await ReadCountsAsync();
        var token = await ReadCsrfTokenAsync(first);

        using var response = await DeleteSelectedTeamAsync(
            first,
            targetId,
            token);

        await AssertProblemAsync(response, HttpStatusCode.NotFound);
        Assert.Equal(before, await ReadCountsAsync());

        await AssertDeletionTargetIntactAsync(firstCreated);
        await AssertDeletionTargetIntactAsync(secondCreated);
    }

    [Theory]
    [InlineData(OrganizationRole.Owner)]
    [InlineData(OrganizationRole.Administrator)]
    [InlineData(OrganizationRole.Member)]
    public async Task OrganizationRoleAlone_CannotDeleteTeam(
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

        var before = await ReadCountsAsync();
        var token = await ReadCsrfTokenAsync(organizationMember);

        using var response = await DeleteSelectedTeamAsync(
            organizationMember,
            created.Team.Id,
            token);

        await AssertProblemAsync(response, HttpStatusCode.NotFound);
        Assert.Equal(before, await ReadCountsAsync());

        await AssertDeletionTargetIntactAsync(created);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("invalid-token")]
    public async Task DeleteWithoutValidCsrf_PreservesTeam(
        string? token)
    {
        using var client = await CreateSignedInClientAsync();
        var created = await CreateOrganizationAsync(client);

        await ReadCsrfTokenAsync(client);
        var before = await ReadCountsAsync();

        using var response = await DeleteSelectedTeamAsync(
            client,
            created.Team.Id,
            token);

        await AssertProblemAsync(response, HttpStatusCode.BadRequest);
        Assert.Equal(before, await ReadCountsAsync());

        await AssertDeletionTargetIntactAsync(created);
    }

    [Fact]
    public async Task DeleteWithAnotherBrowsersCsrf_PreservesTeam()
    {
        using var first = await CreateSignedInClientAsync();
        var created = await CreateOrganizationAsync(first);

        using var second = await CreateSignedInClientAsync();

        var firstToken = await ReadCsrfTokenAsync(first);
        await ReadCsrfTokenAsync(second);

        var before = await ReadCountsAsync();

        using var response = await DeleteSelectedTeamAsync(
            second,
            created.Team.Id,
            firstToken);

        await AssertProblemAsync(response, HttpStatusCode.BadRequest);
        Assert.Equal(before, await ReadCountsAsync());

        await AssertDeletionTargetIntactAsync(created);
    }

    [Fact]
    public async Task RemovedMembership_CannotDeletePreviouslyVisibleTeam()
    {
        using var client = await CreateSignedInClientAsync();
        var userId = _currentUserId;
        var created = await CreateOrganizationAsync(client);

        await using (var database = CreateContext())
        {
            var removed = await database.TeamMemberships
                .Where(membership =>
                    membership.TeamId == created.Team.Id
                    && membership.UserId == userId)
                .ExecuteDeleteAsync();

            Assert.Equal(1, removed);
        }

        var before = await ReadCountsAsync();
        var token = await ReadCsrfTokenAsync(client);

        using var response = await DeleteSelectedTeamAsync(
            client,
            created.Team.Id,
            token);

        await AssertProblemAsync(response, HttpStatusCode.NotFound);
        Assert.Equal(before, await ReadCountsAsync());

        await AssertDeletionTargetIntactAsync(
            created,
            expectedMemberships: 0);
    }

    [Fact]
    public async Task UnverifiedOwner_CanDeleteLastTeamAndKeepOrganization()
    {
        using var verified = await CreateSignedInClientAsync();
        var ownerId = _currentUserId;
        var created = await CreateOrganizationAsync(verified);

        using var unverified = await CreateSignedInClientAsync(
            emailVerified: false);

        var token = await ReadCsrfTokenAsync(unverified);

        using var response = await DeleteSelectedTeamAsync(
            unverified,
            created.Team.Id,
            token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await ReadTeamsAsync(unverified));

        await using var database = CreateContext();

        Assert.True(await database.Organizations.AnyAsync(
            organization => organization.Id == created.OrganizationId));

        Assert.True(await database.OrganizationMemberships.AnyAsync(
            membership =>
                membership.OrganizationId == created.OrganizationId
                && membership.UserId == ownerId));

        Assert.True(await database.Users.AnyAsync(
            user => user.Id == ownerId));

        Assert.False(await database.TeamMemberships.AnyAsync(
            membership => membership.TeamId == created.Team.Id));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FailureBeforeTeamDelete_RollsBackMembershipRemoval(
        bool expectedConflict)
    {
        using var client = await CreateSignedInClientAsync();
        var ownerId = _currentUserId;
        var created = await CreateOrganizationAsync(client);
        var before = await ReadCountsAsync();

        var interruption = new TeamDeleteInterruption(expectedConflict);

        var options = new DbContextOptionsBuilder<CalliqoDbContext>()
            .UseNpgsql(_fixture.ConnectionString)
            .AddInterceptors(interruption)
            .Options;

        await using (var database = new CalliqoDbContext(options))
        {
            var onboarding = new OrganizationOnboarding(
                database,
                TimeProvider.System);

            var settings = new TeamSettings(database, onboarding);

            if (expectedConflict)
            {
                var result = await settings.DeleteAsync(
                    ownerId,
                    created.Team.Id,
                    CancellationToken.None);

                Assert.Equal(DeleteTeamStatus.Conflict, result);
            }
            else
            {
                await Assert.ThrowsAsync<SimulatedTeamDeleteException>(
                    () => settings.DeleteAsync(
                        ownerId,
                        created.Team.Id,
                        CancellationToken.None));
            }
        }

        Assert.True(interruption.ReachedTeamDelete);
        Assert.Equal(before, await ReadCountsAsync());

        await AssertDeletionTargetIntactAsync(created);
    }

    private static async Task<HttpResponseMessage> DeleteSelectedTeamAsync(
        HttpClient client,
        Guid teamId,
        string? token,
        string query = "")
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Delete,
            $"/api/v1/teams/{teamId:D}{query}");

        if (token is not null)
        {
            request.Headers.Add("X-CSRF-TOKEN", token);
        }

        return await client.SendAsync(request);
    }

    private async Task AssertDeletionTargetIntactAsync(
        OrganizationCreatedResponse created,
        int expectedMemberships = 1)
    {
        await using var database = CreateContext();

        var team = await database.Teams
            .AsNoTracking()
            .SingleAsync(entry => entry.Id == created.Team.Id);

        Assert.Equal(created.Team.Name, team.Name);
        Assert.Equal(created.OrganizationId, team.OrganizationId);

        Assert.Equal(
            expectedMemberships,
            await database.TeamMemberships.CountAsync(
                membership => membership.TeamId == created.Team.Id));

        Assert.True(await database.Organizations.AnyAsync(
            organization => organization.Id == created.OrganizationId));
    }

    private sealed class SimulatedTeamDeleteException : Exception
    {
    }

    private sealed class TeamDeleteInterruption : DbCommandInterceptor
    {
        private readonly bool _expectedConflict;

        public bool ReachedTeamDelete { get; private set; }

        public TeamDeleteInterruption(bool expectedConflict)
        {
            _expectedConflict = expectedConflict;
        }

        public override ValueTask<InterceptionResult<int>>
            NonQueryExecutingAsync(
                DbCommand command,
                CommandEventData eventData,
                InterceptionResult<int> result,
                CancellationToken cancellationToken = default)
        {
            var sql = command.CommandText
                .Replace("\"", string.Empty)
                .TrimStart();

            if (sql.StartsWith(
                    "DELETE",
                    StringComparison.OrdinalIgnoreCase)
                && sql.Contains(
                    "organizations.teams",
                    StringComparison.Ordinal))
            {
                ReachedTeamDelete = true;

                if (_expectedConflict)
                {
                    throw new PostgresException(
                        "Simulated related-record conflict.",
                        "ERROR",
                        "ERROR",
                        PostgresErrorCodes.ForeignKeyViolation);
                }

                throw new SimulatedTeamDeleteException();
            }

            return ValueTask.FromResult(result);
        }
    }
}