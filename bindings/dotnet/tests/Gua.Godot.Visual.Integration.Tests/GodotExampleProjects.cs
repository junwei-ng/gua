namespace Gua.Godot.Visual.Integration.Tests;

internal static class GodotExampleProjects
{
    internal static string Resolve(string name)
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "CMakePresets.json")))
                return Path.Combine(directory.FullName, "examples", name);
        }
        throw new DirectoryNotFoundException("Could not locate the Gua repository root from the test output directory.");
    }
}
