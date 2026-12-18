// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Economicon.HotReload.Tests;
using Economicon.Sim;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Cli.Tests;

/// <summary>
/// The owner's own check of a hot reload, driven end to end through the control API: the shipped packs are
/// served, a field of the data mod's file is saved over as an editor saves it, and the running world answers
/// the saved value without being built again. The engine knows nothing of this mod, so only a test file
/// named after it may name it (quality tests, "no test file but the sample data pack's own names one").
/// </summary>
public class SampleDataModServedQueryTests
{
    private const int Ok = 0;

    // Nothing here splits its work, so the served world is given the one thread that calls it.
    private const string OneThread = "1";

    // Where the shipped packs are copied to, since an editor's save is what this reads back and nothing a
    // test does may write the files a checkout or a build left.
    private const string BasePackFolder = "base";
    private const string ModFolder = "mod";
    private const string ChangesFile = ModFolder + "/defs/changes.json";

    // The def the data mod patches a field of, and the first field that def answers.
    private const string TheThing = "def/sample:thing-001";
    private const string TheCountField = "count";

    // The count the mod's file patches onto that thing, and the one an editor's save leaves in its place.
    private const string PatchedCount = "\"count\": 9";
    private const string EditedCount = "\"count\": 11";
    private const long CountTheModPatches = 9;
    private const long CountTheEditWrites = 11;

    private static readonly DateTimeOffset Now = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);

    // A reload is noticed, prepared off the tick loop and swapped in at a tick, so nothing here waits for it
    // unless it never comes.
    private static readonly TimeSpan ReloadPatience = TimeSpan.FromSeconds(20);

    private RunsFolder _runs = null!;

    [SetUp]
    public void MakeTheRunsFolder() => _runs = RunsFolder.Create();

    [TearDown]
    public void RemoveTheRunsFolder() => _runs.Dispose();

    [Test]
    public void Serve_AFieldOfTheShippedDataModIsEdited_AnswersTheEditedValueWithoutARestart()
    {
        using var folder = WatchFolder.Create();
        folder.CopyFrom(BasePackFolder, BasePack.Folder);
        folder.CopyFrom(ModFolder, SampleDataModValidateTests.Folder);
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(TheSampleWorldOf(folder)));
        var before = TheCountOfTheThing();

        folder.SaveAtomically(ChangesFile, TheChangesFileWith(folder, EditedCount));
        var after = TheCountOfTheThingOnceItIs(CountTheEditWrites);
        var exitCode = StopAndWaitFor(serving);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(Ok), serving.Problems);
            Assert.That(before, Is.EqualTo(CountTheModPatches), "the world did not start on the mod's number");
            Assert.That(after, Is.EqualTo(CountTheEditWrites), "the saved value never reached the served world");
        });
    }

    // The mod's file as an editor leaves it after the one patched value this test rewrites.
    private static string TheChangesFileWith(WatchFolder folder, string count)
    {
        var text = File.ReadAllText(folder.PathOf(ChangesFile));
        Assert.That(text, Does.Contain(PatchedCount), $"the shipped mod no longer patches '{PatchedCount}'");
        return text.Replace(PatchedCount, count, StringComparison.Ordinal);
    }

    // A reload lands at the start of a tick, so the world has to be run on for a save to show: each turn
    // steps it once and reads the def again, until the saved value is there or the patience runs out.
    private long TheCountOfTheThingOnceItIs(long wanted)
    {
        var answered = 0L;
        _ = SpinWait.SpinUntil(() => (answered = TheCountOfTheThing()) == wanted, ReloadPatience);
        return answered;
    }

    private long TheCountOfTheThing()
    {
        StepIt();
        var queried = TheBinary(
            ["call", "world:query", "--query", TheThing, "--runs", _runs.Path], out var answered, out var refused);
        Assert.That(queried, Is.EqualTo(Ok), refused);

        using var page = JsonDocument.Parse(answered);
        var field = page.RootElement.GetProperty("result").GetProperty("state").GetProperty("fields")[0];
        Assert.That(field.GetProperty("path").GetString(), Is.EqualTo(TheCountField));
        return long.Parse(field.GetProperty("value").GetString()!, CultureInfo.InvariantCulture);
    }

    private void StepIt()
    {
        var stepped = TheBinary(["call", "world:step", "--runs", _runs.Path], out _, out var refusedTheStep);
        Assert.That(stepped, Is.EqualTo(Ok), refusedTheStep);
    }

    private int StopAndWaitFor(Serving serving)
    {
        var stopped = TheBinary(["call", "host:stop", "--runs", _runs.Path], out _, out var error);
        Assert.That(stopped, Is.EqualTo(Ok), error);
        return serving.WaitForItToEnd();
    }

    private Serving StartServing(string scenario) => Serving.Start(
        ["serve", scenario, "--runs", _runs.Path, "--threads", OneThread], _runs, new FakeClock(Now), TheModules);

    private static int TheBinary(string[] args, out string output, out string error)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(args, written, problems, new FakeClock(Now), TheModules);
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }

    private static ModuleCatalog TheModules => new(() => new SampleModule(), () => new EngineDefsModule());

    // The packs the engine ships, copied where an editor may save: the base pack a game's content would be
    // and the data mod beside it, both loaded the one way a pack is loaded.
    private static string TheSampleWorldOf(WatchFolder folder) =>
        $$"""
        {
          "formatVersion": 3,
          "name": "test:served-mod-def",
          "packs": [{{Named(folder.PathOf(BasePackFolder))}}, {{Named(folder.PathOf(ModFolder))}}],
          "modules": [
            { "id": "sample:base", "version": "1.0.0" },
            { "id": "engine:defs", "version": "1.0.0" }
          ],
          "seed": 5,
          "ticks": 2,
          "assertions": []
        }
        """;

    private static string Named(string pack) =>
        FormattableString.Invariant($"\"{pack.Replace('\\', '/')}\"");
}
