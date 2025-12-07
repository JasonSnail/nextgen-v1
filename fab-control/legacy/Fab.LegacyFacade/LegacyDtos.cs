namespace Fab.LegacyFacade;

public sealed class LegacyInputDto
{
    public string ToolId { get; init; } = string.Empty;
    public string Scenario { get; init; } = string.Empty;
    public string Step { get; init; } = string.Empty;
    public IDictionary<string, object> Context { get; init; } = new Dictionary<string, object>();
}

public sealed class LegacyResultDto
{
    public string? NextStep { get; init; }
    public IDictionary<string, object> DeltaVars { get; init; } = new Dictionary<string, object>();
}

public interface ILegacyFlowService
{
    Task<LegacyResultDto> ExecuteAsync(string toolId, string activity, IDictionary<string, object> contextSnapshot, CancellationToken cancellationToken = default);
}
