namespace Calliqo.Api.Modules.Organizations.Domain;

public sealed class TeamMembership
{
    public Guid OrganizationId { get; set; }

    public Guid TeamId { get; set; }

    public Guid UserId { get; set; }

    public TeamRole Role { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }
}