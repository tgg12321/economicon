// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using Economicon.Sim;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Cli.Tests;

/// <summary>
/// What a serve does with an edit to a pack its scenario named: it reads the content again in the background,
/// stages it and swaps it into the world at the start of a tick, so the world a client is querying answers the
/// edited number without the serve being restarted (goal.md, "Reach it through the control API").
/// </summary>
public class ServedReloadTests
{
    private const int Ok = 0;

    // Nothing here splits its work, so the served world is given the one thread that calls it.
    private const string OneThread = "1";

    // The shelf column the module fills from the database the world is running on that tick, which is the one
    // a reload swaps; the column before it keeps the number the world started on.
    private const string TheReloadedCount = ShelfModule.Stock + "/0/3";
    private const string TheCountItStartedOn = ShelfModule.Stock + "/0/1";

    private const long CountTheModWrites = 4;
    private const long CountTheEditWrites = 7;

    private static readonly DateTimeOffset Now = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);

    // A reload has to be noticed, read in the background and then swapped in at a tick: longer than the quiet
    // window a watch settles a burst of file-system events over, and nothing waits for it unless it never comes.
    private static readonly TimeSpan ReloadPatience = TimeSpan.FromSeconds(20);

    private RunsFolder _runs = null!;

    [SetUp]
    public void MakeTheRunsFolder() => _runs = RunsFolder.Create();

    [TearDown]
    public void RemoveTheRunsFolder() => _runs.Dispose();

    // The first of the goal's reaches: an edit to a pack the scenario named reaches the world the serve is
    // holding, and the existing state query is what answers the new number.
    [Test]
    public void Serve_APackItWatchesIsEdited_AnswersTheNewValueWithoutARestart()
    {
        using var packs = PackFolder.Create();
        using var scenarios = ScenarioFolder.Create();
        var mod = TheModPatchingTheCount(packs, CountTheModWrites);
        using var serving = StartServing(scenarios.Write(TheShelfWorld(mod)));
        var before = TheNumberAnsweredFor(TheReloadedCount);

        TheCountPatchedTo(mod, CountTheEditWrites);
        var after = TheReloadedCountOnceItIs(CountTheEditWrites);
        var startedOn = TheNumberAnsweredFor(TheCountItStartedOn);
        var exitCode = StopAndWaitFor(serving);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(Ok), serving.Problems);
            Assert.That(before, Is.EqualTo(CountTheModWrites), "the world did not start on the mod's number");
            Assert.That(after, Is.EqualTo(CountTheEditWrites), "the edit never reached the served world");
            Assert.That(
                startedOn,
                Is.EqualTo(CountTheModWrites),
                "a reload must not change what a system resolved before the world ran");
        });
    }

    // A pack of its own so the test can rewrite it: the sample base pack lives in the checkout, and a test
    // never writes there.
    private static string TheModPatchingTheCount(PackFolder packs, long count)
    {
        var mod = packs.Pack(
            "shelfmod",
            PackFolder.Manifest("shelf.mod", dependencies: "sample"),
            ("defs/changes.json", TheCountPatch(count)));
        return mod;
    }

    private static void TheCountPatchedTo(string mod, long count) => File.WriteAllText(
        Path.Combine(mod, "defs", "changes.json"),
        TheCountPatch(count),
        new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

    private static string TheCountPatch(long count) =>
        FormattableString.Invariant($$"""
            [
              {
                "type": "sample:thing",
                "id": "{{ShelfModule.Thing}}",
                "patch": { "count": {{count}} }
              }
            ]
            """);

    private static string TheShelfWorld(string mod) =>
        $$"""
        {
          "formatVersion": 3,
          "name": "test:served-reload",
          "packs": [{{Named(BasePack.Folder)}}, {{Named(mod)}}],
          "modules": [
            { "id": "sample:base", "version": "1.0.0" },
            { "id": "shelf:mod", "version": "1.0.0" },
            { "id": "engine:defs", "version": "1.0.0" }
          ],
          "seed": 5,
          "ticks": 2,
          "assertions": []
        }
        """;

    private static string Named(string pack) =>
        FormattableString.Invariant($"\"{pack.Replace('\\', '/')}\"");

    // A reload lands at the start of a tick, so the world has to be run on for one to show: each turn steps it
    // once and reads the shelf, until the edited number is there or the patience runs out.
    private long TheReloadedCountOnceItIs(long wanted)
    {
        var answered = 0L;
        _ = SpinWait.SpinUntil(
            () => (answered = TheNumberAnsweredFor(TheReloadedCount)) == wanted, ReloadPatience);
        return answered;
    }

    private long TheNumberAnsweredFor(string query)
    {
        var stepped = TheBinary(["call", "world:step", "--runs", _runs.Path], out _, out var refusedTheStep);
        Assert.That(stepped, Is.EqualTo(Ok), refusedTheStep);

        var queried = TheBinary(
            ["call", "world:query", "--query", query, "--runs", _runs.Path], out var answer, out var refused);
        Assert.That(queried, Is.EqualTo(Ok), refused);

        using var answered = JsonDocument.Parse(answer);
        return answered.RootElement.GetProperty("result").GetProperty("state").GetProperty("value").GetInt64();
    }

    private int StopAndWaitFor(Serving serving)
    {
        var stopped = TheBinary(["call", "host:stop", "--runs", _runs.Path], out _, out var error);
        Assert.That(stopped, Is.EqualTo(Ok), error);
        return serving.WaitForItToEnd();
    }

    private Serving StartServing(string scenario) => Serving.Start(
        ["serve", scenario, "--runs", _runs.Path, "--threads", OneThread], _runs, new FakeClock(Now), TheMods);

    private static int TheBinary(string[] args, out string output, out string error)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(args, written, problems, new FakeClock(Now), TheMods);
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }

    private static ModuleCatalog TheMods =>
        new(() => new SampleModule(), () => new ShelfModule(), () => new EngineDefsModule());
}
