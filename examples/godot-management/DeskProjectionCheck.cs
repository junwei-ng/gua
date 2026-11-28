using System.Linq;
using System.Text.Json;
using Godot;

internal static class DeskProjectionCheck
{
    internal static bool Run(GodotObject adapter)
    {
        string debug = adapter.Call("get_ui_tree_json").AsString();
        string player = adapter.Call("get_player_ui_tree_json").AsString();
        static bool ContainsNode(string json, string id)
        {
            using var tree = JsonDocument.Parse(json);
            return tree.RootElement.GetProperty("nodes").EnumerateArray().Any(node => node.GetProperty("id").GetString() == id);
        }
        bool passed = ContainsNode(debug, "internal") && !ContainsNode(player, "internal")
            && ContainsNode(player, "assign-2") && ContainsNode(debug, "pin")
            && !debug.Contains("fixture-marker") && !player.Contains("fixture-marker");
        GD.Print($"Desk projection check passed: {passed}");
        return passed;
    }
}
