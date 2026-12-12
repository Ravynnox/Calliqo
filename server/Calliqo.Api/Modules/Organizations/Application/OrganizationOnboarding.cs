using Calliqo.Api.Infrastructure.Persistence;
using Calliqo.Api.Modules.Organizations.Contracts;
using Calliqo.Api.Modules.Organizations.Domain;
using Microsoft.EntityFrameworkCore;

namespace Calliqo.Api.Modules.Organizations.Application;

public sealed class OrganizationOnboarding
{
    private readonly CalliqoDbContext _database;
    private readonly TimeProvider _timeProvider;

    public OrganizationOnboarding(
        CalliqoDbContext database,
        TimeProvider timeProvider)
    {
        _database = database;
        _timeProvider = timeProvider;
    }

    public async Task<OrganizationCreatedResponse> CreateAsync(
        Guid userId,
        string organizationName,
        string teamName,
        CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();

        var organization = new Organization
        {
            Id = Guid.NewGuid(),
            Name = organizationName.Trim(),
            CreatedAtUtc = now
        };

        var team = new Team
        {
            Id = Guid.NewGuid(),
            OrganizationId = organization.Id,
            Name = teamName.Trim(),
            CreatedAtUtc = now
        };

        var organizationMembership = new OrganizationMembership
        {
            OrganizationId = organization.Id,
            UserId = userId,
            Role = OrganizationRole.Owner,
            CreatedAtUtc = now
        };

        var teamMembership = new TeamMembership
        {
            OrganizationId = organization.Id,
            TeamId = team.Id,
            UserId = userId,
            Role = TeamRole.Owner,
            CreatedAtUtc = now
        };

        _database.AddRange(
            organization,
            team,
            organizationMembership,
            teamMembership);

        await _database.SaveChangesAsync(cancellationToken);

        return new OrganizationCreatedResponse(
            organization.Id,
            new TeamSummary(
                team.Id,
                organization.Id,
                organization.Name,
                team.Name,
                TeamRole.Owner.ToString()));
    }

    public Task<TeamSummary[]> ListTeamsAsync(
        Guid userId,
        CancellationToken cancellationToken) =>
        ReadTeamsAsync(userId, null, cancellationToken);

    public async Task<TeamSummary?> GetTeamAsync(
        Guid userId,
        Guid teamId,
        CancellationToken cancellationToken)
    {
        var teams = await ReadTeamsAsync(
            userId,
            teamId,
            cancellationToken);

        return teams.SingleOrDefault();
    }

    private async Task<TeamSummary[]> ReadTeamsAsync(
        Guid userId,
        Guid? teamId,
        CancellationToken cancellationToken)
    {
        var memberships = _database.TeamMemberships
            .AsNoTracking()
            .Where(membership =>
                membership.UserId == userId
                && (membership.Role == TeamRole.Owner
                    || membership.Role == TeamRole.Coach
                    || membership.Role == TeamRole.Viewer));

        if (teamId is { } selectedTeamId)
        {
            memberships = memberships.Where(
                membership => membership.TeamId == selectedTeamId);
        }

        var query =
            from membership in memberships
            join team in _database.Teams
                on new
                {
                    membership.OrganizationId,
                    membership.TeamId
                }
                equals new
                {
                    team.OrganizationId,
                    TeamId = team.Id
                }
            join organization in _database.Organizations
                on team.OrganizationId equals organization.Id
            join organizationMembership in _database.OrganizationMemberships
                on new
                {
                    membership.OrganizationId,
                    membership.UserId
                }
                equals new
                {
                    organizationMembership.OrganizationId,
                    organizationMembership.UserId
                }
            select new
            {
                team.Id,
                team.OrganizationId,
                OrganizationName = organization.Name,
                team.Name,
                membership.Role
            };

        var rows = await query
            .OrderBy(row => row.Name)
            .ThenBy(row => row.Id)
            .ToListAsync(cancellationToken);

        return rows.Select(row => new TeamSummary(
            row.Id,
            row.OrganizationId,
            row.OrganizationName,
            row.Name,
            row.Role.ToString())).ToArray();
    }
}