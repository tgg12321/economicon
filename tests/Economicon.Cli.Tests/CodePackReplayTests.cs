// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Content;
using Economicon.Mods;
using Economicon.Persistence;
using Economicon.Sim;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// Playing a recorded run of a pack that carries code back through the verbs a player and an agent reach
/// for (work/m6-code-fingerprint/goal.md, "Replays and sessions"): <c>econ replay</c> and <c>econ bisect</c>
/// load the code the packs they are given carry, so a playback runs on the module that code brings and is
/// held to the very build the recording was made on. The mod is built twice under one assembly name, one
/// module ID and one version, and neither build is referenced for its types or lies beside the tests:
/// nothing but the bytes a pack carries tells the two apart.
/// </summary>
public class CodePackReplayTests
{
    private const int Ok = 0;

    /// <summary>What a playback refused over content the playback did not load leaves the shell.</summary>
    private const int OverOtherContent = 3;

    private const string OneThread = "1";

    private const string ReplayFile = "replay.erpl";

    /// <summary>How many ticks a run of the pack plays, and how many the longer run of a bisect plays.</summary>
    private const int Ticks = 4;

    private const int LongerTicks = 6;

    /// <summary>
    /// The pack ID both builds are shipped under. A module is namespaced by the pack that brings it, so the
    /// pack carrying this mod has to be named for the module's own namespace.
    /// </summary>
    private const string ThePack = "testrebuilt";

    /// <summary>The module the mod's assembly declares, which no catalog the engine ships has.</summary>
    private const string TheModulesId = "testrebuilt:count";

    private static readonly DateTimeOffset Now = new(2026, 12, 23, 9, 0, 0, TimeSpan.Zero);

    private RunsFolder _runs = null!;
    private ScenarioFolder _scenarios = null!;

    [SetUp]
    public void MakeTheFolders()
    {
        _runs = RunsFolder.Create();
        _scenarios = ScenarioFolder.Create();
    }

    [TearDown]
    public void RemoveTheFolders()
    {
        _runs.Dispose();
        _scenarios.Dispose();
    }

