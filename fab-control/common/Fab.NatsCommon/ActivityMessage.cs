namespace Fab.NatsCommon;

public sealed class ActivityRequest
{
    public string ToolId { get; init; } = string.Empty;
    public string Activity { get; init; } = string.Empty;
    public string CorrelationId { get; init; } = Guid.NewGuid().ToString("N");
    public IDictionary<string, object> Context { get; init; } = new Dictionary<string, object>();
}

public sealed class ActivityResponse
{
    public string ToolId { get; init; } = string.Empty;
    public string Event { get; init; } = string.Empty;
    public string? CorrelationId { get; init; }
    public IDictionary<string, object> Payload { get; init; } = new Dictionary<string, object>();
}
