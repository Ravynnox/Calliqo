using System.Security.Claims;
using System.Globalization;
using Calliqo.Api.Infrastructure.Authentication;
using Calliqo.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace Calliqo.IntegrationTests;

public sealed class ApplicationUserSignInTests :
    IClassFixture<TicketStoreDatabaseFixture>,
    IDisposable
{
    private const string Issuer = "https://identity.example.test/";

    private readonly TicketStoreDatabaseFixture _fixture;
    private readonly CalliqoApiFactory _rootFactory = new();
    private readonly WebApplicationFactory<Program> _factory;

    public ApplicationUserSignInTests(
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
    public async Task RepeatedSignIn_ReusesUserDespiteChangedEmail()
    {
        var subject = Guid.NewGuid().ToString("N");

        var first = await RunCallbackAsync(CreatePrincipal(subject));

        var repeated = await RunCallbackAsync(CreatePrincipal(
            subject,
            email: "changed@example.test"));

        var userId = ReadUserId(first);

        Assert.Equal(userId, ReadUserId(repeated));

        await using var database = CreateContext();

        var saved = await database.Users
            .AsNoTracking()
            .SingleAsync(user =>
                user.Issuer == Issuer && user.Subject == subject);

        Assert.Equal(userId, saved.Id);
        Assert.False(saved.IsDisabled);
    }

    [Fact]
    public async Task ConcurrentSignIns_ResolveToOneUser()
    {
        // Initialize the host before starting concurrent callbacks.
        _ = _factory.Services;

        var subject = Guid.NewGuid().ToString("N");

        var results = await Task.WhenAll(
            RunCallbackAsync(CreatePrincipal(subject)),
            RunCallbackAsync(CreatePrincipal(subject)));

        Assert.Equal(ReadUserId(results[0]), ReadUserId(results[1]));

        await using var database = CreateContext();

        Assert.Equal(
            1,
            await database.Users.CountAsync(user =>
                user.Issuer == Issuer && user.Subject == subject));
    }

    [Fact]
    public async Task SameEmail_DoesNotMergeDifferentIdentities()
    {
        var first = await RunCallbackAsync(CreatePrincipal(
            Guid.NewGuid().ToString("N")));

        var second = await RunCallbackAsync(CreatePrincipal(
            Guid.NewGuid().ToString("N")));

        Assert.NotEqual(ReadUserId(first), ReadUserId(second));
    }

    [Fact]
    public async Task IncomingInternalId_IsReplacedWithDatabaseId()
    {
        var subject = Guid.NewGuid().ToString("N");
        var principal = CreatePrincipal(subject);
        var incomingId = Guid.NewGuid();

        principal.Identities.Single().AddClaim(new Claim(
            CalliqoClaimTypes.UserId,
            incomingId.ToString("D")));

        var result = await RunCallbackAsync(principal);

        var claim = Assert.Single(
            result.Principal!.FindAll(CalliqoClaimTypes.UserId));

        Assert.NotEqual(incomingId, ReadUserId(result));
        Assert.Equal("Calliqo", claim.Issuer);

        await using var database = CreateContext();

        var saved = await database.Users
            .AsNoTracking()
            .SingleAsync(user =>
                user.Issuer == Issuer && user.Subject == subject);

        Assert.Equal(saved.Id, ReadUserId(result));
    }

    [Fact]
    public async Task DisabledUser_NewSignInIsRejectedWithoutReenabling()
    {
        var subject = Guid.NewGuid().ToString("N");

        var first = await RunCallbackAsync(CreatePrincipal(subject));
        var userId = ReadUserId(first);

        await using (var database = CreateContext())
        {
            await database.Users
                .Where(user => user.Id == userId)
                .ExecuteUpdateAsync(updates =>
                    updates.SetProperty(user => user.IsDisabled, true));
        }

        var rejected = await RunCallbackAsync(CreatePrincipal(subject));

        Assert.True(rejected.Result?.Handled == true);
        Assert.Equal(
            StatusCodes.Status403Forbidden,
            rejected.HttpContext.Response.StatusCode);

        await using var reader = CreateContext();

        var saved = await reader.Users
            .AsNoTracking()
            .SingleAsync(user => user.Id == userId);

        Assert.True(saved.IsDisabled);
    }

    [Fact]
    public async Task IncomingSessionVersion_IsReplacedWithDatabaseVersion()
    {
        var subject = Guid.NewGuid().ToString("N");
        var principal = CreatePrincipal(subject);

        principal.Identities.Single().AddClaim(new Claim(
            CalliqoClaimTypes.SessionVersion,
            "999999",
            ClaimValueTypes.String,
            Issuer));

        var result = await RunCallbackAsync(principal);

        var claim = Assert.Single(
            result.Principal!.FindAll(CalliqoClaimTypes.SessionVersion));

        await using var database = CreateContext();

        var saved = await database.Users
            .AsNoTracking()
            .SingleAsync(user =>
                user.Issuer == Issuer && user.Subject == subject);

        Assert.Equal(
            saved.SessionVersion.ToString(CultureInfo.InvariantCulture),
            claim.Value);

        Assert.Equal("Calliqo", claim.Issuer);
    }

    [Theory]
    [InlineData("iss")]
    [InlineData("sub")]
    public async Task MissingIdentityClaim_IsRejected(string claimType)
    {
        var principal = CreatePrincipal(
            Guid.NewGuid().ToString("N"));

        var identity = principal.Identities.Single();

        identity.RemoveClaim(identity.FindFirst(claimType)!);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => RunCallbackAsync(principal));
    }

    private async Task<TicketReceivedContext> RunCallbackAsync(
        ClaimsPrincipal principal)
    {
        await using var scope = _factory.Services.CreateAsyncScope();

        var httpContext = new DefaultHttpContext
        {
            RequestServices = scope.ServiceProvider
        };

        httpContext.Request.Scheme = "https";
        httpContext.Request.Host = new HostString("localhost");

        var options = scope.ServiceProvider
            .GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>()
            .Get(AuthenticationExtensions.Auth0Scheme);

        var scheme = new AuthenticationScheme(
            AuthenticationExtensions.Auth0Scheme,
            null,
            typeof(OpenIdConnectHandler));

        var ticket = new AuthenticationTicket(
            principal,
            new AuthenticationProperties(),
            AuthenticationExtensions.Auth0Scheme);

        var context = new TicketReceivedContext(
            httpContext,
            scheme,
            options,
            ticket);

        await options.Events.TicketReceived(context);

        return context;
    }

    private CalliqoDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<CalliqoDbContext>()
            .UseNpgsql(_fixture.ConnectionString)
            .Options;

        return new CalliqoDbContext(options);
    }

    private static ClaimsPrincipal CreatePrincipal(
        string subject,
        string email = "coach@example.test") =>
        new(new ClaimsIdentity(
            [
                new Claim("iss", Issuer),
                new Claim("sub", subject),
                new Claim("email", email),
                new Claim("name", "Test Coach")
            ],
            AuthenticationExtensions.Auth0Scheme));

    private static Guid ReadUserId(TicketReceivedContext context) =>
        Guid.Parse(
            context.Principal!
                .FindFirst(CalliqoClaimTypes.UserId)!.Value);

    public void Dispose() => _rootFactory.Dispose();
}