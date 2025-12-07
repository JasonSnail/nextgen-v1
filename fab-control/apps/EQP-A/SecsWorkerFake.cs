using System.Linq;
using Fab.Diagnostics;
using Fab.NatsCommon;

namespace EQP_A;

public sealed class SecsWorkerFake : IDisposable
{
    private readonly string _toolId;
    private readonly INatsTapClient _tapClient;
    private readonly ITraceRecorder _trace;
    private IDisposable? _subscription;

    public SecsWorkerFake(string toolId, INatsTapClient tapClient, ITraceRecorder trace)
    {
        _toolId = toolId;
        _tapClient = tapClient;
        _trace = trace;
    }

    public IDisposable Start()
    {
        _subscription = _tapClient.SubscribeRequests(_toolId, HandleAsync);
        return this;
    }

    private async Task HandleAsync(ActivityRequest request)
    {
        if (!request.Activity.StartsWith("SECS", StringComparison.OrdinalIgnoreCase) &&
            !request.Activity.StartsWith("MES", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        await _trace.RecordAsync("SecsWorkerFake", $"Simulating {request.Activity}").ConfigureAwait(false);
        await Task.Delay(TimeSpan.FromMilliseconds(50)).ConfigureAwait(false);

        var response = new ActivityResponse
        {
            ToolId = _toolId,
            Event = DeriveEventName(request.Activity),
            Payload = new Dictionary<string, object> { { "Result", "OK" } },
            CorrelationId = request.CorrelationId
        };

        await _tapClient.PublishActivityResponseAsync(response).ConfigureAwait(false);
    }

    private static string DeriveEventName(string activity)
    {
        var suffix = activity.Contains('.') ? activity.Split('.').Last() : activity;
        return $"{suffix}Done";
    }

    public void Dispose()
    {
        _subscription?.Dispose();
    }
}
