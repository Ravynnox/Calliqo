using Calliqo.Api.Infrastructure.Persistence;
using Calliqo.Api.Modules.Organizations.Contracts;
using Calliqo.Api.Modules.Organizations.Domain;
using Microsoft.EntityFrameworkCore;

namespace Calliqo.Api.Modules.Organizations.Application;

public enum RenameTeamStatus
{
    Renamed,
    NotFound,
    Forbidden
}

public sealed record RenameTeamResult(
    RenameTeamStatus Status,
    TeamSummary? Team = null);

public sealed class TeamSettings
{
    private readonly CalliqoDbContext _database;
    private readonly OrganizationOnboarding _onboarding;

    public TeamSettings(
        CalliqoDbContext database,
        OrganizationOnboarding onboarding)
    {
        _database = database;
        _onboarding = onboarding;
    }

    public async Task<RenameTeamResult> RenameAsync(
        Guid userId,
        Guid teamId,
        string name,
        CancellationToken cancellationToken)
    {
        var current = await _onboarding.GetTeamAsync(
            userId,
            teamId,
            cancellationToken);

        if (current is null)
        {
            return new RenameTeamResult(RenameTeamStatus.NotFound);
        }

        if (current.Role != nameof(TeamRole.Owner))
        {
            return new RenameTeamResult(RenameTeamStatus.Forbidden);
        }

        var trimmedName = name.Trim();

        var changed = await _database.Teams
            .Where(team =>
                team.Id == teamId
                && team.OrganizationId == current.OrganizationId
                && _database.TeamMemberships.Any(membership =>
                    membership.TeamId == team.Id
                    && membership.OrganizationId == team.OrganizationId
                    && membership.UserId == userId
                    && membership.Role == TeamRole.Owner)
                && _database.OrganizationMemberships.Any(membership =>
                    membership.OrganizationId == team.OrganizationId
                    && membership.UserId == userId))
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(
                    team => team.Name,
                    trimmedName),
                cancellationToken);

        if (changed == 0)
        {
            return new RenameTeamResult(RenameTeamStatus.NotFound);
        }

        return new RenameTeamResult(
            RenameTeamStatus.Renamed,
            current with { Name = trimmedName });
    }
}