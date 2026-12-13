using Calliqo.Api.Infrastructure.Persistence;
using Calliqo.Api.Modules.Identity.Domain;
using Calliqo.Api.Modules.Organizations.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace Calliqo.IntegrationTests;

public sealed class OrganizationBoundaryTests :
    IClassFixture<TicketStoreDatabaseFixture>
{
    private const string TeamConstraint =
        "FK_team_memberships_teams_organization_id_team_id";

    private const string OrganizationMembershipConstraint =
        "FK_team_memberships_organization_memberships_organization_id_u~";

    private readonly TicketStoreDatabaseFixture _fixture;

    public OrganizationBoundaryTests(
        TicketStoreDatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Membership_CannotPairTeamWithAnotherOrganization()
    {
        var scenario = await SeedAsync();

        await using var writer = CreateContext();

        writer.TeamMemberships.Add(new TeamMembership
        {
            OrganizationId = scenario.OrganizationId,
            TeamId = scenario.OtherTeamId,
            UserId = scenario.UserId,
            Role = TeamRole.Viewer,
            CreatedAtUtc = DateTimeOffset.UtcNow
        });

        await AssertConstraintViolationAsync(
            () => writer.SaveChangesAsync(),
            TeamConstraint);

        await AssertOriginalMembershipAsync(scenario);
    }

    [Fact]
    public async Task Membership_RequiresMatchingOrganizationMembership()
    {
        var scenario = await SeedAsync();

        await using var writer = CreateContext();

        writer.TeamMemberships.Add(new TeamMembership
        {
            OrganizationId = scenario.OtherOrganizationId,
            TeamId = scenario.OtherTeamId,
            UserId = scenario.UserId,
            Role = TeamRole.Viewer,
            CreatedAtUtc = DateTimeOffset.UtcNow
        });

        await AssertConstraintViolationAsync(
            () => writer.SaveChangesAsync(),
            OrganizationMembershipConstraint);

        await AssertOriginalMembershipAsync(scenario);
    }

    [Fact]
    public async Task MembershipUpdate_CannotChangeTheTeamsOrganization()
    {
        var scenario = await SeedAsync(
            includeOtherOrganizationMembership: true);

        await using var writer = CreateContext();

        var membership = await writer.TeamMemberships.SingleAsync(
            entry =>
                entry.TeamId == scenario.TeamId
                && entry.UserId == scenario.UserId);

        membership.OrganizationId = scenario.OtherOrganizationId;

        await AssertConstraintViolationAsync(
            () => writer.SaveChangesAsync(),
            TeamConstraint);

        await AssertOriginalMembershipAsync(scenario);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ReferencedParent_CannotBeDeleted(
        bool deleteTeam)
    {
        var scenario = await SeedAsync();

        await using var writer = CreateContext();

        if (deleteTeam)
        {
            var team = await writer.Teams.SingleAsync(
                entry => entry.Id == scenario.TeamId);

            writer.Teams.Remove(team);
        }
        else
        {
            var organizationMembership =
                await writer.OrganizationMemberships.SingleAsync(
                    entry =>
                        entry.OrganizationId == scenario.OrganizationId
                        && entry.UserId == scenario.UserId);

            writer.OrganizationMemberships.Remove(
                organizationMembership);
        }

        await AssertConstraintViolationAsync(
            () => writer.SaveChangesAsync(),
            deleteTeam
                ? TeamConstraint
                : OrganizationMembershipConstraint,
            PostgresErrorCodes.RestrictViolation);

        await AssertOriginalMembershipAsync(scenario);
    }

    [Fact]
    public async Task DeletingUnreferencedTeam_PreservesOtherMemberships()
    {
        var scenario = await SeedAsync();

        await using (var writer = CreateContext())
        {
            var team = await writer.Teams.SingleAsync(
                entry => entry.Id == scenario.OtherTeamId);

            writer.Teams.Remove(team);

            Assert.Equal(1, await writer.SaveChangesAsync());
        }

        await AssertOriginalMembershipAsync(scenario);

        await using var reader = CreateContext();

        Assert.False(
            await reader.Teams.AnyAsync(
                entry => entry.Id == scenario.OtherTeamId));

        Assert.True(
            await reader.Organizations.AnyAsync(
                entry => entry.Id == scenario.OtherOrganizationId));
    }

    private async Task<Scenario> SeedAsync(
        bool includeOtherOrganizationMembership = false)
    {
        var scenario = new Scenario(
            UserId: Guid.NewGuid(),
            OrganizationId: Guid.NewGuid(),
            OtherOrganizationId: Guid.NewGuid(),
            TeamId: Guid.NewGuid(),
            OtherTeamId: Guid.NewGuid());

        var now = DateTimeOffset.UtcNow;

        await using var writer = CreateContext();

        writer.AddRange(
            new ApplicationUser
            {
                Id = scenario.UserId,
                Issuer = "https://identity.example.test/",
                Subject = scenario.UserId.ToString("N"),
                CreatedAtUtc = now
            },
            new Organization
            {
                Id = scenario.OrganizationId,
                Name = "First Organization",
                CreatedAtUtc = now
            },
            new Organization
            {
                Id = scenario.OtherOrganizationId,
                Name = "Other Organization",
                CreatedAtUtc = now
            },
            new Team
            {
                Id = scenario.TeamId,
                OrganizationId = scenario.OrganizationId,
                Name = "First Team",
                CreatedAtUtc = now
            },
            new Team
            {
                Id = scenario.OtherTeamId,
                OrganizationId = scenario.OtherOrganizationId,
                Name = "Other Team",
                CreatedAtUtc = now
            },
            new OrganizationMembership
            {
                OrganizationId = scenario.OrganizationId,
                UserId = scenario.UserId,
                Role = OrganizationRole.Owner,
                CreatedAtUtc = now
            },
            new TeamMembership
            {
                OrganizationId = scenario.OrganizationId,
                TeamId = scenario.TeamId,
                UserId = scenario.UserId,
                Role = TeamRole.Owner,
                CreatedAtUtc = now
            });

        if (includeOtherOrganizationMembership)
        {
            writer.OrganizationMemberships.Add(
                new OrganizationMembership
                {
                    OrganizationId = scenario.OtherOrganizationId,
                    UserId = scenario.UserId,
                    Role = OrganizationRole.Member,
                    CreatedAtUtc = now
                });
        }

        await writer.SaveChangesAsync();

        return scenario;
    }

    private async Task AssertOriginalMembershipAsync(
        Scenario scenario)
    {
        await using var reader = CreateContext();

        var memberships = await reader.TeamMemberships
            .AsNoTracking()
            .Where(entry => entry.UserId == scenario.UserId)
            .ToListAsync();

        var saved = Assert.Single(memberships);

        Assert.Equal(scenario.OrganizationId, saved.OrganizationId);
        Assert.Equal(scenario.TeamId, saved.TeamId);
        Assert.Equal(scenario.UserId, saved.UserId);
        Assert.Equal(TeamRole.Owner, saved.Role);

        Assert.True(
            await reader.Teams.AnyAsync(
                entry =>
                    entry.Id == scenario.TeamId
                    && entry.OrganizationId == scenario.OrganizationId));

        Assert.True(
            await reader.OrganizationMemberships.AnyAsync(
                entry =>
                    entry.OrganizationId == scenario.OrganizationId
                    && entry.UserId == scenario.UserId));
    }

    private static async Task AssertConstraintViolationAsync(
    Func<Task> action,
    string expectedConstraint,
    string expectedSqlState = PostgresErrorCodes.ForeignKeyViolation)
    {
        var exception = await Assert.ThrowsAsync<DbUpdateException>(
            action);

        var postgresException =
            Assert.IsType<PostgresException>(exception.InnerException);

        Assert.Equal(
            expectedSqlState,
            postgresException.SqlState);

        Assert.Equal(
            expectedConstraint,
            postgresException.ConstraintName);
    }

    private CalliqoDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<CalliqoDbContext>()
            .UseNpgsql(_fixture.ConnectionString)
            .Options;

        return new CalliqoDbContext(options);
    }

    private sealed record Scenario(
        Guid UserId,
        Guid OrganizationId,
        Guid OtherOrganizationId,
        Guid TeamId,
        Guid OtherTeamId);
}