using System.IO;
namespace MineVisuals.Services;
public static class MinecraftPaths
{
    public static string? Detect()
    {
        var candidates = new List<string>();
        var app = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        candidates.Add(Path.Combine(app, ".minecraft"));
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        candidates.Add(Path.Combine(local, "Packages"));
        candidates.Add(Path.Combine(app, "PrismLauncher", "instances"));
        candidates.Add(Path.Combine(app, "MultiMC", "instances"));
        foreach (var p in candidates)
            if (Directory.Exists(p) && (Directory.Exists(Path.Combine(p, "versions")) || Directory.Exists(Path.Combine(p, "instances")) || p.EndsWith("instances", StringComparison.OrdinalIgnoreCase)))
                return p;
        return null;
    }
    public static string PackFolder(string gamePath, bool shader) => Path.Combine(gamePath, shader ? "shaderpacks" : "resourcepacks");
}
