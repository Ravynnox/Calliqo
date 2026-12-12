using Calliqo.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Calliqo.Api.Modules.Identity.Application;

public sealed class UserSessionRevocation
{
    private readonly CalliqoDbContext _database;

    public UserSessionRevocation(CalliqoDbContext database)
    {
        _database = database;
    }

    public Task<int> RevokeAllAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException(
                "A user ID is required.",
                nameof(userId));
        }

        return _database.Users
            .Where(user => user.Id == userId)
            .ExecuteUpdateAsync(
                updates => updates.SetProperty(
                    user => user.SessionVersion,
                    user => user.SessionVersion + 1),
                cancellationToken);
    }
}