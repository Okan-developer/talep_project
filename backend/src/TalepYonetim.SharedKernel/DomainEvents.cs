namespace TalepYonetim.SharedKernel;

/// <summary>Something that happened in a module, published in-process (docs/architecture.md, Communication rules).</summary>
public interface IDomainEvent;

/// <summary>Reacts to <typeparamref name="TEvent"/> inside the publisher's transaction (see <see cref="ModuleTransaction"/>).</summary>
public interface IDomainEventSubscriber<in TEvent>
    where TEvent : IDomainEvent
{
    Task HandleAsync(TEvent domainEvent, CancellationToken cancellationToken);
}

/// <summary>
/// Calls every registered handler of an event, one after the other, in the caller's scope. A handler
/// that throws stops the publish and the exception reaches the caller, whose transaction is then
/// rolled back with everything the handlers wrote.
/// </summary>
public sealed class DomainEventPublisher(IServiceProvider services)
{
    public async Task PublishAsync<TEvent>(TEvent domainEvent, CancellationToken cancellationToken)
        where TEvent : IDomainEvent
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        var handlers = services.GetService(typeof(IEnumerable<IDomainEventSubscriber<TEvent>>)) as IEnumerable<IDomainEventSubscriber<TEvent>>;
        foreach (var handler in handlers ?? [])
        {
            await handler.HandleAsync(domainEvent, cancellationToken);
        }
    }
}
