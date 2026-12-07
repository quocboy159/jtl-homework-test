using ErrorOr;
using Microsoft.EntityFrameworkCore;

namespace Modules.Shipments.Features.Extensions;

// Replaces a MediatR TransactionBehavior for the few handlers that call SaveChangesAsync more than once.
// One SaveChangesAsync is already atomic: those handlers need nothing.
internal static class TransactionExtensions
{
    public static Task<ErrorOr<T>> ExecuteInTransactionAsync<T>(
        this DbContext context,
        Func<CancellationToken, Task<ErrorOr<T>>> operation,
        CancellationToken cancellationToken)
    {
        // Works with and without EnableRetryOnFailure: a retrying strategy rejects
        // user-initiated transactions that are not wrapped in strategy.ExecuteAsync.
        var strategy = context.Database.CreateExecutionStrategy();

        return strategy.ExecuteAsync(async ct =>
        {
            await using var transaction = await context.Database.BeginTransactionAsync(ct);

            var result = await operation(ct);
            if (result.IsError)
            {
                await transaction.RollbackAsync(ct);
                return result;
            }

            await transaction.CommitAsync(ct);
            return result;
        }, cancellationToken);
    }
}
