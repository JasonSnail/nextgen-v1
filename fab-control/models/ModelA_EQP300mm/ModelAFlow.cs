using System.Reflection;
using System.Linq;
using Fab.FlowEngine;

namespace ModelA_EQP300mm;

public static class ModelAFlow
{
    public static FlowDefinition Build()
    {
        return new FlowBuilder("Main")
            .Internal("CheckPort", "ctx.GetVar[bool](\"PortReady\") == true", next: "Clamp", onFailure: "Error")
            .Activity("Clamp", "SECS.Clamp", onSuccess: "VerifyFoup", onFailure: "Error")
            .Activity("VerifyFoup", "Legacy.VerifyFoup", onSuccess: "LoadRecipe")
            .Activity("LoadRecipe", "SECS.LoadRecipe", onSuccess: "Done")
            .Terminal("Done")
            .Terminal("Error")
            .Build(startStep: "CheckPort");
    }

    public static FlowDefinition LoadFromEmbeddedYaml()
    {
        var assembly = Assembly.GetExecutingAssembly();
        var resourceName = assembly.GetManifestResourceNames().FirstOrDefault(x => x.EndsWith("Main.yaml", StringComparison.OrdinalIgnoreCase));
        if (resourceName == null)
        {
            throw new InvalidOperationException("Embedded Main.yaml not found");
        }

        using var stream = assembly.GetManifestResourceStream(resourceName) ?? throw new InvalidOperationException("Unable to open Main.yaml");
        using var reader = new StreamReader(stream);
        var yaml = reader.ReadToEnd();
        return FlowDefinition.FromYaml(yaml);
    }
}
