using System.Text.Json;

namespace EQP_A;

public sealed class AppConfig
{
    public string ToolId { get; init; } = "EQP-A";
    public string Model { get; init; } = "ModelA_EQP300mm";

    public static AppConfig Load(string path)
    {
        if (!File.Exists(path))
        {
            return new AppConfig();
        }

        var json = File.ReadAllText(path);
        return JsonSerializer.Deserialize<AppConfig>(json) ?? new AppConfig();
    }
}
