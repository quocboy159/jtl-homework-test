using System.Reflection;
using Microsoft.Extensions.DependencyInjection;

namespace Modules.Common.Features.Events;

// Same semantics as MediatR's default ForeachAwaitPublisher: handlers run one after another,
// in registration order, in the caller's scope, and the first exception stops the rest.
public sealed class EventPublisher(IServiceProvider serviceProvider) : IEventPublisher
{
    private static readonly MethodInfo PublishTyped = typeof(EventPublisher)
        .GetMethods()
        .Single(m => m is { Name: nameof(PublishAsync), IsGenericMethodDefinition: true });

    public async Task PublishAsync<TEvent>(TEvent @event, CancellationToken cancellationToken)
        where TEvent : IEvent
    {
        foreach (var handler in serviceProvider.GetServices<IEventHandler<TEvent>>())
        {
            await handler.HandleAsync(@event, cancellationToken);
        }
    }

    // For events held as IEvent (a list of domain events on an entity): dispatch by runtime type,
    // like MediatR's Publish(object) did. A generic call with TEvent = IEvent finds no handlers.
    public Task PublishAsync(IEvent @event, CancellationToken cancellationToken)
        => (Task)PublishTyped.MakeGenericMethod(@event.GetType()).Invoke(this, [@event, cancellationToken])!;
}
