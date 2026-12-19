namespace Calliqo.Api.Modules.Organizations.Contracts;

public sealed record CreateOrganizationRequest(
    string? OrganizationName,
    string? TeamName);

public sealed record TeamSummary(
    Guid Id,
    Guid OrganizationId,
    string OrganizationName,
    string Name,
    string Role);

public sealed record OrganizationCreatedResponse(
    Guid OrganizationId,
    TeamSummary Team);
    
public sealed record RenameTeamRequest(string? Name);