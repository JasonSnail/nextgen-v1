using System.Linq;
using Fab.Diagnostics;
using Fab.LegacyFacade;
using Fab.NatsCommon;

namespace Fab.ActivityCore;

public enum ActivityDispatchStatus
{
    Completed,
    WaitingForEvent
}

public sealed class ActivityDispatchResult
{
    public ActivityDispatchStatus Status { get; init; }
    public string? ExpectedEvent { get; init; }
    public string? NextStep { get; init; }
    public IDictionary<string, object> DeltaVars { get; init; } = new Dictionary<string, object>();
    public string Activity { get; init; } = string.Empty;
    public string CorrelationId { get; init; } = Guid.NewGuid().ToString("N");

    public static ActivityDispatchResult Completed(IDictionary<string, object> delta, string? nextStep = null)
    {
        return new ActivityDispatchResult
        {
            Status = ActivityDispatchStatus.Completed,
            DeltaVars = delta,
            NextStep = nextStep
        };
    }

    public static ActivityDispatchResult Waiting(string activity, string expectedEvent, string correlationId)
    {
        return new ActivityDispatchResult
        {
            Status = ActivityDispatchStatus.WaitingForEvent,
            ExpectedEvent = expectedEvent,
            Activity = activity,
            CorrelationId = correlationId
        };
    }
}

public sealed class ActivityDispatcher
{
    private readonly string _toolId;
    private readonly INatsTapClient _tapClient;
    private readonly ILegacyFlowService _legacyFlowService;
    private readonly ITraceRecorder _trace;

    public ActivityDispatcher(string toolId, INatsTapClient tapClient, ILegacyFlowService legacyFlowService, ITraceRecorder trace)
    {
        _toolId = toolId;
        _tapClient = tapClient;
        _legacyFlowService = legacyFlowService;
        _trace = trace;
    }

    public async Task<ActivityDispatchResult> DispatchAsync(string activity, IDictionary<string, object> contextSnapshot, CancellationToken cancellationToken = default)
    {
        if (activity.StartsWith("Legacy", StringComparison.OrdinalIgnoreCase))
        {
            var legacy = await _legacyFlowService.ExecuteAsync(_toolId, activity, contextSnapshot, cancellationToken).ConfigureAwait(false);
            await _trace.RecordAsync("ActivityDispatcher", $"Legacy activity {activity} completed -> {legacy.NextStep ?? "(flow-controlled)"}", cancellationToken).ConfigureAwait(false);
            return ActivityDispatchResult.Completed(legacy.DeltaVars, legacy.NextStep);
        }

        var expectedEvent = DeriveEventName(activity);
        var request = new ActivityRequest
        {
            ToolId = _toolId,
            Activity = activity,
            CorrelationId = Guid.NewGuid().ToString("N"),
            Context = new Dictionary<string, object>(contextSnapshot)
        };

        await _tapClient.PublishActivityRequestAsync(request, cancellationToken).ConfigureAwait(false);
        await _trace.RecordAsync("ActivityDispatcher", $"Published {activity} waiting for {expectedEvent}", cancellationToken).ConfigureAwait(false);

        return ActivityDispatchResult.Waiting(activity, expectedEvent, request.CorrelationId);
    }

    private static string DeriveEventName(string activity)
    {
        var suffix = activity.Contains('.') ? activity.Split('.').Last() : activity;
        return $"{suffix}Done";
    }
}
