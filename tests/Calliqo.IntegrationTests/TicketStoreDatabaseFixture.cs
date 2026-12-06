using Calliqo.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Xunit;

namespace Calliqo.IntegrationTests;

public sealed class TicketStoreDatabaseFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres =
        new PostgreSqlBuilder("postgres:18.6")
            .WithDatabase("calliqo_session_tests")
            .WithUsername("session_test")
            .WithPassword("test-only-password")
            .Build();

    public string ConnectionString => _postgres.GetConnectionString();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();

        var options = new DbContextOptionsBuilder<CalliqoDbContext>()
            .UseNpgsql(ConnectionString)
            .Options;

        await using var database = new CalliqoDbContext(options);
        await database.Database.MigrateAsync();
    }

    public Task DisposeAsync() =>
        _postgres.DisposeAsync().AsTask();
}