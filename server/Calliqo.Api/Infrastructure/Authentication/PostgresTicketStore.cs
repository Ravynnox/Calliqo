using System.Security.Cryptography;
using System.Text;
using Calliqo.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace Calliqo.Api.Infrastructure.Authentication;

public sealed class PostgresTicketStore : ITicketStore
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IDataProtector _ticketProtector;
    private readonly TimeProvider _timeProvider;

    public PostgresTicketStore(
        IServiceScopeFactory scopeFactory,
        IDataProtectionProvider dataProtectionProvider,
        TimeProvider timeProvider)
    {
        _scopeFactory = scopeFactory;
        _ticketProtector = dataProtectionProvider.CreateProtector(
            "Calliqo.AuthenticationTickets.v1");
        _timeProvider = timeProvider;
    }

    public Task<string> StoreAsync(AuthenticationTicket ticket) =>
        StoreAsync(ticket, CancellationToken.None);

    public Task<AuthenticationTicket?> RetrieveAsync(string key) =>
        RetrieveAsync(key, CancellationToken.None);

    public Task RenewAsync(string key, AuthenticationTicket ticket) =>
        RenewAsync(key, ticket, CancellationToken.None);

    public Task RemoveAsync(string key) =>
        RemoveAsync(key, CancellationToken.None);

    public async Task<string> StoreAsync(
        AuthenticationTicket ticket,
        CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();

        var expiresAtUtc = ticket.Properties.ExpiresUtc
            ?? throw new InvalidOperationException(
                "Authentication tickets must have an expiration.");

        if (expiresAtUtc <= now)
        {
            throw new InvalidOperationException(
                "An expired authentication ticket cannot be stored.");
        }

        var key = Convert.ToHexString(
            RandomNumberGenerator.GetBytes(32));

        var keyHash = HashKey(key);

        var session = new AuthenticationSession
        {
            SessionKeyHash = keyHash,
            ProtectedTicket = ProtectTicket(keyHash, ticket),
            Issuer = RequiredClaim(ticket, "iss"),
            Subject = RequiredClaim(ticket, "sub"),
            CreatedAtUtc = now,
            ExpiresAtUtc = expiresAtUtc.ToUniversalTime()
        };

        await using var scope = _scopeFactory.CreateAsyncScope();

        var database = scope.ServiceProvider
            .GetRequiredService<CalliqoDbContext>();

        database.AuthenticationSessions.Add(session);
        await database.SaveChangesAsync(cancellationToken);

        return key;
    }

    public async Task<AuthenticationTicket?> RetrieveAsync(
        string key,
        CancellationToken cancellationToken)
    {
        var keyHash = HashKey(key);
        var now = _timeProvider.GetUtcNow();

        await using var scope = _scopeFactory.CreateAsyncScope();

        var database = scope.ServiceProvider
            .GetRequiredService<CalliqoDbContext>();

        var session = await database.AuthenticationSessions
            .AsNoTracking()
            .SingleOrDefaultAsync(
                entry => entry.SessionKeyHash == keyHash
                    && entry.ExpiresAtUtc > now,
                cancellationToken);

        if (session is null)
        {
            return null;
        }

        AuthenticationTicket? ticket;

        try
        {
            var serializedTicket = _ticketProtector
                .CreateProtector(keyHash)
                .Unprotect(session.ProtectedTicket);

            ticket = TicketSerializer.Default.Deserialize(serializedTicket);
        }
        catch (CryptographicException)
        {
            return null;
        }

        if (ticket is null
            || ticket.Properties.ExpiresUtc is not { } ticketExpiry
            || ticketExpiry <= now)
        {
            return null;
        }

        if (ticket.Principal.FindFirst("iss")?.Value != session.Issuer
            || ticket.Principal.FindFirst("sub")?.Value != session.Subject)
        {
            return null;
        }

        if (ticketExpiry > session.ExpiresAtUtc)
        {
            ticket.Properties.ExpiresUtc = session.ExpiresAtUtc;
        }

        return ticket;
    }

    public async Task RenewAsync(
        string key,
        AuthenticationTicket ticket,
        CancellationToken cancellationToken)
    {
        var keyHash = HashKey(key);
        var now = _timeProvider.GetUtcNow();

        await using var scope = _scopeFactory.CreateAsyncScope();

        var database = scope.ServiceProvider
            .GetRequiredService<CalliqoDbContext>();

        var session = await database.AuthenticationSessions
            .AsNoTracking()
            .SingleOrDefaultAsync(
                entry => entry.SessionKeyHash == keyHash
                    && entry.ExpiresAtUtc > now,
                cancellationToken);

        if (session is null)
        {
            return;
        }

        if (RequiredClaim(ticket, "iss") != session.Issuer
            || RequiredClaim(ticket, "sub") != session.Subject)
        {
            throw new InvalidOperationException(
                "A session cannot be renewed for a different identity.");
        }

        var requestedExpiry =
            ticket.Properties.ExpiresUtc ?? session.ExpiresAtUtc;

        var expiresAtUtc = requestedExpiry < session.ExpiresAtUtc
            ? requestedExpiry
            : session.ExpiresAtUtc;

        if (expiresAtUtc <= now)
        {
            return;
        }

        ticket.Properties.ExpiresUtc = expiresAtUtc;

        var protectedTicket = ProtectTicket(keyHash, ticket);
        var originalExpiry = session.ExpiresAtUtc;

        await database.AuthenticationSessions
            .Where(entry => entry.SessionKeyHash == keyHash
                && entry.ExpiresAtUtc == originalExpiry
                && entry.ExpiresAtUtc > now)
            .ExecuteUpdateAsync(
                updates => updates
                    .SetProperty(
                        entry => entry.ProtectedTicket,
                        protectedTicket)
                    .SetProperty(
                        entry => entry.ExpiresAtUtc,
                        expiresAtUtc),
                cancellationToken);
    }

    public async Task RemoveAsync(
        string key,
        CancellationToken cancellationToken)
    {
        var keyHash = HashKey(key);

        await using var scope = _scopeFactory.CreateAsyncScope();

        var database = scope.ServiceProvider
            .GetRequiredService<CalliqoDbContext>();

        await database.AuthenticationSessions
            .Where(entry => entry.SessionKeyHash == keyHash)
            .ExecuteDeleteAsync(cancellationToken);
    }

    private byte[] ProtectTicket(
        string keyHash,
        AuthenticationTicket ticket) =>
        _ticketProtector
            .CreateProtector(keyHash)
            .Protect(TicketSerializer.Default.Serialize(ticket));

    public async Task<int> DeleteExpiredAsync(
    int batchSize = 500,
    CancellationToken cancellationToken = default)
    {
        if (batchSize is < 1 or > 1000)
        {
            throw new ArgumentOutOfRangeException(
                nameof(batchSize),
                "Batch size must be between 1 and 1000.");
        }

        var now = _timeProvider.GetUtcNow();

        await using var scope = _scopeFactory.CreateAsyncScope();

        var database = scope.ServiceProvider
            .GetRequiredService<CalliqoDbContext>();

        var expiredKeys = await database.AuthenticationSessions
            .Where(entry => entry.ExpiresAtUtc <= now)
            .OrderBy(entry => entry.ExpiresAtUtc)
            .ThenBy(entry => entry.SessionKeyHash)
            .Select(entry => entry.SessionKeyHash)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

        if (expiredKeys.Count == 0)
        {
            return 0;
        }

        return await database.AuthenticationSessions
            .Where(entry =>
                expiredKeys.Contains(entry.SessionKeyHash)
                && entry.ExpiresAtUtc <= now)
            .ExecuteDeleteAsync(cancellationToken);
    }

    private static string HashKey(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        return Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(key)));
    }

    private static string RequiredClaim(
        AuthenticationTicket ticket,
        string claimType)
    {
        var value = ticket.Principal.FindFirst(claimType)?.Value;

        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException(
                $"Authentication ticket requires claim '{claimType}'.");
        }

        return value;
    }
}