using Calliqo.Api.Infrastructure.Persistence;
using Calliqo.Api.Modules.Identity.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace Calliqo.IntegrationTests;

public sealed class ApplicationUserPersistenceTests :
    IClassFixture<TicketStoreDatabaseFixture>
{
    private const string Issuer = "https://identity.example.test/";

    private readonly TicketStoreDatabaseFixture _fixture;

    public ApplicationUserPersistenceTests(
        TicketStoreDatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task User_PreservesInternalIdAndIdentityAcrossContexts()
    {
        var user = CreateUser(
            Issuer,
            Guid.NewGuid().ToString("N"));

        await using (var writer = CreateContext())
        {
            writer.Users.Add(user);

            await writer.SaveChangesAsync();
        }

        await using var reader = CreateContext();

        var saved = await reader.Users
            .AsNoTracking()
            .SingleAsync(entry => entry.Id == user.Id);

        Assert.NotEqual(Guid.Empty, saved.Id);
        Assert.Equal(user.Id, saved.Id);
        Assert.Equal(user.Issuer, saved.Issuer);
        Assert.Equal(user.Subject, saved.Subject);
        Assert.Equal(user.CreatedAtUtc, saved.CreatedAtUtc);
        Assert.False(saved.IsDisabled);
    }

    [Fact]
    public async Task DuplicateProviderIdentity_IsRejectedByDatabase()
    {
        var subject = Guid.NewGuid().ToString("N");
        var first = CreateUser(Issuer, subject);

        await using (var writer = CreateContext())
        {
            writer.Users.Add(first);

            await writer.SaveChangesAsync();
        }

        await using var duplicateWriter = CreateContext();

        duplicateWriter.Users.Add(CreateUser(Issuer, subject));

        var exception = await Assert.ThrowsAsync<DbUpdateException>(
            () => duplicateWriter.SaveChangesAsync());

        var postgresException =
            Assert.IsType<PostgresException>(exception.InnerException);

        Assert.Equal(
            PostgresErrorCodes.UniqueViolation,
            postgresException.SqlState);

        Assert.Equal(
            "ux_users_issuer_subject",
            postgresException.ConstraintName);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DifferentIssuerOrSubject_CreatesDistinctUsers(
        bool differentIssuer)
    {
        var subject = Guid.NewGuid().ToString("N");

        var first = CreateUser(Issuer, subject);

        var second = differentIssuer
            ? CreateUser(
                "https://another-identity.example.test/",
                subject)
            : CreateUser(
                Issuer,
                Guid.NewGuid().ToString("N"));

        await using (var writer = CreateContext())
        {
            writer.Users.AddRange(first, second);

            await writer.SaveChangesAsync();
        }

        await using var reader = CreateContext();

        var saved = await reader.Users
            .AsNoTracking()
            .Where(entry =>
                entry.Id == first.Id || entry.Id == second.Id)
            .ToListAsync();

        Assert.Equal(2, saved.Count);
        Assert.NotEqual(first.Id, second.Id);
    }

    private CalliqoDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<CalliqoDbContext>()
            .UseNpgsql(_fixture.ConnectionString)
            .Options;

        return new CalliqoDbContext(options);
    }

    private static ApplicationUser CreateUser(
        string issuer,
        string subject) =>
        new()
        {
            Id = Guid.NewGuid(),
            Issuer = issuer,
            Subject = subject,
            CreatedAtUtc = new DateTimeOffset(
                2026, 12, 6, 12, 0, 0, TimeSpan.Zero)
        };
}