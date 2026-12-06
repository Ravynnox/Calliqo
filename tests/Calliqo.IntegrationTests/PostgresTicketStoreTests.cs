using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Calliqo.Api.Infrastructure.Authentication;
using Calliqo.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace Calliqo.IntegrationTests;

public sealed class PostgresTicketStoreTests :
    IClassFixture<TicketStoreDatabaseFixture>,
    IDisposable
{
    private const string Issuer = "https://identity.example.test/";

    private readonly string _subject = Guid.NewGuid().ToString("N");
    private readonly ManualTimeProvider _clock = new();
    private readonly IDataProtectionProvider _protection =
        new EphemeralDataProtectionProvider();

    private readonly ServiceProvider _services;
    private readonly PostgresTicketStore _store;

    public PostgresTicketStoreTests(TicketStoreDatabaseFixture fixture)
    {
        _services = BuildServices(fixture.ConnectionString);
        _store = CreateStore();
    }

    [Fact]
    public async Task Ticket_CanBeRecoveredByAnotherStoreInstance()
    {
        var ticket = CreateTicket();
        var key = await _store.StoreAsync(ticket);

        var anotherStore = CreateStore();
        var recovered = await anotherStore.RetrieveAsync(key);

        Assert.NotNull(recovered);
        Assert.Equal(
            _subject,
            recovered.Principal.FindFirst("sub")?.Value);
        Assert.Equal(
            Issuer,
            recovered.Principal.FindFirst("iss")?.Value);
        Assert.Equal(
            ticket.Properties.ExpiresUtc,
            recovered.Properties.ExpiresUtc);

        var row = await ReadSession(key);

        Assert.NotEqual(key, row.SessionKeyHash);
        Assert.NotEmpty(row.ProtectedTicket);
    }

    [Fact]
    public async Task RemovedSession_CannotBeRetrievedOrRenewed()
    {
        var key = await _store.StoreAsync(CreateTicket());

        Assert.NotNull(await _store.RetrieveAsync(key));

        await _store.RemoveAsync(key);
        await _store.RenewAsync(key, CreateTicket());

        Assert.Null(await _store.RetrieveAsync(key));

        // Repeating removal is safe.
        await _store.RemoveAsync(key);
    }

    [Fact]
    public async Task ExpiredSession_CannotBeRetrievedOrRenewed()
    {
        var key = await _store.StoreAsync(CreateTicket());

        _clock.Advance(TimeSpan.FromHours(8));

        Assert.Null(await _store.RetrieveAsync(key));

        // A new ticket must not revive an expired session.
        await _store.RenewAsync(key, CreateTicket());

        Assert.Null(await _store.RetrieveAsync(key));
    }

    [Fact]
    public async Task Renewal_UpdatesClaimsWithoutExtendingAbsoluteExpiry()
    {
        var initialTicket = CreateTicket();
        var originalExpiry = initialTicket.Properties.ExpiresUtc;
        var key = await _store.StoreAsync(initialTicket);

        _clock.Advance(TimeSpan.FromHours(1));

        var updatedTicket = CreateTicket();
        updatedTicket.Principal.Identities.Single().AddClaim(
            new Claim("test-marker", "renewed"));

        await _store.RenewAsync(key, updatedTicket);

        var recovered = await _store.RetrieveAsync(key);

        Assert.NotNull(recovered);
        Assert.Equal(
            originalExpiry,
            recovered.Properties.ExpiresUtc);
        Assert.Equal(
            "renewed",
            recovered.Principal.FindFirst("test-marker")?.Value);

        _clock.Advance(TimeSpan.FromHours(7));

        Assert.Null(await _store.RetrieveAsync(key));
    }

    [Fact]
    public async Task Renewal_CannotSwitchTheSessionIdentity()
    {
        var key = await _store.StoreAsync(CreateTicket());

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _store.RenewAsync(
                key,
                CreateTicket(subject: "different-coach")));

        var recovered = await _store.RetrieveAsync(key);

        Assert.NotNull(recovered);
        Assert.Equal(
            _subject,
            recovered.Principal.FindFirst("sub")?.Value);
    }

    [Fact]
    public async Task DifferentProtectionKeys_CannotReadTheTicket()
    {
        var key = await _store.StoreAsync(CreateTicket());

        var differentlyKeyedStore = CreateStore(
            new EphemeralDataProtectionProvider());

        Assert.Null(await differentlyKeyedStore.RetrieveAsync(key));
        Assert.NotNull(await _store.RetrieveAsync(key));
    }

    [Fact]
    public async Task ProtectedPayload_CannotBeMovedToAnotherSession()
    {
        // Both sessions have the same identity, so identity checks alone
        // would not detect a swapped payload.
        var firstKey = await _store.StoreAsync(CreateTicket());
        var secondKey = await _store.StoreAsync(CreateTicket());

        var firstSession = await ReadSession(firstKey);
        var secondHash = HashKey(secondKey);
        var copiedPayload = firstSession.ProtectedTicket;

        await using (var scope = _services.CreateAsyncScope())
        {
            var database = scope.ServiceProvider
                .GetRequiredService<CalliqoDbContext>();

            await database.AuthenticationSessions
                .Where(entry => entry.SessionKeyHash == secondHash)
                .ExecuteUpdateAsync(updates => updates.SetProperty(
                    entry => entry.ProtectedTicket,
                    copiedPayload));
        }

        Assert.Null(await _store.RetrieveAsync(secondKey));
        Assert.NotNull(await _store.RetrieveAsync(firstKey));
    }

    [Fact]
    public async Task UnavailableDatabase_DoesNotReturnAnIdentity()
    {
        var key = await _store.StoreAsync(CreateTicket());

        Assert.NotNull(await _store.RetrieveAsync(key));

        using var unavailableServices = BuildServices(
            "Host=127.0.0.1;Port=1;Database=unavailable;" +
            "Username=test;Password=test;Timeout=1;Pooling=false");

        var unavailableStore = new PostgresTicketStore(
            unavailableServices.GetRequiredService<IServiceScopeFactory>(),
            _protection,
            _clock);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => unavailableStore.RetrieveAsync(key));

        Assert.IsAssignableFrom<NpgsqlException>(exception.InnerException);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Store_RejectsMissingOrExpiredExpiry(bool expired)
    {
        var ticket = CreateTicket();

        ticket.Properties.ExpiresUtc = expired
            ? _clock.GetUtcNow()
            : null;

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _store.StoreAsync(ticket));
    }

    [Fact]
    public async Task Cleanup_DeletesOnlyExpiredSessions()
    {
        await ClearTestSessionsAsync();

        var expiredTicket = CreateTicket();
        expiredTicket.Properties.ExpiresUtc =
            _clock.GetUtcNow().AddMinutes(1);

        var expiredKey = await _store.StoreAsync(expiredTicket);

        _clock.Advance(TimeSpan.FromMinutes(1));

        var activeKey = await _store.StoreAsync(CreateTicket());

        var deleted = await _store.DeleteExpiredAsync();

        Assert.Equal(1, deleted);
        Assert.Null(await _store.RetrieveAsync(expiredKey));
        Assert.NotNull(await _store.RetrieveAsync(activeKey));

        await using var scope = _services.CreateAsyncScope();

        var database = scope.ServiceProvider
            .GetRequiredService<CalliqoDbContext>();

        var remaining = await database.AuthenticationSessions
            .AsNoTracking()
            .SingleAsync();

        Assert.Equal(HashKey(activeKey), remaining.SessionKeyHash);
        Assert.Equal(0, await _store.DeleteExpiredAsync());
    }

    [Fact]
    public async Task Cleanup_LimitsEachBatch()
    {
        await ClearTestSessionsAsync();

        for (var index = 0; index < 3; index++)
        {
            var ticket = CreateTicket();
            ticket.Properties.ExpiresUtc =
                _clock.GetUtcNow().AddMinutes(1);

            await _store.StoreAsync(ticket);
        }

        _clock.Advance(TimeSpan.FromMinutes(1));

        var activeKey = await _store.StoreAsync(CreateTicket());

        Assert.Equal(
            2,
            await _store.DeleteExpiredAsync(batchSize: 2));

        await using (var scope = _services.CreateAsyncScope())
        {
            var database = scope.ServiceProvider
                .GetRequiredService<CalliqoDbContext>();

            var now = _clock.GetUtcNow();

            var remainingExpired = await database.AuthenticationSessions
                .CountAsync(entry => entry.ExpiresAtUtc <= now);

            Assert.Equal(1, remainingExpired);
        }

        Assert.Equal(
            1,
            await _store.DeleteExpiredAsync(batchSize: 2));

        Assert.Equal(
            0,
            await _store.DeleteExpiredAsync(batchSize: 2));

        Assert.NotNull(await _store.RetrieveAsync(activeKey));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(1001)]
    public async Task Cleanup_RejectsInvalidBatchSize(int batchSize)
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => _store.DeleteExpiredAsync(batchSize));
    }

    private async Task ClearTestSessionsAsync()
    {
        // This class uses a disposable PostgreSQL test container.
        await using var scope = _services.CreateAsyncScope();

        var database = scope.ServiceProvider
            .GetRequiredService<CalliqoDbContext>();

        await database.AuthenticationSessions.ExecuteDeleteAsync();
    }

    private PostgresTicketStore CreateStore(
        IDataProtectionProvider? protection = null) =>
        new(
            _services.GetRequiredService<IServiceScopeFactory>(),
            protection ?? _protection,
            _clock);

    private AuthenticationTicket CreateTicket(string? subject = null)
    {
        var identity = new ClaimsIdentity(
            [
                new Claim("iss", Issuer),
                new Claim("sub", subject ?? _subject),
                new Claim("name", "Test Coach")
            ],
            CookieAuthenticationDefaults.AuthenticationScheme,
            "name",
            "roles");

        return new AuthenticationTicket(
            new ClaimsPrincipal(identity),
            new AuthenticationProperties
            {
                IssuedUtc = _clock.GetUtcNow(),
                ExpiresUtc = _clock.GetUtcNow().AddHours(8)
            },
            CookieAuthenticationDefaults.AuthenticationScheme);
    }

    private async Task<AuthenticationSession> ReadSession(string key)
    {
        var keyHash = HashKey(key);

        await using var scope = _services.CreateAsyncScope();

        var database = scope.ServiceProvider
            .GetRequiredService<CalliqoDbContext>();

        return await database.AuthenticationSessions
            .AsNoTracking()
            .SingleAsync(entry => entry.SessionKeyHash == keyHash);
    }

    private static ServiceProvider BuildServices(string connectionString)
    {
        var services = new ServiceCollection();

        services.AddLogging();
        services.AddDbContext<CalliqoDbContext>(options =>
            options.UseNpgsql(connectionString));

        return services.BuildServiceProvider(
            new ServiceProviderOptions
            {
                ValidateScopes = true
            });
    }

    private static string HashKey(string key) =>
        Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(key)));

    public void Dispose() => _services.Dispose();

    private sealed class ManualTimeProvider : TimeProvider
    {
        private DateTimeOffset _utcNow =
            new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _utcNow;

        public void Advance(TimeSpan duration)
        {
            _utcNow = _utcNow.Add(duration);
        }
    }
}