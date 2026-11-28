using Gua.Testing;
using Gua.Testing.Godot;
using Gua.Testing.Recording;
using Gua.Testing.Snapshots;
using Gua.Testing.Visual;
using NUnit.Framework;

namespace Gua.Godot.Visual.Integration.Tests;

public sealed class ManagementDeskTests
{
    [SetUp]
    public void RequireFixture()
    {
        if (Environment.GetEnvironmentVariable("GUA_MANAGEMENT_TEST") != "1")
            Assert.Ignore("Set GUA_MANAGEMENT_TEST=1 after building the management example.");
    }

    private static GodotSceneTestHost Open(bool rendered = false) =>
        GodotSceneTestHost.Load("res://Desk.tscn", new GodotSceneTestHostOptions
        {
            ProjectPath = GodotExampleProjects.Resolve("godot-management"),
            UseAvailableBridgePort = true,
            Headless = !rendered,
            ConnectTimeout = TimeSpan.FromSeconds(60),
            AdditionalArguments = ["--audio-driver", "Dummy"],
        });

    [Test]
    public async Task FormValuesReachReconstructedRowHandler()
    {
        using var host = Open();
        var context = host.Context;
        GuaNodeExpectation Node(string id) => GuaAssertions.GetById(context, id);
        await Node("operator").SetValueAsync("Pat");
        await Node("operator").FocusAsync();
        await Node("operator").WaitUntilFocusedAsync();
        await Node("notes").SetValueAsync("Review");
        await Node("mode").SelectAsync("Batch");
        await Node("priority").SetCheckedAsync(true);
        await Node("units").SetValueAsync("4");
        Node("planning-page").ToBeHidden();
        await Node("sections").SelectAsync("Planning");
        await Node("sections$tab:1").WaitUntilSelectedAsync();
        await Node("planning-page").WaitUntilVisibleAsync();
        Node("inventory-page").ToBeHidden();
        await Node("sites$item:1").SelectAsync("South");
        await Node("status").WaitForTextAsync("South");

        await Node("revise").ClickAsync();
        await Node("status").WaitForTextAsync("5,4,3,2,6");
        Assert.That(context.GetUiTreeJson(), Does.Not.Contain("\"assign-1\""));
        Node("assign-6").ToExist();
        await Node("queue").ScrollAsync(0, 32);
        Assert.That(Node("queue").Snapshot.ScrollY, Is.GreaterThan(0));
        var scoped = GuaAssertions.Query(context).ByRole("button", "Assign").Within("row-2").Get();
        Assert.That(scoped.Id, Is.EqualTo("assign-2"));
        var click = await scoped.ClickAsync();
        Assert.That(click.RequestId, Is.Positive);
        Assert.That(click.NodeId, Is.EqualTo("assign-2"));
        Assert.That(click.Succeeded, Is.True);
        await Node("status").WaitForTextAsync("Pat|Review|Batch|True|item 2");
        Assert.That(Node("allocated").Snapshot.RangeValue, Is.EqualTo(4));
    }

    [Test]
    public async Task OffscreenRowCanBeAssignedThroughSemantics()
    {
        using var host = Open();
        var context = host.Context;
        var viewport = GuaAssertions.GetById(context, "queue").Snapshot.Bounds;
        var last = GuaAssertions.GetById(context, "assign-5");
        Assert.That(last.Snapshot.Bounds.Y, Is.GreaterThanOrEqualTo(viewport.Y + viewport.Height));
        await last.ClickAsync();
        await GuaAssertions.GetById(context, "status").WaitForTextAsync("||Manual|False|item 5");
    }

    [TestCase("confirm", "Confirmation open")]
    [TestCase("menu", "Menu open")]
    public async Task ReportWindowContents(string button, string witness)
    {
        using var host = Open();
        await GuaAssertions.GetById(host.Context, button).ClickAsync();
        await GuaAssertions.GetById(host.Context, "status").WaitForTextAsync(witness);
        string path = Path.Combine(TestContext.CurrentContext.WorkDirectory, $"desk-{button}-tree.json");
        File.WriteAllText(path, host.Context.GetUiTreeJson());
        TestContext.AddTestAttachment(path, "Published controls while the window is open");
    }

