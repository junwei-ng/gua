using Gua.Core;
using Gua.Testing;
using Gua.Testing.Godot;
using NUnit.Framework;

namespace Gua.Godot.Visual.Integration.Tests;

public sealed class GodotAdapterConformanceTests
{
    [TestCase("godot-gdscript")]
    [TestCase("dotnet-godot")]
    public async Task StartButtonClickPublishesLoadingScreen(string project)
    {
        if (Environment.GetEnvironmentVariable("GUA_GODOT_ADAPTER_TEST") != "1")
            Assert.Ignore("Set GUA_GODOT_ADAPTER_TEST=1 to run against the built Godot examples.");

        using var host = GodotSceneTestHost.Load("res://Main.tscn", new GodotSceneTestHostOptions
        {
            ProjectPath = GodotExampleProjects.Resolve(project),
            UseAvailableBridgePort = true,
        });

        var start = GuaAssertions.WaitForRole(host.Context, "button", "Start Game");
        Assert.That(host.RemoteContext.GetCurrentScreen(), Is.EqualTo("title"));
        Assert.That(start.Id, Is.EqualTo("start"));
        var loading = GuaAssertions.GetById(host.Context, "loading");
        loading.ToExist().ToBeHidden();

        var completion = await start.ClickAsync();
        Assert.Multiple(() =>
        {
            Assert.That(completion.RequestId, Is.Positive);
            Assert.That(completion.Action, Is.EqualTo(GuaActionType.Click));
            Assert.That(completion.NodeId, Is.EqualTo(start.Id));
            Assert.That(completion.Succeeded, Is.True);
        });
        await loading.WaitUntilVisibleAsync();
        start.Refresh().ToExist().ToBeHidden();
        Assert.That(host.RemoteContext.GetCurrentScreen(), Is.EqualTo("loading"));
    }
}
