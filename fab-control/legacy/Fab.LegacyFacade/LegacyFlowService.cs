using Fab.Diagnostics;
using VBLegacyFlow;

namespace Fab.LegacyFacade;

public sealed class LegacyFlowService : ILegacyFlowService
{
    private readonly ITraceRecorder _trace;

    public LegacyFlowService(ITraceRecorder trace)
    {
        _trace = trace;
    }

    public async Task<LegacyResultDto> ExecuteAsync(string toolId, string activity, IDictionary<string, object> contextSnapshot, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var (scenario, step) = ParseActivity(activity);
        var payload = new LegacyInputDto
        {
            ToolId = toolId,
            Scenario = scenario,
            Step = step,
            Context = new Dictionary<string, object>(contextSnapshot)
        };

        LegacyGlobals.LoadFrom(payload.Context);
        var bridgeResult = VBLegacyBridge.RunScenario(payload.Scenario, payload.Step);
        var delta = LegacyGlobals.DumpState();

        await _trace.RecordAsync("LegacyFlowService", $"Legacy {payload.Scenario}/{payload.Step} -> next:{bridgeResult?.NextStep ?? "(stay)"}", cancellationToken).ConfigureAwait(false);

        return new LegacyResultDto
        {
            NextStep = bridgeResult?.NextStep,
            DeltaVars = delta
        };
    }

    private static (string Scenario, string Step) ParseActivity(string activity)
    {
        if (string.IsNullOrWhiteSpace(activity))
        {
            return ("Main", "");
        }

        var parts = activity.Split('.', 2, StringSplitOptions.TrimEntries);
        return parts.Length == 1 ? (parts[0], parts[0]) : (parts[0], parts[1]);
    }
}
