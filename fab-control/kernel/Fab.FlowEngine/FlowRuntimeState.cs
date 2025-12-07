namespace Fab.FlowEngine;

public sealed class FlowRuntimeState
{
    private readonly Dictionary<string, int> _retries = new(StringComparer.OrdinalIgnoreCase);

    public FlowRuntimeState(string toolId, FlowDefinition definition, WorkflowContext context)
    {
        ToolId = toolId;
        Scenario = definition.Scenario;
        CurrentStep = definition.StartStep;
        Definition = definition;
        Context = context;
    }

    public string ToolId { get; }
    public string Scenario { get; }
    public string CurrentStep { get; set; }
    public FlowDefinition Definition { get; }
    public WorkflowContext Context { get; }
    public bool IsCompleted { get; private set; }
    public bool IsWaiting { get; private set; }
    public string? WaitingForEvent { get; private set; }
    public string? WaitingStep { get; private set; }
    public string? PendingCorrelationId { get; private set; }

    public static FlowRuntimeState New(string toolId, FlowDefinition definition, WorkflowContext context) => new(toolId, definition, context);

    public int GetRetryCount(string stepName) => _retries.TryGetValue(stepName, out var count) ? count : 0;

    public void IncrementRetry(string stepName)
    {
        _retries[stepName] = GetRetryCount(stepName) + 1;
    }

    public void ResetRetry(string stepName)
    {
        _retries.Remove(stepName);
    }

    public void MarkWaiting(string stepName, string expectedEvent, string correlationId)
    {
        IsWaiting = true;
        WaitingForEvent = expectedEvent;
        WaitingStep = stepName;
        PendingCorrelationId = correlationId;
    }

    public void ClearWaiting()
    {
        IsWaiting = false;
        WaitingForEvent = null;
        WaitingStep = null;
        PendingCorrelationId = null;
    }

    public void MarkComplete()
    {
        IsCompleted = true;
    }
}
