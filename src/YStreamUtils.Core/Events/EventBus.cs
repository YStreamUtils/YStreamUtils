using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace YStreamUtils.Core.Events;

public class EventBus(ILogger<EventBus> logger) : IEventBus
{
    private const int MaxHistoryPerKey = 200;

    private readonly ConcurrentDictionary<string, TopicBucket> _topics = new();
    private readonly TopicBucket _superTopic = new(MaxHistoryPerKey);

    public Action Subscribe(string eventKey, Func<object, CancellationToken, Task> handler, bool replayHistory = false)
    {
        var bucket = eventKey == EventKey.All
            ? _superTopic
            : _topics.GetOrAdd(eventKey, _ => new TopicBucket(MaxHistoryPerKey));

        var snapshot = bucket.Subscribe(handler, replayHistory);
        ReplaySnapshot(handler, snapshot);

        return () => bucket.Unsubscribe(handler);
    }

    public Action Subscribe<T>(string eventKey, Func<T, CancellationToken, Task> handler, bool replayHistory = false)
    {
        return Subscribe(eventKey, WrappedHandler, replayHistory);

        Task WrappedHandler(object payload, CancellationToken token) => payload is T typed ? handler(typed, token) : Task.CompletedTask;
    }

    public async Task PublishAsync(string eventKey, object? payload, CancellationToken cancellationToken = default)
    {
        var fallbackPayload = payload ?? new EmptyStruct();
        List<Task> tasksToAwait = [];

        var superHandlers = _superTopic.RecordAndGetHandlers(fallbackPayload);
        tasksToAwait.AddRange(superHandlers.Select(handler => handler(fallbackPayload, cancellationToken)));

        if (eventKey != EventKey.All)
        {
            var bucket = _topics.GetOrAdd(eventKey, _ => new TopicBucket(MaxHistoryPerKey));
            var handlers = bucket.RecordAndGetHandlers(fallbackPayload);
            tasksToAwait.AddRange(handlers.Select(handler => handler(fallbackPayload, cancellationToken)));
        }

        if (tasksToAwait.Count > 0)
        {
            try
            {
                await Task.WhenAll(tasksToAwait);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "An error occurred while publishing event {EventKey}", eventKey);
                throw;
            }
        }
    }

    private void ReplaySnapshot(Func<object, CancellationToken, Task> handler, object[] snapshot)
    {
        if (snapshot.Length == 0) return;

        _ = Task.Run(async () =>
        {
            try
            {
                foreach (var item in snapshot)
                {
                    await handler(item, CancellationToken.None);
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "An error occurred while replaying event history");
            }
        });
    }

    private sealed class TopicBucket(int maxHistory)
    {
        private readonly Lock _lock = new();
        private readonly List<Func<object, CancellationToken, Task>> _handlers = [];
        private readonly Queue<object> _history = new(maxHistory);

        public object[] Subscribe(Func<object, CancellationToken, Task> handler, bool replayHistory)
        {
            lock (_lock)
            {
                object[] snapshot = replayHistory && _history.Count > 0 ? [.. _history] : [];
                _handlers.Add(handler);
                return snapshot;
            }
        }

        public void Unsubscribe(Func<object, CancellationToken, Task> handler)
        {
            lock (_lock)
            {
                _handlers.Remove(handler);
            }
        }

        public List<Func<object, CancellationToken, Task>> RecordAndGetHandlers(object payload)
        {
            lock (_lock)
            {
                if (_history.Count >= maxHistory)
                {
                    _history.Dequeue();
                }
                _history.Enqueue(payload);

                return [.. _handlers];
            }
        }
    }
}
