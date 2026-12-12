using System.Net;
using System.Globalization;
using System.Security.Claims;
using System.Xml.Linq;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Calliqo.Api.Infrastructure.Authentication;
using Calliqo.Api.Modules.Identity.Application;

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

        using var session = await client.GetAsync("/api/v1/auth/session");

        Assert.Equal(HttpStatusCode.OK, session.StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("invalid-token")]
    public async Task Logout_WithoutValidToken_PreservesSession(string? token)
    {
        using var client = await CreateSignedInClientAsync();

        await ReadRequestToken(client);

        using var content = token is null ? null : CreateForm(token);
        using var response = await client.PostAsync("/auth/logout", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null(response.Headers.Location);
        Assert.Equal(
            "application/problem+json",
            response.Content.Headers.ContentType?.MediaType);

        using var session = await client.GetAsync("/api/v1/auth/session");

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
            "/auth/logout", content);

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
        using var response = await client.PostAsync("/auth/logout", content);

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

        using var session = await client.GetAsync("/api/v1/auth/session");

        Assert.Equal(HttpStatusCode.Unauthorized, session.StatusCode);
    }

    [Fact]
    public async Task CopiedCookie_IsRejectedAfterOriginalBrowserLogsOut()
    {
        var originalCookies = new CookieContainer();

        using var originalBrowser =
            await CreateSignedInClientAsync(originalCookies);

        // Copy the session cookie before obtaining an antiforgery token.
        var copiedCookies = new CookieContainer();
        copiedCookies.SetCookies(
            BaseAddress,
            originalCookies.GetCookieHeader(BaseAddress));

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
            "/auth/logout", content);

        Assert.Equal(HttpStatusCode.Redirect, logout.StatusCode);

        using var afterLogout = await copiedBrowser.GetAsync(
            "/api/v1/auth/session");

        Assert.Equal(HttpStatusCode.Unauthorized, afterLogout.StatusCode);
    }

    private async Task<HttpClient> CreateSignedInClientAsync(
        CookieContainer? cookies = null)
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
                new Claim("sub", "test-coach"),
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

    private static async Task<string> ReadRequestToken(HttpClient client)
    {
        using var response = await client.GetAsync("/auth/logout");

        response.EnsureSuccessStatusCode();
        Assert.True(response.Headers.CacheControl?.NoStore == true);

        var document = XDocument.Parse(
            await response.Content.ReadAsStringAsync());

        var input = document.Descendants("input").Single(
            element => element.Attribute("name")?.Value ==
                "__RequestVerificationToken");

        return input.Attribute("value")!.Value;
    }

    private static FormUrlEncodedContent CreateForm(string token) =>
        new(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token
        });

    public void Dispose() => _rootFactory.Dispose();
}