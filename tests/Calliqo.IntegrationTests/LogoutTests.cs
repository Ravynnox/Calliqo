using System.Globalization;
using System.Net;
using System.Security.Claims;
using System.Xml.Linq;
using Calliqo.Api.Infrastructure.Authentication;
using Calliqo.Api.Infrastructure.Persistence;
using Calliqo.Api.Modules.Identity.Application;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Calliqo.IntegrationTests;

public sealed class LogoutTests :
    IClassFixture<TicketStoreDatabaseFixture>,
    IDisposable
{
    private static readonly Uri BaseAddress = new("https://localhost");

    private readonly CalliqoApiFactory _rootFactory = new();
    private readonly WebApplicationFactory<Program> _factory;

    public LogoutTests(TicketStoreDatabaseFixture fixture)
    {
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
    public async Task Confirmation_WithoutSession_ReturnsUnauthorized()
    {
        using var client = _factory.CreateDefaultClient(BaseAddress);

        using var response = await client.GetAsync("/auth/logout");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Null(response.Headers.Location);
    }

    [Fact]
    public async Task Confirmation_DoesNotSignOut()
    {
        using var client = await CreateSignedInClientAsync();

        await ReadRequestToken(client);

        using var session = await client.GetAsync(
            "/api/v1/auth/session");

        Assert.Equal(HttpStatusCode.OK, session.StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("invalid-token")]
    public async Task Logout_WithoutValidToken_PreservesSession(
        string? token)
    {
        using var client = await CreateSignedInClientAsync();

        await ReadRequestToken(client);

        using var content = token is null ? null : CreateForm(token);

        using var response = await client.PostAsync(
            "/auth/logout",
            content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null(response.Headers.Location);
        Assert.Equal(
            "application/problem+json",
            response.Content.Headers.ContentType?.MediaType);

        using var session = await client.GetAsync(
            "/api/v1/auth/session");

        Assert.Equal(HttpStatusCode.OK, session.StatusCode);
    }

    [Fact]
    public async Task Logout_WithAnotherBrowsersToken_PreservesSession()
    {
        using var firstBrowser = await CreateSignedInClientAsync();
        using var secondBrowser = await CreateSignedInClientAsync();

        var firstToken = await ReadRequestToken(firstBrowser);
        await ReadRequestToken(secondBrowser);

        using var content = CreateForm(firstToken);

        using var response = await secondBrowser.PostAsync(
            "/auth/logout",
            content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null(response.Headers.Location);

        using var session = await secondBrowser.GetAsync(
            "/api/v1/auth/session");

        Assert.Equal(HttpStatusCode.OK, session.StatusCode);
    }

    [Fact]
    public async Task Logout_WithValidToken_ClearsCookieAndRedirectsToProvider()
    {
        using var client = await CreateSignedInClientAsync();

        var token = await ReadRequestToken(client);

        using var content = CreateForm(token);

        using var response = await client.PostAsync(
            "/auth/logout",
            content);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.NotNull(response.Headers.Location);

        var redirect = response.Headers.Location!;

        Assert.Equal("https", redirect.Scheme);
        Assert.Equal("identity.example.test", redirect.Host);
        Assert.Equal("/oidc/logout", redirect.AbsolutePath);

        var query = QueryHelpers.ParseQuery(redirect.Query);

        Assert.Equal("test-client", query["client_id"].ToString());
        Assert.Equal(
            "test-auth0-session",
            query["logout_hint"].ToString());
        Assert.Equal(
            "https://localhost/signout-callback-oidc",
            query["post_logout_redirect_uri"].ToString());
        Assert.False(string.IsNullOrWhiteSpace(
            query["state"].ToString()));

        using var session = await client.GetAsync(
            "/api/v1/auth/session");

        Assert.Equal(HttpStatusCode.Unauthorized, session.StatusCode);
    }

    [Fact]
    public async Task CopiedCookie_IsRejectedAfterOriginalBrowserLogsOut()
    {
        var originalCookies = new CookieContainer();

        using var originalBrowser = await CreateSignedInClientAsync(
            cookies: originalCookies);

        // Copy the session cookie before obtaining an antiforgery token.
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

        using (var beforeLogout = await copiedBrowser.GetAsync(
            "/api/v1/auth/session"))
        {
            Assert.Equal(HttpStatusCode.OK, beforeLogout.StatusCode);
        }

        var token = await ReadRequestToken(originalBrowser);

        using var content = CreateForm(token);

        using var logout = await originalBrowser.PostAsync(
            "/auth/logout",
            content);

        Assert.Equal(HttpStatusCode.Redirect, logout.StatusCode);

        using var afterLogout = await copiedBrowser.GetAsync(
            "/api/v1/auth/session");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            afterLogout.StatusCode);
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("POST")]
    public async Task LogoutAll_WithoutSession_ReturnsUnauthorized(
        string method)
    {
        using var client = _factory.CreateDefaultClient(BaseAddress);

        using var request = new HttpRequestMessage(
            new HttpMethod(method),
            "/auth/logout-all");

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Null(response.Headers.Location);
    }

    [Fact]
    public async Task LogoutAll_ConfirmationDoesNotRevokeSessions()
    {
        using var first = await CreateSignedInClientAsync();
        using var second = await CreateSignedInClientAsync();

        var before = await ReadUserStateAsync();

        await ReadRequestToken(first, "/auth/logout-all");

        var after = await ReadUserStateAsync();

        Assert.Equal(before.Version, after.Version);

        foreach (var browser in new[] { first, second })
        {
            using var response = await browser.GetAsync(
                "/api/v1/auth/session");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("invalid-token")]
    public async Task LogoutAll_InvalidTokenPreservesSessions(
        string? token)
    {
        using var first = await CreateSignedInClientAsync();
        using var second = await CreateSignedInClientAsync();

        await ReadRequestToken(first, "/auth/logout-all");

        var before = await ReadUserStateAsync();

        using var content = token is null ? null : CreateForm(token);

        using var response = await first.PostAsync(
            "/auth/logout-all",
            content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null(response.Headers.Location);
        Assert.Equal(
            "application/problem+json",
            response.Content.Headers.ContentType?.MediaType);

        var after = await ReadUserStateAsync();

        Assert.Equal(before.Version, after.Version);

        foreach (var browser in new[] { first, second })
        {
            using var session = await browser.GetAsync(
                "/api/v1/auth/session");

            Assert.Equal(HttpStatusCode.OK, session.StatusCode);
        }
    }

    [Fact]
    public async Task LogoutAll_AnotherBrowsersTokenPreservesSessions()
    {
        using var first = await CreateSignedInClientAsync();
        using var second = await CreateSignedInClientAsync();

        var firstToken = await ReadRequestToken(
            first,
            "/auth/logout-all");

        await ReadRequestToken(second, "/auth/logout-all");

        var before = await ReadUserStateAsync();

        using var content = CreateForm(firstToken);

        using var response = await second.PostAsync(
            "/auth/logout-all",
            content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null(response.Headers.Location);

        var after = await ReadUserStateAsync();

        Assert.Equal(before.Version, after.Version);

        foreach (var browser in new[] { first, second })
        {
            using var session = await browser.GetAsync(
                "/api/v1/auth/session");

            Assert.Equal(HttpStatusCode.OK, session.StatusCode);
        }
    }

    [Fact]
    public async Task LogoutAll_RevokesOnlyTheAuthenticatedUsersSessions()
    {
        var originalCookies = new CookieContainer();

        using var first = await CreateSignedInClientAsync(
            cookies: originalCookies);

        using var second = await CreateSignedInClientAsync();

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

        var otherSubject = Guid.NewGuid().ToString("N");

        using var otherUser = await CreateSignedInClientAsync(
            subject: otherSubject);

        var actorBefore = await ReadUserStateAsync();
        var otherBefore = await ReadUserStateAsync(otherSubject);

        foreach (var browser in new[] { first, second, copiedBrowser })
        {
            using var before = await browser.GetAsync(
                "/api/v1/auth/session");

            Assert.Equal(HttpStatusCode.OK, before.StatusCode);
        }

        var token = await ReadRequestToken(
            first,
            "/auth/logout-all");

        // A submitted target must not override the authenticated caller.
        using var content = new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token,
                ["userId"] = otherBefore.Id.ToString("D")
            });

        using var response = await first.PostAsync(
            $"/auth/logout-all?userId={otherBefore.Id:D}",
            content);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.NotNull(response.Headers.Location);

        var redirect = response.Headers.Location!;

        Assert.Equal("https", redirect.Scheme);
        Assert.Equal("identity.example.test", redirect.Host);
        Assert.Equal("/oidc/logout", redirect.AbsolutePath);

        var actorAfter = await ReadUserStateAsync();
        var otherAfter = await ReadUserStateAsync(otherSubject);

        Assert.Equal(actorBefore.Version + 1, actorAfter.Version);
        Assert.Equal(otherBefore.Version, otherAfter.Version);

        foreach (var browser in new[] { first, second, copiedBrowser })
        {
            using var session = await browser.GetAsync(
                "/api/v1/auth/session");

            Assert.Equal(
                HttpStatusCode.Unauthorized,
                session.StatusCode);
        }

        using var unaffected = await otherUser.GetAsync(
            "/api/v1/auth/session");

        Assert.Equal(HttpStatusCode.OK, unaffected.StatusCode);
    }

    private async Task<HttpClient> CreateSignedInClientAsync(
        CookieContainer? cookies = null,
        string subject = "test-coach")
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
                new Claim("iss", "https://identity.example.test/"),
                new Claim("sub", subject),
                new Claim("name", "Test Coach"),
                new Claim("sid", "test-auth0-session")
            ],
            scheme,
            "name",
            "roles");

        var provisioner = scope.ServiceProvider
            .GetRequiredService<ApplicationUserProvisioner>();

        var user = await provisioner.GetOrCreateAsync(
            new ClaimsPrincipal(identity));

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

    private static async Task<string> ReadRequestToken(
        HttpClient client,
        string path = "/auth/logout")
    {
        using var response = await client.GetAsync(path);

        response.EnsureSuccessStatusCode();

        Assert.True(response.Headers.CacheControl?.NoStore == true);

        var document = XDocument.Parse(
            await response.Content.ReadAsStringAsync());

        var input = document.Descendants("input").Single(
            element => element.Attribute("name")?.Value ==
                "__RequestVerificationToken");

        return input.Attribute("value")!.Value;
    }

    private async Task<(Guid Id, long Version)> ReadUserStateAsync(
        string subject = "test-coach")
    {
        await using var scope = _factory.Services.CreateAsyncScope();

        var database = scope.ServiceProvider
            .GetRequiredService<CalliqoDbContext>();

        var user = await database.Users
            .AsNoTracking()
            .SingleAsync(user =>
                user.Issuer == "https://identity.example.test/"
                && user.Subject == subject);

        return (user.Id, user.SessionVersion);
    }

    private static FormUrlEncodedContent CreateForm(string token) =>
        new(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token
        });

    public void Dispose() => _rootFactory.Dispose();
}