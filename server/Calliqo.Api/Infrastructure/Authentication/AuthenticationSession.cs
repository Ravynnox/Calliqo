namespace Calliqo.Api.Infrastructure.Authentication;

public sealed class AuthenticationSession
{
    public required string SessionKeyHash { get; set; }

    public required byte[] ProtectedTicket { get; set; }

    public required string Issuer { get; set; }

    public required string Subject { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }

    public DateTimeOffset ExpiresAtUtc { get; set; }
}