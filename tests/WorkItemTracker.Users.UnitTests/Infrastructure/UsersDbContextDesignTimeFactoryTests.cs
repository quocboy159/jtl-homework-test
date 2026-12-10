using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using WorkItemTracker.Users.Infrastructure.Persistence;

namespace WorkItemTracker.Users.UnitTests.Infrastructure;

public sealed class UsersDbContextDesignTimeFactoryTests
{
    [Fact]
    public void CreateDbContext_UsesPostgreSqlWithEverythingInUsersSchema()
    {
        // Act
        using var context = new UsersDbContextDesignTimeFactory().CreateDbContext([]);

        // Assert
        context.Database.ProviderName.ShouldBe("Npgsql.EntityFrameworkCore.PostgreSQL");
        context.Model.GetDefaultSchema().ShouldBe("users");
        var relationalOptions = RelationalOptionsExtension.Extract(context.GetService<IDbContextOptions>());
        relationalOptions.MigrationsHistoryTableSchema.ShouldBe("users");
    }
}
