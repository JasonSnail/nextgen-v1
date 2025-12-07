using Fab.Diagnostics;
using Fab.FlowEngine;
using Fab.NatsCommon;
using FlowRuntime = Fab.FlowEngine.FlowRuntimeState;
using FlowRunner = Fab.FlowEngine.FlowEngine;

namespace Fab.EventRouter;

public sealed class TapEventRouter : IAsyncDisposable
{
    private readonly INatsTapClient _tapClient;
    private readonly FlowRunner _engine;
    private readonly FlowRuntime _state;
    private readonly ITraceRecorder _trace;
    private IDisposable? _subscription;

    public TapEventRouter(INatsTapClient tapClient, FlowRunner engine, FlowRuntime state, ITraceRecorder trace)
    {
        _tapClient = tapClient;
        _engine = engine;
        _state = state;
        _trace = trace;
    }

    public Task StartAsync(CancellationToken cancellationToken = default)
    {
        _subscription = _tapClient.SubscribeResponses(_state.ToolId, async response =>
        {
            try
            {
                await _trace.RecordAsync("EventRouter", $"Inbound event {response.Event} for {_state.ToolId}", cancellationToken).ConfigureAwait(false);
                await _engine.ResumeAsync(_state, response, cancellationToken).ConfigureAwait(false);
                await _trace.RecordAsync("EventRouter", $"Resume done. Step={_state.CurrentStep} Waiting={_state.IsWaiting} Completed={_state.IsCompleted}", cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                await _trace.RecordAsync("EventRouter", $"Resume failed: {ex}", cancellationToken).ConfigureAwait(false);
                throw;
            }
        });

        return Task.CompletedTask;
    }

    public ValueTask DisposeAsync()
    {
        _subscription?.Dispose();
        return ValueTask.CompletedTask;
    }
}
