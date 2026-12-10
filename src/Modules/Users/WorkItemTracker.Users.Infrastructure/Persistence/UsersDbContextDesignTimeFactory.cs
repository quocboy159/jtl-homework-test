using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace WorkItemTracker.Users.Infrastructure.Persistence;

/// <summary>
/// Lets <c>dotnet ef migrations add</c> build the context from this project alone, so the host needs no
/// design package. Creating a migration never connects, so the connection string only names the provider's target.
/// </summary>
internal sealed class UsersDbContextDesignTimeFactory : IDesignTimeDbContextFactory<UsersDbContext>
{
    public UsersDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<UsersDbContext>();
        UsersInfrastructureExtensions.UsePostgreSql(options, "Host=localhost;Database=work_item_tracker");

        return new UsersDbContext(options.Options);
    }
}
