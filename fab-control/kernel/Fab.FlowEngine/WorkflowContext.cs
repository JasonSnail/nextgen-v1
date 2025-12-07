using System.Text.Json;
using System.Text.RegularExpressions;

namespace Fab.FlowEngine;

public sealed class WorkflowContext
{
    private readonly Dictionary<string, object> _vars;

    public WorkflowContext()
    {
        _vars = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
    }

    public WorkflowContext(IDictionary<string, object> initial)
    {
        _vars = new Dictionary<string, object>(initial, StringComparer.OrdinalIgnoreCase);
    }

    public T? GetVar<T>(string key)
    {
        if (_vars.TryGetValue(key, out var value) && value is not null)
        {
            try
            {
                if (value is JsonElement element)
                {
                    return element.Deserialize<T>();
                }

                return (T)Convert.ChangeType(value, typeof(T));
            }
            catch
            {
                return default;
            }
        }

        return default;
    }

    public void SetVar(string key, object? value)
    {
        if (value is null)
        {
            _vars.Remove(key);
            return;
        }

        _vars[key] = value;
    }

    public IDictionary<string, object> ToDictionary() => new Dictionary<string, object>(_vars, StringComparer.OrdinalIgnoreCase);

    public void ApplyDelta(IDictionary<string, object> delta)
    {
        foreach (var kvp in delta)
        {
            _vars[kvp.Key] = kvp.Value;
        }
    }

    public bool EvaluateCondition(string condition)
    {
        if (string.IsNullOrWhiteSpace(condition))
        {
            return true;
        }

        // Minimal parser for expressions like ctx.GetVar[bool]("PortReady") == true
        var match = Regex.Match(condition, "ctx\\.GetVar\\[([a-zA-Z0-9_]+)\\]\\(\\\"(?<key>.+?)\\\"\\)\\s*==\\s*(?<value>true|false|\\\".*?\\\"|[-0-9.]+)", RegexOptions.IgnoreCase);
        if (match.Success)
        {
            var key = match.Groups["key"].Value;
            var target = match.Groups["value"].Value;
            var typeGroup = match.Groups[1].Value.ToLowerInvariant();

            if (typeGroup == "bool" && bool.TryParse(target, out var boolValue))
            {
                return GetVar<bool>(key).Equals(boolValue);
            }

            if (typeGroup == "string")
            {
                var expected = target.Trim('"');
                var actual = GetVar<string>(key);
                return string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);
            }

            if (typeGroup == "int" && int.TryParse(target, out var intValue))
            {
                var actual = GetVar<int>(key);
                return actual.Equals(intValue);
            }
        }

        return false;
    }
}
