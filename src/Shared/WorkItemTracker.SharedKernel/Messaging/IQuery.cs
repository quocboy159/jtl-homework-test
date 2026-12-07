namespace WorkItemTracker.SharedKernel.Messaging;

/// <summary>
/// A request to read data without changing state. Handled by exactly one <see cref="IQueryHandler{TQuery,TResponse}"/>.
/// </summary>
public interface IQuery<TResponse>;

public interface IQueryHandler<in TQuery, TResponse>
    where TQuery : IQuery<TResponse>
{
    Task<Results.Result<TResponse>> HandleAsync(TQuery query, CancellationToken cancellationToken);
}
