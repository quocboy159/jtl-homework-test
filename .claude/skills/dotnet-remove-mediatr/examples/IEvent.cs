namespace Modules.Common.Features.Events;

public interface IEvent;

public interface IEventHandler<in TEvent> where TEvent : IEvent
{
    Task HandleAsync(TEvent @event, CancellationToken cancellationToken);
}

public interface IEventPublisher
{
    Task PublishAsync<TEvent>(TEvent @event, CancellationToken cancellationToken) where TEvent : IEvent;

    Task PublishAsync(IEvent @event, CancellationToken cancellationToken);
}
