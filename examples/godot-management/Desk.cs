using System.Collections.Generic;
using Godot;

public partial class Desk : VBoxContainer
{
    private readonly List<int> _items = [1, 2, 3, 4, 5];
    private readonly VBoxContainer _rows = new();
    private readonly Label _status = new();
    private readonly LineEdit _name = new();
    private readonly TextEdit _notes = new();
    private readonly HSlider _units = new() { MaxValue = 10, Value = 1 };
    private readonly ProgressBar _allocated = new() { MaxValue = 100 };
    private readonly CheckBox _priority = new() { Text = "Priority" };
    private readonly OptionButton _mode = new();
    private readonly ConfirmationDialog _confirm = new() { Transient = true, Exclusive = true, DialogText = "Clear allocations?" };
    private readonly PopupMenu _menu = new();
    private GodotObject? _adapter;
    private int _nextId = 6;

    public override void _Ready()
    {
        Add(this, _name, "operator");
        Add(this, _notes, "notes");
        var pin = Add(this, new LineEdit { Secret = true, Text = "fixture-marker" }, "pin");
        pin.SetMeta("gua_sensitive", true);
        var internalLabel = Add(this, new Label { Text = "Internal planning" }, "internal");
        internalLabel.SetMeta("gua_agent_exposure", "private");
        Add(this, _priority, "priority");
        _mode.AddItem("Manual");
        _mode.AddItem("Batch");
        Add(this, _mode, "mode");
        Add(this, _units, "units");
        Add(this, _allocated, "allocated");
        var tabs = Add(this, new TabContainer(), "sections");
        Add(tabs, new Control { Name = "Inventory" }, "inventory-page");
        Add(tabs, new Control { Name = "Planning" }, "planning-page");
        var list = Add(this, new ItemList { CustomMinimumSize = new Vector2(0, 48) }, "sites");
        list.AddItem("North");
        list.AddItem("South");
        list.ItemSelected += index => _status.Text = list.GetItemText((int)index);
        var tree = Add(this, new Tree { Columns = 2, CustomMinimumSize = new Vector2(0, 70) }, "outline");
        var region = tree.CreateItem();
        region.SetText(0, "Region");
        var depot = tree.CreateItem(region);
        depot.SetText(0, "Depot");
        depot.SetText(1, "12");
        tree.ItemSelected += () => _status.Text = tree.GetSelected().GetText(0);
        tree.ItemCollapsed += item => _status.Text = $"{item.GetText(0)} collapsed={item.Collapsed}";
        var scroll = Add(this, new ScrollContainer { CustomMinimumSize = new Vector2(0, 60) }, "queue");
        Add(scroll, _rows, "rows");
        RebuildRows();
        var tools = Add(this, new HBoxContainer(), "tools");
        ButtonFor(tools, "revise", "Revise queue", ReviseQueue);
        ButtonFor(tools, "confirm", "Clear…", () => _confirm.PopupCentered());
        ButtonFor(tools, "menu", "Context menu", () => _menu.Popup());
        ButtonFor(tools, "quit", "Close desk", () => GetTree().CreateTimer(0.5).Timeout += () => GetTree().Quit());
        AddChild(_confirm);
        _confirm.VisibilityChanged += () => _status.Text = _confirm.Visible ? "Confirmation open" : "Confirmation closed";
        _confirm.Confirmed += () => _allocated.Value = 0;
        AddChild(_menu);
        _menu.VisibilityChanged += () => _status.Text = _menu.Visible ? "Menu open" : "Menu closed";
        _menu.AddItem("Reverse queue");
        _menu.IdPressed += _ => ReviseQueue();
        Add(this, _status, "status").Text = "Ready";
        var site = new Node2D { Name = "Warehouse" };
        site.SetMeta("gua_world_id", "warehouse");
        site.AddToGroup("gua_world_object");
        AddChild(site);

        _adapter = GD.Load<GDScript>("res://addons/gua/gua_auto_adapter.gd").New().AsGodotObject();
        _adapter.Call("attach", this);
        var actions = new Godot.Collections.Array<Godot.Collections.Dictionary> { new Godot.Collections.Dictionary
            { ["id"] = "revise_queue", ["description"] = "Revise queue", ["value_type"] = "button" } };
        if (!_adapter.Call("configure_game_input_actions", "desk", actions).AsBool())
        {
            GD.PushError("Could not register revise_queue");
            GetTree().Quit(1);
            return;
        }
        _adapter.Connect("game_input_action_changed", Callable.From<string, Variant>((id, value) =>
        {
            if (id == "revise_queue" && value.AsBool()) ReviseQueue();
        }));
        _adapter.Call("update", "desk");
        if (System.Array.IndexOf(OS.GetCmdlineUserArgs(), "--check-projection") >= 0)
        {
            GetTree().Quit(DeskProjectionCheck.Run(_adapter) ? 0 : 1);
            return;
        }
        int port = int.TryParse(OS.GetEnvironment("GUA_BRIDGE_PORT"), out var configured) ? configured : 8765;
        if (!_adapter.Call("start_inspector_bridge", port).AsBool())
        {
            GD.PushError($"Could not start the desk bridge on port {port}");
            GetTree().Quit(1);
        }
        else
            GD.Print($"Desk ready on {port}");
    }

    public override void _Process(double delta) => _adapter?.Call("update", "desk");

    public override void _ExitTree()
    {
        _adapter?.Call("dispose");
        _adapter = null;
    }

    private void Assign(int id)
    {
        _allocated.Value += _units.Value;
        _status.Text = $"{_name.Text}|{_notes.Text}|{_mode.Text}|{_priority.ButtonPressed}|item {id}";
    }

    private void ReviseQueue()
    {
        _items.RemoveAt(0);
        _items.Reverse();
        _items.Add(_nextId++);
        RebuildRows();
        _status.Text = string.Join(",", _items);
    }

    private void RebuildRows()
    {
        foreach (Node child in _rows.GetChildren())
        {
            _rows.RemoveChild(child);
            child.QueueFree();
        }
        foreach (int id in _items)
        {
            var row = new AllocationRow();
            row.Bind(id, Assign);
            _rows.AddChild(row);
        }
    }

    private static T Add<T>(Control parent, T child, string id) where T : Control
    {
        child.SetMeta("gua_id", id);
        parent.AddChild(child);
        return child;
    }

    private static void ButtonFor(Control parent, string id, string text, System.Action action)
    {
        var button = Add(parent, new Button { Text = text }, id);
        button.Pressed += action;
    }
}
