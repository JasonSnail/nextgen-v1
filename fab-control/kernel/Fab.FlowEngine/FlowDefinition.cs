using System.Linq;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace Fab.FlowEngine;

public enum FlowStepType
{
    Internal,
    Activity,
    Terminal
}

public abstract class FlowStep
{
    protected FlowStep(string name, FlowStepType type)
    {
        Name = name;
        Type = type;
    }

    public string Name { get; }
    public FlowStepType Type { get; }
}

public sealed class RetryPolicy
{
    public int MaxAttempts { get; init; }
    public TimeSpan Delay { get; init; } = TimeSpan.Zero;
    public bool HasRetries => MaxAttempts > 0;

    public static RetryPolicy None => new RetryPolicy { MaxAttempts = 0, Delay = TimeSpan.Zero };
}

public sealed class InternalStep : FlowStep
{
    public InternalStep(string name) : base(name, FlowStepType.Internal)
    {
    }

    public string? Condition { get; init; }
    public Func<WorkflowContext, bool>? ConditionEvaluator { get; init; }
    public string Next { get; init; } = string.Empty;
    public string? OnFailure { get; init; }
    public RetryPolicy Retry { get; init; } = RetryPolicy.None;
}

public sealed class ActivityStep : FlowStep
{
    public ActivityStep(string name) : base(name, FlowStepType.Activity)
    {
    }

    public string Activity { get; init; } = string.Empty;
    public string OnSuccess { get; init; } = string.Empty;
    public string? OnFailure { get; init; }
    public string? ExpectedEvent { get; init; }
}

public sealed class TerminalStep : FlowStep
{
    public TerminalStep(string name) : base(name, FlowStepType.Terminal)
    {
    }
}

public sealed class FlowDefinition
{
    public FlowDefinition(string scenario, string startStep, IReadOnlyDictionary<string, FlowStep> steps)
    {
        Scenario = scenario;
        StartStep = startStep;
        Steps = steps;
    }

    public string Scenario { get; }
    public string StartStep { get; }
    public IReadOnlyDictionary<string, FlowStep> Steps { get; }

    public FlowStep GetStep(string name)
    {
        if (!Steps.TryGetValue(name, out var step))
        {
            throw new InvalidOperationException($"Unknown step '{name}' in scenario '{Scenario}'");
        }

        return step;
    }

    public static FlowDefinition FromYaml(string yamlContent)
    {
        var deserializer = new DeserializerBuilder()
            .WithNamingConvention(CamelCaseNamingConvention.Instance)
            .Build();

        var doc = deserializer.Deserialize<YamlFlowDocument>(yamlContent);
        if (doc == null)
        {
            throw new InvalidOperationException("Unable to parse YAML flow definition.");
        }

        var builder = new FlowBuilder(doc.Scenario);

        foreach (var entry in doc.Steps)
        {
            var name = entry.Keys.First();
            var spec = entry.Values.First();
            switch (spec.Type?.ToLowerInvariant())
            {
                case "internal":
                    builder.Internal(name, spec.Condition ?? string.Empty, spec.Next ?? string.Empty, spec.OnFailure, spec.Retry?.ToPolicy());
                    break;
                case "activity":
                    builder.Activity(name, spec.Activity ?? string.Empty, spec.OnSuccess ?? spec.Next ?? string.Empty, spec.OnFailure, spec.ExpectedEvent);
                    break;
                case "terminal":
                    builder.Terminal(name);
                    break;
                default:
                    throw new InvalidOperationException($"Unsupported step type '{spec.Type}'");
            }
        }

        return builder.Build();
    }
}

public sealed class FlowBuilder
{
    private readonly string _scenario;
    private readonly Dictionary<string, FlowStep> _steps = new(StringComparer.OrdinalIgnoreCase);
    private string? _start;

    public FlowBuilder(string scenario)
    {
        _scenario = scenario;
    }

    public FlowBuilder Internal(string name, string condition, string next, string? onFailure = null, RetryPolicy? retry = null, Func<WorkflowContext, bool>? evaluator = null)
    {
        _steps[name] = new InternalStep(name)
        {
            Condition = condition,
            ConditionEvaluator = evaluator,
            Next = next,
            OnFailure = onFailure,
            Retry = retry ?? RetryPolicy.None
        };

        _start ??= name;
        return this;
    }

    public FlowBuilder Activity(string name, string activity, string onSuccess, string? onFailure = null, string? expectedEvent = null)
    {
        _steps[name] = new ActivityStep(name)
        {
            Activity = activity,
            OnSuccess = onSuccess,
            OnFailure = onFailure,
            ExpectedEvent = expectedEvent
        };

        _start ??= name;
        return this;
    }

    public FlowBuilder Terminal(string name)
    {
        _steps[name] = new TerminalStep(name);
        _start ??= name;
        return this;
    }

    public FlowDefinition Build(string? startStep = null)
    {
        if (_steps.Count == 0)
        {
            throw new InvalidOperationException("No steps defined for flow.");
        }

        var start = startStep ?? _start ?? _steps.Keys.First();
        if (!_steps.ContainsKey(start))
        {
            throw new InvalidOperationException($"Start step '{start}' not found.");
        }

        return new FlowDefinition(_scenario, start, new Dictionary<string, FlowStep>(_steps, StringComparer.OrdinalIgnoreCase));
    }
}

internal sealed class YamlFlowDocument
{
    public string Scenario { get; set; } = string.Empty;
    public List<Dictionary<string, YamlStepSpec>> Steps { get; set; } = new();
}

internal sealed class YamlStepSpec
{
    public string? Type { get; set; }
    public string? Condition { get; set; }
    public string? Activity { get; set; }
    public string? Next { get; set; }
    public string? OnSuccess { get; set; }
    public string? OnFailure { get; set; }
    public string? ExpectedEvent { get; set; }
    public RetrySpec? Retry { get; set; }
}

internal sealed class RetrySpec
{
    public int MaxAttempts { get; set; }
    public int DelayMs { get; set; }

    public RetryPolicy ToPolicy()
    {
        return new RetryPolicy
        {
            MaxAttempts = MaxAttempts,
            Delay = TimeSpan.FromMilliseconds(DelayMs)
        };
    }
}
