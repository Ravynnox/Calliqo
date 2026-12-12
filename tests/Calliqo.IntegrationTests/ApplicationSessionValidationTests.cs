using System.Net;
using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using Calliqo.Api.Infrastructure.Authentication;
using Calliqo.Api.Infrastructure.Persistence;
using Calliqo.Api.Modules.Identity.Application;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Calliqo.IntegrationTests;

public sealed class ApplicationSessionValidationTests :
    IClassFixture<TicketStoreDatabaseFixture>,
    IDisposable
{
    private const string Issuer = "https://identity.example.test/";

    private static readonly Uri BaseAddress = new("https://localhost");

    private readonly string _subject = Guid.NewGuid().ToString("N");
    private readonly TicketStoreDatabaseFixture _fixture;
    private readonly CalliqoApiFactory _rootFactory = new();
    private readonly WebApplicationFactory<Program> _factory;

    private Guid _userId;

    public ApplicationSessionValidationTests(
        TicketStoreDatabaseFixture fixture)
    {
        _fixture = fixture;

        _factory = _rootFactory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, configuration) =>
            {
                configuration.AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["ConnectionStrings:Calliqo"] =
                            fixture.ConnectionString
                    });
            }));
    }

    [Fact]
    public async Task EnabledMatchingUser_CanUseExistingSession()
    {
        using var client = await CreateSignedInClientAsync();

        using var response = await client.GetAsync(
            "/api/v1/auth/session");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        Assert.Equal(
            _userId.ToString("D"),
            document.RootElement.GetProperty("userId").GetString());
    }

    [Fact]
    public async Task DisabledUser_RejectsAndRemovesExistingSession()
    {
        var originalCookies = new CookieContainer();

        using var originalBrowser = await CreateSignedInClientAsync(
            cookies: originalCookies);

        var copiedCookies = new CookieContainer();

        foreach (Cookie cookie in originalCookies.GetCookies(BaseAddress))
        {
            copiedCookies.SetCookies(
                BaseAddress,
                $"{cookie.Name}={cookie.Value}; Path=/; Secure; HttpOnly");
        }

        using var copiedBrowser = _factory.CreateDefaultClient(
            BaseAddress,
            new CookieContainerHandler(copiedCookies));

        using (var before = await copiedBrowser.GetAsync(
            "/api/v1/auth/session"))
        {
            Assert.Equal(HttpStatusCode.OK, before.StatusCode);
        }

        await using (var database = CreateContext())
        {
            await database.Users
                .Where(user => user.Id == _userId)
                .ExecuteUpdateAsync(updates =>
                    updates.SetProperty(user => user.IsDisabled, true));
        }

        using (var rejected = await originalBrowser.GetAsync(
            "/api/v1/auth/session"))
        {
            Assert.Equal(
                HttpStatusCode.Unauthorized,
                rejected.StatusCode);

            Assert.Null(rejected.Headers.Location);
        }

        await using (var database = CreateContext())
        {
            Assert.Equal(
                0,
                await database.AuthenticationSessions.CountAsync(
                    session => session.Issuer == Issuer
                        && session.Subject == _subject));

            await database.Users
                .Where(user => user.Id == _userId)
                .ExecuteUpdateAsync(updates =>
                    updates.SetProperty(user => user.IsDisabled, false));
        }

        // This browser still holds the original copied cookie.
        // Re-enabling the account must not recreate its removed session.
        using var afterReenable = await copiedBrowser.GetAsync(
            "/api/v1/auth/session");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            afterReenable.StatusCode);
    }

    [Fact]
    public async Task MissingUser_ExistingSessionIsRejected()
    {
        using var client = await CreateSignedInClientAsync();

        await using (var database = CreateContext())
        {
            await database.Users
                .Where(user => user.Id == _userId)
                .ExecuteDeleteAsync();
        }

        using var response = await client.GetAsync(
            "/api/v1/auth/session");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Null(response.Headers.Location);
    }

    [Fact]
    public async Task RevokeAll_RejectsBothBrowsersButPreservesOtherUsers()
    {
        using var firstBrowser = await CreateSignedInClientAsync();
        using var secondBrowser = await CreateSignedInClientAsync();

        var revokedUserId = _userId;

        using var otherUser = await CreateSignedInClientAsync(
            subject: Guid.NewGuid().ToString("N"));

        foreach (var browser in new[] { firstBrowser, secondBrowser })
        {
            using var before = await browser.GetAsync(
                "/api/v1/auth/session");

            Assert.Equal(HttpStatusCode.OK, before.StatusCode);
        }

        Assert.Equal(1, await RevokeSessionsAsync(revokedUserId));

        foreach (var browser in new[] { firstBrowser, secondBrowser })
        {
            using var after = await browser.GetAsync(
                "/api/v1/auth/session");

            Assert.Equal(HttpStatusCode.Unauthorized, after.StatusCode);
        }

        using var unaffected = await otherUser.GetAsync(
            "/api/v1/auth/session");

        Assert.Equal(HttpStatusCode.OK, unaffected.StatusCode);

        using var freshBrowser = await CreateSignedInClientAsync();

        Assert.Equal(revokedUserId, _userId);

        using var freshSession = await freshBrowser.GetAsync(
            "/api/v1/auth/session");

        Assert.Equal(HttpStatusCode.OK, freshSession.StatusCode);
    }

    [Fact]
    public async Task ConcurrentRevocations_DoNotLoseAnIncrement()
    {
        using var client = await CreateSignedInClientAsync();
        var userId = _userId;

        long originalVersion;

        await using (var database = CreateContext())
        {
            originalVersion = await database.Users
                .Where(user => user.Id == userId)
                .Select(user => user.SessionVersion)
                .SingleAsync();
        }

        var results = await Task.WhenAll(
            RevokeSessionsAsync(userId),
            RevokeSessionsAsync(userId));

        Assert.All(results, affected => Assert.Equal(1, affected));

        await using var reader = CreateContext();

        var currentVersion = await reader.Users
            .Where(user => user.Id == userId)
            .Select(user => user.SessionVersion)
            .SingleAsync();

        Assert.Equal(originalVersion + 2, currentVersion);

        using var response = await client.GetAsync(
            "/api/v1/auth/session");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task RevocationBeforeTicketStorage_RejectsTheOldVersion()
    {
        using var client = await CreateSignedInClientAsync(
            beforeCookieIssued: async () =>
            {
                Assert.Equal(1, await RevokeSessionsAsync(_userId));
            });

        using var response = await client.GetAsync(
            "/api/v1/auth/session");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task RevokingUnknownUser_DoesNotAffectExistingSession()
    {
        using var client = await CreateSignedInClientAsync();

        Assert.Equal(0, await RevokeSessionsAsync(Guid.NewGuid()));

        using var response = await client.GetAsync(
            "/api/v1/auth/session");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("malformed")]
    [InlineData("duplicate")]
    [InlineData("different-id")]
    [InlineData("different-issuer")]
    [InlineData("different-subject")]
    [InlineData("untrusted-issuer")]
    [InlineData("missing-version")]
    [InlineData("malformed-version")]
    [InlineData("duplicate-version")]
    [InlineData("stale-version")]
    [InlineData("untrusted-version")]
    public async Task InvalidIdentityBinding_IsRejected(string change)
    {
        using var client = await CreateSignedInClientAsync(
            changeIdentity: identity =>
            {
                switch (change)
                {
                    case "missing":
                        identity.RemoveClaim(
                            identity.FindFirst(CalliqoClaimTypes.UserId)!);
                        break;

                    case "malformed":
                        ReplaceClaim(
                            identity,
                            CalliqoClaimTypes.UserId,
                            "not-a-guid");
                        break;

                    case "duplicate":
                        identity.AddClaim(new Claim(
                            CalliqoClaimTypes.UserId,
                            _userId.ToString("D"),
                            ClaimValueTypes.String,
                            "Calliqo"));
                        break;

                    case "different-id":
                        ReplaceClaim(
                            identity,
                            CalliqoClaimTypes.UserId,
                            Guid.NewGuid().ToString("D"));
                        break;

                    case "different-issuer":
                        ReplaceClaim(
                            identity,
                            "iss",
                            "https://another-identity.example.test/");
                        break;

                    case "different-subject":
                        ReplaceClaim(
                            identity,
                            "sub",
                            "different-coach");
                        break;

                    case "untrusted-issuer":
                        ReplaceClaim(
                            identity,
                            CalliqoClaimTypes.UserId,
                            _userId.ToString("D"),
                            claimIssuer: Issuer);
                        break;

                    case "missing-version":
                        identity.RemoveClaim(
                            identity.FindFirst(CalliqoClaimTypes.SessionVersion)!);
                        break;

                    case "malformed-version":
                        ReplaceClaim(
                            identity,
                            CalliqoClaimTypes.SessionVersion,
                            "not-a-number");
                        break;

                    case "duplicate-version":
                        identity.AddClaim(new Claim(
                            CalliqoClaimTypes.SessionVersion,
                            identity.FindFirst(CalliqoClaimTypes.SessionVersion)!.Value,
                            ClaimValueTypes.String,
                            "Calliqo"));
                        break;

                    case "stale-version":
                        ReplaceClaim(
                            identity,
                            CalliqoClaimTypes.SessionVersion,
                            long.MaxValue.ToString(CultureInfo.InvariantCulture));
                        break;

                    case "untrusted-version":
                        ReplaceClaim(
                            identity,
                            CalliqoClaimTypes.SessionVersion,
                            identity.FindFirst(CalliqoClaimTypes.SessionVersion)!.Value,
                            claimIssuer: Issuer);
                        break;

                    default:
                        throw new ArgumentOutOfRangeException(
                            nameof(change));
                }
            });

        using var response = await client.GetAsync(
            "/api/v1/auth/session");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Null(response.Headers.Location);
    }

    private async Task<HttpClient> CreateSignedInClientAsync(
            CookieContainer? cookies = null,
            Action<ClaimsIdentity>? changeIdentity = null,
            string? subject = null,
            Func<Task>? beforeCookieIssued = null)
    {
        cookies ??= new CookieContainer();

        var client = _factory.CreateDefaultClient(
            BaseAddress,
            new CookieContainerHandler(cookies));

        await using var scope = _factory.Services.CreateAsyncScope();

        var context = new DefaultHttpContext
        {
            RequestServices = scope.ServiceProvider
        };

        context.Request.Scheme = "https";
        context.Request.Host = new HostString("localhost");

        var scheme = CookieAuthenticationDefaults.AuthenticationScheme;

        var identity = new ClaimsIdentity(
            [
                new Claim("iss", Issuer),
                new Claim("sub", subject ?? _subject),
                new Claim("name", "Test Coach"),
                new Claim("email_verified", "true")
            ],
            scheme,
            "name",
            "roles");

        var provisioner = scope.ServiceProvider
            .GetRequiredService<ApplicationUserProvisioner>();

        var user = await provisioner.GetOrCreateAsync(
            new ClaimsPrincipal(identity));

        _userId = user.Id;

        identity.AddClaim(new Claim(
            CalliqoClaimTypes.UserId,
            user.Id.ToString("D"),
            ClaimValueTypes.String,
            "Calliqo"));

        identity.AddClaim(new Claim(
            CalliqoClaimTypes.SessionVersion,
            user.SessionVersion.ToString(CultureInfo.InvariantCulture),
            ClaimValueTypes.String,
            "Calliqo"));

        changeIdentity?.Invoke(identity);

        if (beforeCookieIssued is not null)
        {
            await beforeCookieIssued();
        }
        
                await context.SignInAsync(
                    scheme,
                    new ClaimsPrincipal(identity),
                    new AuthenticationProperties
                    {
                        IsPersistent = false,
                        AllowRefresh = false,
                        ExpiresUtc = DateTimeOffset.UtcNow.AddMinutes(5)
                    });

        Assert.True(context.Response.Headers.ContainsKey("Set-Cookie"));

        foreach (var header in context.Response.Headers.SetCookie)
        {
            if (header is not null)
            {
                cookies.SetCookies(BaseAddress, header);
            }
        }

        return client;
    }

    private CalliqoDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<CalliqoDbContext>()
            .UseNpgsql(_fixture.ConnectionString)
            .Options;

        return new CalliqoDbContext(options);
    }

    private static void ReplaceClaim(
        ClaimsIdentity identity,
        string claimType,
        string value,
        string claimIssuer = "Calliqo")
    {
        foreach (var claim in identity.FindAll(claimType).ToArray())
        {
            identity.RemoveClaim(claim);
        }

        identity.AddClaim(new Claim(
            claimType,
            value,
            ClaimValueTypes.String,
            claimIssuer));
    }

    private async Task<int> RevokeSessionsAsync(Guid userId)
    {
        await using var scope = _factory.Services.CreateAsyncScope();

        var revocation = scope.ServiceProvider
            .GetRequiredService<UserSessionRevocation>();

        return await revocation.RevokeAllAsync(userId);
    }

    public void Dispose() => _rootFactory.Dispose();
}