namespace Calliqo.Api.Modules.Identity.Domain;

public sealed class ApplicationUser
{
    public Guid Id { get; set; }

    public required string Issuer { get; set; }

    public required string Subject { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }

    public bool IsDisabled { get; set; }
    
    public long SessionVersion { get; set; }
}