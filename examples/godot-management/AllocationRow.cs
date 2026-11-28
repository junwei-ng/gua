using System;
using Godot;

public partial class AllocationRow : HBoxContainer
{
    public void Bind(int id, Action<int> assign)
    {
        SetMeta("gua_id", $"row-{id}");
        var label = new Label { Text = $"Item {id}" };
        label.SetMeta("gua_id", $"item-name-{id}");
        AddChild(label);
        var button = new Button { Text = "Assign" };
        button.SetMeta("gua_id", $"assign-{id}");
        button.Pressed += () => assign(id);
        AddChild(button);
    }
}
