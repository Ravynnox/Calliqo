namespace Calliqo.Api.Modules.Organizations.Domain;

public sealed class Team
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public required string Name { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }
}