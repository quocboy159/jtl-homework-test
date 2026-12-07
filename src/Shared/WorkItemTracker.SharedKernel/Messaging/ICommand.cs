namespace WorkItemTracker.SharedKernel.Messaging;

/// <summary>
/// A request to change the state of the system. Handled by exactly one <see cref="ICommandHandler{TCommand,TResponse}"/>.
/// </summary>
public interface ICommand<TResponse>;

public interface ICommandHandler<in TCommand, TResponse>
    where TCommand : ICommand<TResponse>
{
    Task<Results.Result<TResponse>> HandleAsync(TCommand command, CancellationToken cancellationToken);
}
