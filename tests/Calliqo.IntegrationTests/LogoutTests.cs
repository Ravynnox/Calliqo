using System.Net;
using System.Security.Claims;
using System.Xml.Linq;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace Calliqo.IntegrationTests;

public sealed class LogoutTests : IClassFixture<CalliqoApiFactory>
{
    private static readonly Uri BaseAddress = new("https://localhost");
    private readonly CalliqoApiFactory _factory;

    public LogoutTests(CalliqoApiFactory factory)
    {
        _factory = factory;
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
        using var client = CreateSignedInClient();

        await ReadRequestToken(client);

        using var session = await client.GetAsync("/api/v1/auth/session");

        Assert.Equal(HttpStatusCode.OK, session.StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("invalid-token")]
    public async Task Logout_WithoutValidToken_PreservesSession(string? token)
    {
        using var client = CreateSignedInClient();

        // Establish an antiforgery cookie before testing the request token.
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
        using var firstBrowser = CreateSignedInClient();
        using var secondBrowser = CreateSignedInClient();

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
        using var client = CreateSignedInClient();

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

    private HttpClient CreateSignedInClient()
    {
        var cookies = new CookieContainer();

        var client = _factory.CreateDefaultClient(
            BaseAddress,
            new CookieContainerHandler(cookies));

        var scheme = CookieAuthenticationDefaults.AuthenticationScheme;

        var options = _factory.Services
            .GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(scheme);

        var identity = new ClaimsIdentity(
            [
                new Claim("sub", "test-coach"),
                new Claim("name", "Test Coach"),
                new Claim("sid", "test-auth0-session")
            ],
            scheme,
            "name",
            "roles");

        var now = DateTimeOffset.UtcNow;

        var ticket = new AuthenticationTicket(
            new ClaimsPrincipal(identity),
            new AuthenticationProperties
            {
                IssuedUtc = now,
                ExpiresUtc = now.AddMinutes(5)
            },
            scheme);

        cookies.Add(
            BaseAddress,
            new Cookie(
                options.Cookie.Name!,
                options.TicketDataFormat.Protect(ticket),
                "/")
            {
                Secure = true,
                HttpOnly = true
            });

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
}