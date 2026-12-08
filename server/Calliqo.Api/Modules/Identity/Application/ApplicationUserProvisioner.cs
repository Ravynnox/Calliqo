using System.Security.Claims;
using Calliqo.Api.Infrastructure.Persistence;
using Calliqo.Api.Modules.Identity.Domain;
using Microsoft.EntityFrameworkCore;

namespace Calliqo.Api.Modules.Identity.Application;

public sealed class ApplicationUserProvisioner
{
    private readonly CalliqoDbContext _database;
    private readonly TimeProvider _timeProvider;

    public ApplicationUserProvisioner(
        CalliqoDbContext database,
        TimeProvider timeProvider)
    {
        _database = database;
        _timeProvider = timeProvider;
    }

    public async Task<ApplicationUser> GetOrCreateAsync(
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (principal.Identity?.IsAuthenticated != true)
        {
            throw new InvalidOperationException(
                "User provisioning requires an authenticated identity.");
        }

        var issuer = RequiredClaim(principal, "iss", 512);
        var subject = RequiredClaim(principal, "sub", 255);

        var candidateId = Guid.NewGuid();
        var createdAtUtc = _timeProvider.GetUtcNow();

        await _database.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO identity.users
                (id, issuer, subject, created_at_utc, is_disabled)
            VALUES
                ({candidateId}, {issuer}, {subject}, {createdAtUtc}, false)
            ON CONFLICT (issuer, subject) DO NOTHING;
            """,
            cancellationToken);

        return await _database.Users
            .AsNoTracking()
            .SingleAsync(
                user => user.Issuer == issuer
                    && user.Subject == subject,
                cancellationToken);
    }

    private static string RequiredClaim(
        ClaimsPrincipal principal,
        string claimType,
        int maximumLength)
    {
        var claims = principal.FindAll(claimType).ToArray();

        if (claims.Length != 1
            || string.IsNullOrWhiteSpace(claims[0].Value)
            || claims[0].Value.Length > maximumLength)
        {
            throw new InvalidOperationException(
                $"Validated identity requires one valid '{claimType}' claim.");
        }

        return claims[0].Value;
    }
}