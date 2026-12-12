namespace Calliqo.Api.Modules.Organizations.Domain;

public sealed class OrganizationMembership
{
    public Guid OrganizationId { get; set; }

    public Guid UserId { get; set; }

    public OrganizationRole Role { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }
}