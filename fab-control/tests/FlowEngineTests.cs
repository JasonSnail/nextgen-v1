using Fab.FlowEngine;
using Xunit;

public class FlowEngineTests
{
    [Fact]
    public void WorkflowContext_Evaluates_Simple_Bool()
    {
        var ctx = new WorkflowContext(new Dictionary<string, object> { { "PortReady", true } });
        Assert.True(ctx.EvaluateCondition("ctx.GetVar[bool](\"PortReady\") == true"));
    }

    [Fact]
    public void Yaml_FlowDefinition_Loads()
    {
        const string yaml = """
scenario: Test
steps:
  - Check:
      type: internal
      condition: "ctx.GetVar[bool](""Ok"") == true"
      next: Done
  - Done:
      type: terminal
""";

        var def = FlowDefinition.FromYaml(yaml);
        Assert.Equal("Test", def.Scenario);
        Assert.Equal("Check", def.StartStep);
        Assert.True(def.Steps.ContainsKey("Done"));
    }
}
