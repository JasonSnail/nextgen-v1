using System.Linq;
using Fab.ActivityCore;
using Fab.Diagnostics;
using Fab.NatsCommon;

namespace Fab.FlowEngine;

public sealed class FlowEngine
{
    private readonly FlowDefinition _definition;
    private readonly ActivityDispatcher _dispatcher;
    private readonly ITraceRecorder _trace;
    private readonly SemaphoreSlim _mutex = new(1, 1);

    public FlowEngine(FlowDefinition definition, ActivityDispatcher dispatcher, ITraceRecorder trace)
    {
        _definition = definition;
        _dispatcher = dispatcher;
        _trace = trace;
    }

    public async Task<FlowRuntimeState> RunUntilWaitAsync(FlowRuntimeState state, CancellationToken cancellationToken = default)
    {
        await _mutex.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await RunLoopAsync(state, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _mutex.Release();
        }
    }

    public async Task<FlowRuntimeState> ResumeAsync(FlowRuntimeState state, ActivityResponse response, CancellationToken cancellationToken = default)
    {
        await _mutex.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await _trace.RecordAsync("FlowEngine", $"Resume called. Waiting={state.IsWaiting} Step={state.CurrentStep} Event={response.Event}", cancellationToken).ConfigureAwait(false);
            if (!state.IsWaiting)
            {
                return state;
            }

            var waitingStepName = state.WaitingStep ?? state.CurrentStep;
            var waitingStep = _definition.GetStep(waitingStepName) as ActivityStep;
            if (waitingStep == null)
            {
                state.MarkComplete();
                return state;
            }

            var expected = waitingStep.ExpectedEvent ?? state.WaitingForEvent ?? DeriveEvent(waitingStep.Activity);
            if (!string.Equals(expected, response.Event, StringComparison.OrdinalIgnoreCase))
            {
                if (!string.IsNullOrWhiteSpace(waitingStep.OnFailure))
                {
                    state.CurrentStep = waitingStep.OnFailure!;
                }
                else
                {
                    state.MarkComplete();
                    return state;
                }
            }
            else
            {
                state.Context.ApplyDelta(response.Payload);
                state.CurrentStep = waitingStep.OnSuccess;
                await _trace.RecordAsync("FlowEngine", $"Event matched. Moving to {state.CurrentStep}", cancellationToken).ConfigureAwait(false);
            }

            state.ClearWaiting();
            await _trace.RecordAsync("FlowEngine", $"Cleared waiting. Entering run loop at {state.CurrentStep}", cancellationToken).ConfigureAwait(false);
            return await RunLoopAsync(state, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _mutex.Release();
        }
    }

    private async Task<FlowRuntimeState> RunLoopAsync(FlowRuntimeState state, CancellationToken cancellationToken)
    {
        while (!state.IsCompleted && !state.IsWaiting)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await _trace.RecordAsync("FlowEngine", $"Executing step {state.CurrentStep}", cancellationToken).ConfigureAwait(false);
            var step = _definition.GetStep(state.CurrentStep);
            switch (step)
            {
                case InternalStep internalStep:
                    await ExecuteInternalAsync(state, internalStep, cancellationToken).ConfigureAwait(false);
                    break;
                case ActivityStep activityStep:
                    await ExecuteActivityAsync(state, activityStep, cancellationToken).ConfigureAwait(false);
                    break;
                case TerminalStep:
                    state.MarkComplete();
                    await _trace.RecordAsync("FlowEngine", $"{state.Scenario}:{state.CurrentStep} reached terminal", cancellationToken).ConfigureAwait(false);
                    break;
                default:
                    throw new InvalidOperationException($"Unsupported step type {step.GetType().Name}");
            }
        }

        return state;
    }

    private async Task ExecuteInternalAsync(FlowRuntimeState state, InternalStep step, CancellationToken cancellationToken)
    {
        var result = step.ConditionEvaluator?.Invoke(state.Context) ?? state.Context.EvaluateCondition(step.Condition ?? string.Empty);
        if (result)
        {
            state.ResetRetry(step.Name);
            await _trace.RecordAsync("FlowEngine", $"{step.Name} -> {step.Next}", cancellationToken).ConfigureAwait(false);
            state.CurrentStep = step.Next;
            return;
        }

        var retries = state.GetRetryCount(step.Name);
        if (step.Retry.HasRetries && retries < step.Retry.MaxAttempts)
        {
            state.IncrementRetry(step.Name);
            if (step.Retry.Delay > TimeSpan.Zero)
            {
                await Task.Delay(step.Retry.Delay, cancellationToken).ConfigureAwait(false);
            }

            await _trace.RecordAsync("FlowEngine", $"{step.Name} retry {state.GetRetryCount(step.Name)}/{step.Retry.MaxAttempts}", cancellationToken).ConfigureAwait(false);
            return;
        }

        if (!string.IsNullOrWhiteSpace(step.OnFailure))
        {
            await _trace.RecordAsync("FlowEngine", $"{step.Name} failed -> {step.OnFailure}", cancellationToken).ConfigureAwait(false);
            state.CurrentStep = step.OnFailure!;
        }
        else
        {
            state.MarkComplete();
            await _trace.RecordAsync("FlowEngine", $"{step.Name} failed and no failure branch. Terminating.", cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task ExecuteActivityAsync(FlowRuntimeState state, ActivityStep step, CancellationToken cancellationToken)
    {
        var dispatch = await _dispatcher.DispatchAsync(step.Activity, state.Context.ToDictionary(), cancellationToken).ConfigureAwait(false);
        state.Context.ApplyDelta(dispatch.DeltaVars);

        if (dispatch.Status == ActivityDispatchStatus.WaitingForEvent)
        {
            var expected = step.ExpectedEvent ?? dispatch.ExpectedEvent ?? DeriveEvent(step.Activity);
            state.MarkWaiting(step.Name, expected, dispatch.CorrelationId);
            return;
        }

        var next = dispatch.NextStep ?? step.OnSuccess;
        state.CurrentStep = next;
        await _trace.RecordAsync("FlowEngine", $"{step.Name} -> {next}", cancellationToken).ConfigureAwait(false);
    }

    private static string DeriveEvent(string activity)
    {
        var suffix = activity.Contains('.') ? activity.Split('.').Last() : activity;
        return $"{suffix}Done";
    }
}
