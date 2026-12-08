using System.Net;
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

    [Theory]
    [InlineData("missing")]
    [InlineData("malformed")]
    [InlineData("duplicate")]
    [InlineData("different-id")]
    [InlineData("different-issuer")]
    [InlineData("different-subject")]
    [InlineData("untrusted-issuer")]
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
        Action<ClaimsIdentity>? changeIdentity = null)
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
                new Claim("sub", _subject),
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

        changeIdentity?.Invoke(identity);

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

    public void Dispose() => _rootFactory.Dispose();
}