    /// <summary>
    /// Catches a playback that loads no pack code: the module the recording names comes from the pack alone,
    /// so a verb that reads the packs for their defs and not for their code has no world to build at all.
    /// </summary>
    [Test]
    public void Replay_OfARecordingOverAPackCarryingCode_GivenThatPack_ReachesEveryCheckpoint()
    {
        using var packs = PackFolder.Create();
        var pack = packs.PackCarrying(ThePack, TheBuild("one"));
        var recording = TheRecordingOfARunOver(pack);
        var checkpoints = TheCheckpointsIn(recording);

        var exitCode = TheVerb(
            ["replay", recording, "--pack", pack, "--threads", OneThread, "--json"],
            out var output,
            out var error);

        var played = JsonDocument.Parse(output).RootElement;
        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(played.GetProperty("pass").GetBoolean(), Is.True, "the playback held");
            Assert.That(checkpoints, Is.GreaterThan(0), "there is a trail to hold it to");
            Assert.That(
                played.GetProperty("checkpointsCompared").GetInt32(),
                Is.EqualTo(checkpoints),
                "every checkpoint the recording holds was compared");
            Assert.That(
                played.GetProperty("modules")[0].GetProperty("id").GetString(),
                Is.EqualTo(TheModulesId),
                "the playback ran on the module the pack's code brought");
        });
    }

    /// <summary>
    /// The same recording played back over the other build of that mod, which nothing but its bytes tells
    /// from the first: refused before a tick runs, naming the pack, the file and both builds' hashes, and
    /// refused by the verb rather than only by the engine behind it.
    /// </summary>
    [Test]
    public void Replay_OfThatRecording_GivenTheOtherBuildOfTheMod_IsRefusedNamingThePackAndBothHashes()
    {
        using var recorded = PackFolder.Create();
        using var rebuilt = PackFolder.Create();
        var recording = TheRecordingOfARunOver(recorded.PackCarrying(ThePack, TheBuild("one")));
        var otherBuild = rebuilt.PackCarrying(ThePack, TheBuild("two"));

        var exitCode = TheVerb(
            ["replay", recording, "--pack", otherBuild, "--threads", OneThread],
            out var output,
            out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(OverOtherContent), error);
            Assert.That(error, Does.Contain(TheRecordedCodeIn(recording)), "the build the recording was made on");
            Assert.That(error, Does.Contain(TheCodeOf(otherBuild)), "the build the playback was given");
            Assert.That(output, Is.Empty);
        });
    }

    /// <summary>
    /// Two runs of one pack that carries code, one longer than the other, compared: their trails agree at
    /// every tick they share and the longer one's tail is walked, so both runs really are re-simulated on
    /// the module that code brings. Equal-length runs would be answered from the trails alone, which says
    /// nothing about whether the search can build a world at all.
    /// </summary>
    [Test]
    public void Bisect_OverTwoRunsOfAPackCarryingCode_ReSimulatesBothOnThatCode_AndFindsNoParting()
    {
        using var packs = PackFolder.Create();
        var pack = packs.PackCarrying(ThePack, TheBuild("one"));
        var first = TheRecordingOfTheRunOf(_scenarios.Write(TheScenarioOver(pack)));
        var second = TheRecordingOfTheRunOf(_scenarios.Write(TheScenarioOver(pack, LongerTicks)));

        var exitCode = TheVerb(
            ["bisect", first, second, "--pack", pack, "--threads", OneThread, "--json"],
            out var output,
            out var error);

        var report = JsonDocument.Parse(output).RootElement;
        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(report.GetProperty("tick").ValueKind, Is.EqualTo(JsonValueKind.Null), "they part ways");
            Assert.That(report.GetProperty("reSimulations").GetInt32(), Is.EqualTo(2), "both were played again");
        });
    }

    /// <summary>
    /// The same two runs compared over the other build of the mod: the search is refused rather than
    /// re-simulated on code neither run was made with, and says so naming the pack and both hashes.
    /// </summary>
    [Test]
    public void Bisect_OverTwoRunsOfAPackCarryingCode_GivenTheOtherBuild_SaysItCannotCompareThem()
    {
        using var recorded = PackFolder.Create();
        using var rebuilt = PackFolder.Create();
        var recordedOver = recorded.PackCarrying(ThePack, TheBuild("one"));
        var first = TheRecordingOfTheRunOf(_scenarios.Write(TheScenarioOver(recordedOver)));
        var second = TheRecordingOfTheRunOf(_scenarios.Write(TheScenarioOver(recordedOver, LongerTicks)));
        var otherBuild = rebuilt.PackCarrying(ThePack, TheBuild("two"));

        var exitCode = TheVerb(
            ["bisect", first, second, "--pack", otherBuild, "--threads", OneThread],
            out var output,
            out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(OverOtherContent), error);
            Assert.That(error, Does.Contain("Cannot compare the two runs"));
            Assert.That(error, Does.Contain(TheRecordedCodeIn(first)), "the build the recordings were made on");
            Assert.That(error, Does.Contain(TheCodeOf(otherBuild)), "the build the search was given");
            Assert.That(output, Is.Empty);
        });
    }

    /// <summary>
    /// A playback over a pack whose manifest says it carries no code, with a file under its code folder that
    /// is no assembly at all: the playback plays, which it could not if anything had opened that file. This
    /// is the goal's "nothing moves without code mods" item at the verb.
    /// </summary>
    [Test]
    public void Replay_OfARecordingOverAPackThatCarriesNoCode_OpensNothingUnderItsCodeFolder()
    {
        using var packs = PackFolder.Create();
        var pack = packs.Pack(
            "plain",
            PackFolder.Manifest("plain"),
            (PackFolder.CodePath, "these bytes are no assembly, and nothing is to open them"));
        var recording = TheRecordingOfTheRunOf(
            _scenarios.Write(TheScenarioOf(pack, TheDispatchDesk, TheDispatchDesksModule)),
            TheDispatchDesksCatalog);

        var exitCode = TheVerb(
            ["replay", recording, "--pack", pack, "--threads", OneThread, "--json"],
            out var output,
            out var error,
            TheDispatchDesksCatalog);

        var played = JsonDocument.Parse(output).RootElement;
        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(played.GetProperty("pass").GetBoolean(), Is.True, "the playback held");
        });
    }

    /// <summary>The module the mod compiled into these tests brings, which needs no pack of its own.</summary>
    private static ModuleCatalog TheDispatchDesksCatalog => new(() => new DispatchModule());

    private static string TheDispatchDesksModule => new DispatchModule().Id.ToString();

    private const string TheDispatchDesk = "test:over-a-pack-that-carries-no-code";

    // The build of the mod the test's own build staged where only a pack can reach it: read as bytes, so
    // nothing of this assembly ever knows one of the mod's types.
    private static byte[] TheBuild(string which) =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "rebuilds", which, "TestMod.Rebuilt.dll"));

    /// <summary>
    /// A world of the module the pack's code brings, which registers nothing: the run proves the load and
    /// the playback proves it was the same code, and neither says anything about what a mod may do.
    /// </summary>
    private static string TheScenarioOver(string pack, int ticks = Ticks) =>
        TheScenarioOf(pack, "test:a-rebuilt-mods-pack", TheModulesId, ticks);

    private static string TheScenarioOf(string pack, string name, string module, int ticks = Ticks) =>
        $$"""
        {
          "formatVersion": 3,
          "name": "{{name}}",
          "packs": ["{{pack.Replace('\\', '/')}}"],
          "modules": [{ "id": "{{module}}", "version": "1.0.0" }],
          "seed": 3,
          "ticks": {{ticks}},
          "settings": { "checkpointInterval": 1 },
          "assertions": []
        }
        """;

    private static int TheCheckpointsIn(string recording)
    {
        using var file = File.OpenRead(recording);
        return Replay.ReadFrom(file, new ReplayReadLimits()).Checkpoints.Count;
    }

    /// <summary>
    /// The code of this pack as a refusal names it: the pack, the file and the hash of the bytes the loader
    /// would take them from, read through the same public calls a host loads a pack's code by.
    /// </summary>
    private static string TheCodeOf(string pack)
    {
        using var packs = PackSet.Open([pack]);
        var loaded = LoadedCode.Of(packs);
        Assert.That(loaded.Fingerprinted, Has.Length.EqualTo(1), "the pack carries the one assembly");
        return Named(loaded.Fingerprinted[0]);
    }

    /// <summary>The code this recording's head says the run it recorded was made on, named the same way.</summary>
    private static string TheRecordedCodeIn(string recording)
    {
        using var file = File.OpenRead(recording);
        var recorded = Replay.ReadFrom(file, new ReplayReadLimits()).Content.Code;
        Assert.That(recorded, Has.Length.EqualTo(1), "the run was made over the one assembly");
        return Named(recorded[0]);
    }

    private static string Named(FingerprintedCode assembly) => FormattableString.Invariant(
        $"pack '{assembly.PackId}' file '{assembly.Path}' 0x{assembly.Hash:X16}");

    private static int TheVerb(
        string[] arguments, out string output, out string error, ModuleCatalog? catalog = null)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(
            arguments, written, problems, new FakeClock(Now), catalog ?? new ModuleCatalog());
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }

    private string TheRecordingOfARunOver(string pack) =>
        TheRecordingOfTheRunOf(_scenarios.Write(TheScenarioOver(pack)));

    // A run folder is named by the second it started and random digits, so two runs of one test sort in no
    // order a test may rely on: the folder this run left is the one that was not there before it.
    private string TheRecordingOfTheRunOf(string scenario, ModuleCatalog? catalog = null)
    {
        var before = _runs.Runs();
        var exitCode = TheVerb(
            ["run", scenario, "--runs", _runs.Path, "--threads", OneThread],
            out _,
            out var error,
            catalog);
        Assert.That(
            (exitCode, error),
            Is.EqualTo((Ok, string.Empty)),
            "the recording a playback is held to has to be a run that happened");
        var left = _runs.Runs().Except(before, StringComparer.Ordinal).ToArray();
        Assert.That(left, Has.Length.EqualTo(1), "the run left one folder");
        return Path.Combine(left[0], ReplayFile);
    }
}
