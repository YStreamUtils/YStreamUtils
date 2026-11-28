namespace YStreamUtils.Core.Events;

public interface IEventBus
{
    Action Subscribe(string eventKey, Func<object, CancellationToken, Task> handler, bool replayHistory = false);
    Action Subscribe<T>(string eventKey, Func<T, CancellationToken, Task> handler, bool replayHistory = false);
    Task PublishAsync(string eventKey, object? payload, CancellationToken cancellationToken = default);
}