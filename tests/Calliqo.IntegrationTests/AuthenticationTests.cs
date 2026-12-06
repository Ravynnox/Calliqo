using System.Net;
using System.Text.Json;
using System.Security.Claims;
using Calliqo.Api.Infrastructure.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Xunit;

namespace Calliqo.IntegrationTests;

public sealed class AuthenticationTests : IClassFixture<CalliqoApiFactory>
{
    private readonly CalliqoApiFactory _factory;

    public AuthenticationTests(CalliqoApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Session_WithoutCookie_ReturnsUnauthorizedProblemDetails()
    {
        using var client = CreateClient();
        client.DefaultRequestHeaders.Accept.ParseAdd("application/json");

        using var response = await client.GetAsync("/api/v1/auth/session");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Null(response.Headers.Location);
        Assert.Equal(
            "application/problem+json",
            response.Content.Headers.ContentType?.MediaType);

        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        Assert.Equal(401, document.RootElement.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(
            document.RootElement.GetProperty("traceId").GetString()));
    }

    [Fact]
    public async Task Login_StartsAuthorizationCodeFlowWithPkce()
    {
        using var client = CreateClient();

        using var response = await client.GetAsync("/auth/login");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.NotNull(response.Headers.Location);

        var redirect = response.Headers.Location!;
        Assert.Equal("https", redirect.Scheme);
        Assert.Equal("identity.example.test", redirect.Host);
        Assert.Equal("/authorize", redirect.AbsolutePath);

        var query = QueryHelpers.ParseQuery(redirect.Query);

        Assert.Equal("test-client", query["client_id"].ToString());
        Assert.Equal("code", query["response_type"].ToString());
        Assert.Equal(
            "https://localhost/signin-oidc",
            query["redirect_uri"].ToString());

        Assert.Equal("S256", query["code_challenge_method"].ToString());
        Assert.False(string.IsNullOrWhiteSpace(
            query["code_challenge"].ToString()));
        Assert.False(string.IsNullOrWhiteSpace(
            query["state"].ToString()));
        Assert.False(string.IsNullOrWhiteSpace(
            query["nonce"].ToString()));
    }

    [Fact]
    public void OidcClaimMapping_PreservesIssuerAndSubjectForSessionStorage()
    {
        const string issuer = "https://identity.example.test/";

        // Model the principal already produced by ID-token validation.
        var identity = new ClaimsIdentity(
            [
                new Claim("iss", issuer),
            new Claim("sub", "test-coach")
            ],
            AuthenticationExtensions.Auth0Scheme);

        var options = _factory.Services
            .GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>()
            .Get(AuthenticationExtensions.Auth0Scheme);

        using var userData = JsonDocument.Parse("{}");

        foreach (var action in options.ClaimActions)
        {
            action.Run(userData.RootElement, identity, issuer);
        }

        Assert.Equal(issuer, identity.FindFirst("iss")?.Value);
        Assert.Equal("test-coach", identity.FindFirst("sub")?.Value);
    }

    private HttpClient CreateClient() =>
        _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });
}