    [Test]
    public async Task SemanticBaselineAndRecordedQueueRevision()
    {
        var directory = Directory.CreateTempSubdirectory("gua-desk-").FullName;
        SemanticSnapshotOptions Options(bool update) => new()
        {
            BaselineDirectory = Path.Combine(directory, "baseline"),
            ArtifactDirectory = Path.Combine(directory, "results"),
            UpdateBaselines = update,
        };
        GuaRecording recording;
        using (var host = Open())
        {
            var context = host.Context;
            GuaAssertions.GetById(context, "status").ToHaveText("Ready");
            GuaSemanticSnapshots.ExpectSnapshot(context, "desk", Options(true));
            GuaSemanticSnapshots.ExpectSnapshot(context, "desk", Options(false));
            var recorder = new GuaRecorder(context);
            var click = await recorder.ClickAsync(new(Id: "revise"));
            recording = recorder.Recording;
            Assert.That(recording.Steps.Single().RequestId, Is.EqualTo(click.RequestId));
            await GuaAssertions.GetById(context, "status").WaitForTextAsync("5,4,3,2,6");
            Assert.That(GuaSemanticSnapshots.CompareSnapshot(context, "desk", Options(false)).Differences, Is.Not.Empty);
            var error = Assert.ThrowsAsync<GuaScreenshotException>(() => host.CaptureScreenshotAsync(TimeSpan.FromSeconds(4)));
            Assert.That(error!.Error, Is.EqualTo(GuaScreenshotError.Headless));
        }
        using var fresh = Open();
        var replay = await GuaReplayer.ReplayAsync(fresh.Context, recording);
        Assert.That(replay.Steps.Single().Completion!.Value.Succeeded, Is.True);
        await GuaAssertions.GetById(fresh.Context, "status").WaitForTextAsync("5,4,3,2,6");
        Directory.Delete(directory, true);
    }

    [Test]
    public async Task RenderedDeskMatchesTemporaryBaseline()
    {
        if (Environment.GetEnvironmentVariable("GUA_MANAGEMENT_RENDERED") != "1")
            Assert.Ignore("Set GUA_MANAGEMENT_RENDERED=1 with a working display.");
        var directory = Directory.CreateTempSubdirectory("gua-desk-visual-").FullName;
        foreach (var approve in new[] { true, false })
        {
            using var host = Open(rendered: true);
            await GuaAssertions.GetById(host.Context, "revise").ClickAsync();
            await GuaAssertions.GetById(host.Context, "status").WaitForTextAsync("5,4,3,2,6");
            var image = await host.CaptureScreenshotAsync(TimeSpan.FromSeconds(8));
            Assert.That(image.RequestId, Is.Positive);
            Assert.That(image.Width, Is.EqualTo(800));
            Assert.That(image.Height, Is.EqualTo(760));
            var capture = Path.Combine(TestContext.CurrentContext.WorkDirectory, $"desk-{(approve ? "expected" : "actual")}.png");
            File.WriteAllBytes(capture, image.DecodePng());
            TestContext.AddTestAttachment(capture);
            var result = await GuaVisualAssertions.ExpectScreenshotAsync(host.Context, "desk", new ScreenshotOptions
            {
                BaselineDirectory = directory,
                FailureDirectory = Path.Combine(directory, "comparisons"),
                UpdateBaselines = approve,
                PixelThreshold = 0,
                MaxDifferentPixelRatio = 0,
            });
            Assert.That(approve ? result.BaselineUpdated : result.Matched, Is.True);
            using var process = System.Diagnostics.Process.GetProcessById(host.ProcessId);
            await GuaAssertions.GetById(host.Context, "quit").ClickAsync();
            host.RemoteContext.Dispose();
            await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(45));
        }
        Directory.Delete(directory, true);
    }
}
