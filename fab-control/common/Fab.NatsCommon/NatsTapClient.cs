using System.Collections.Concurrent;
using System.Linq;
using Fab.Diagnostics;

namespace Fab.NatsCommon;

public interface INatsTapClient
{
    Task PublishActivityRequestAsync(ActivityRequest request, CancellationToken cancellationToken = default);
    Task PublishActivityResponseAsync(ActivityResponse response, CancellationToken cancellationToken = default);
    IDisposable SubscribeRequests(string toolId, Func<ActivityRequest, Task> handler);
    IDisposable SubscribeResponses(string toolId, Func<ActivityResponse, Task> handler);
}

public interface INatsConnectionFactory
{
    INatsTapClient CreateClient();
}

public sealed class NatsConnectionFactory : INatsConnectionFactory
{
    private readonly ITraceRecorder _trace;

    public NatsConnectionFactory(ITraceRecorder trace)
    {
        _trace = trace;
    }

    public INatsTapClient CreateClient() => new NatsTapClient(_trace);
}

public sealed class NatsTapClient : INatsTapClient
{
    private readonly object _sync = new();
    private readonly ConcurrentDictionary<string, List<Func<ActivityRequest, Task>>> _requestHandlers = new();
    private readonly ConcurrentDictionary<string, List<Func<ActivityResponse, Task>>> _responseHandlers = new();
    private readonly ITraceRecorder _trace;

    public NatsTapClient(ITraceRecorder trace)
    {
        _trace = trace;
    }

    public Task PublishActivityRequestAsync(ActivityRequest request, CancellationToken cancellationToken = default)
    {
        return DispatchAsync(_requestHandlers, request.ToolId, request, cancellationToken, "TAP:Request");
    }

    public Task PublishActivityResponseAsync(ActivityResponse response, CancellationToken cancellationToken = default)
    {
        return DispatchAsync(_responseHandlers, response.ToolId, response, cancellationToken, "TAP:Response");
    }

    public IDisposable SubscribeRequests(string toolId, Func<ActivityRequest, Task> handler)
    {
        return RegisterHandler(_requestHandlers, toolId, handler);
    }

    public IDisposable SubscribeResponses(string toolId, Func<ActivityResponse, Task> handler)
    {
        return RegisterHandler(_responseHandlers, toolId, handler);
    }

    private IDisposable RegisterHandler<T>(ConcurrentDictionary<string, List<Func<T, Task>>> registry, string toolId, Func<T, Task> handler)
    {
        lock (_sync)
        {
            var list = registry.GetOrAdd(toolId, _ => new List<Func<T, Task>>());
            list.Add(handler);
        }

        return new Subscription(() =>
        {
            lock (_sync)
            {
                if (registry.TryGetValue(toolId, out var list))
                {
                    list.Remove(handler);
                }
            }
        });
    }

    private async Task DispatchAsync<T>(ConcurrentDictionary<string, List<Func<T, Task>>> registry, string toolId, T message, CancellationToken cancellationToken, string category)
    {
        if (registry.TryGetValue(toolId, out var handlers) && handlers.Count > 0)
        {
            // Fire-and-forget fan-out to avoid deadlocks between request path and response path.
            foreach (var handler in handlers.ToArray())
            {
                _ = Task.Run(() => handler(message), cancellationToken);
            }
        }
        else
        {
            await _trace.RecordAsync(category, $"No subscribers for tool {toolId}", cancellationToken).ConfigureAwait(false);
        }
    }

    private sealed class Subscription : IDisposable
    {
        private readonly Action _onDispose;
        private bool _disposed;

        public Subscription(Action onDispose)
        {
            _onDispose = onDispose;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _onDispose();
        }
    }
}
