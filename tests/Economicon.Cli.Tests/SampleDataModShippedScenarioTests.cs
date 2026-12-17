// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Sim;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Cli.Tests;

/// <summary>
/// The <c>pack-mod-load</c> scenario the engine ships: the one shipped file whose world is built from a base
/// pack and a data mod that patches it. Its claims are about the one number the mod changes, so a run of it
/// proves the shipped binary loads a mod's files after the pack they change and runs the world the two come
/// to together.
/// </summary>
public class SampleDataModShippedScenarioTests
{
    private const int Ok = 0;

    // What a replay refused over content the playback did not load leaves the shell (design section 9).
    private const int OverOtherContent = 3;

    private const string OneThread = "1";

    /// <summary>The ID the data mod's manifest declares, which a refusal names it by.</summary>
    private const string TheMod = "sample.mod";

    /// <summary>Where the data mod's files lie beside a binary, under the path they have in the repository.</summary>
    internal static string ModPack =>
        System.IO.Path.Combine(AppContext.BaseDirectory, "samples", "SampleDataMod", "pack");

    /// <summary>The shipped file, as it is published beside the binary.</summary>
    internal static string Path =>
        System.IO.Path.Combine(AppContext.BaseDirectory, "scenarios", "pack-mod-load.json");

    // The modules the file names, in the order it names them: the grid whose cells carry the fill step, the
    // engine's own def types for the world settings and the tunable default, and the base pack's module for
    // the def types its own defs are of. The data mod carries no code, so it brings no module.
    private static readonly string[] ThePackModLoad = ["engine:autosave-load", "engine:defs", "sample:base"];

    private RunsFolder _runs = null!;

    [SetUp]
    public void MakeTheRunsFolder() => _runs = RunsFolder.Create();

    [TearDown]
    public void RemoveTheRunsFolder() => _runs.Dispose();

    [Test]
    public void TheShippedPackModLoadScenario_NamesBothPacksBesideTheBinary_AndClaimsTheFillTheModGives()
    {
        var scenario = ScenarioFile.ReadFrom(Path);

        var modules = ModuleCatalog.OfTheEngine.Build(scenario);

        Assert.Multiple(() =>
        {
            Assert.That(scenario.Name.ToString(), Is.EqualTo("engine:pack-mod-load"));
            Assert.That(
                scenario.Packs,
                Is.EqualTo(new[]
                {
                    System.IO.Path.GetFullPath(BasePack.Folder),
                    System.IO.Path.GetFullPath(ModPack),
                }));
            Assert.That(ModuleIdsOf(modules), Is.EqualTo(ThePackModLoad));

            // Claims about the grid the autosave load registers, whose cells carry the fill step: the base
            // pack sets that step and the data mod patches it, so a world built without the mod's file
            // fails every one of them.
            Assert.That(scenario.Assertions, Is.Not.Empty);
            Assert.That(
                scenario.Assertions.Select(claim => claim.Select?.Id.ToString()),
                Is.All.EqualTo(AutosaveLoadModule.GridId.ToString()));
        });
    }

    /// <summary>
    /// The mod's number and not the base pack's: the grid is filled before the first tick from the fill step
    /// the loaded defs come to, so the claims hold only where the mod's patch reached the tunable default.
    /// </summary>
    [Test]
    public void Run_OnTheShippedPackModLoadScenario_ExitsZero_AndSaysItsWorldWasBuiltFromBothPacks()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["run", Path, "--runs", _runs.Path], output, error, TimeProvider.System, ModuleCatalog.OfTheEngine);

        var report = JsonDocument.Parse(
            File.ReadAllBytes(System.IO.Path.Combine(_runs.Runs()[0], "report.json"))).RootElement;
        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error.ToString()), Is.EqualTo((Ok, string.Empty)));
            Assert.That(
                output.ToString(),
                Does.Contain("World built from 2 packs: sample 1.0.0, sample.mod 1.0.0"));

            var claims = report.GetProperty("assertions").EnumerateArray().ToArray();
            Assert.That(claims, Is.Not.Empty);
            Assert.That(claims.Select(claim => claim.GetProperty("pass").GetBoolean()), Is.All.True);
        });
    }

    /// <summary>
    /// The replay of that run played back without the mod: the recording carries the packs its world was
    /// built from, so a playback handed the base pack alone is refused before a tick runs, naming the pack
    /// it has not. The exit code is the engine's own, not a usage error: the command line named the packs
    /// it was given and nothing failed in a playback that never ran (goal.md, "A refused replay over a
    /// missing pack exits 3").
    /// </summary>
    [Test]
    public void Replay_OfARunOverBothPacks_GivenTheBasePackAlone_RefusesItNamingTheModAndExitsThree()
    {
        var recording = TheRecordingOfARun();

        var exitCode = TheVerb(
            ["replay", recording, "--pack", BasePack.Folder, "--threads", OneThread, "--json"],
            out var output,
            out var error);

        var refusal = JsonDocument.Parse(output).RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(OverOtherContent));
            Assert.That(error, Does.Contain(TheMod), "the pack it has not is said to a person too");
            Assert.That(refusal.GetProperty("pass").GetBoolean(), Is.False);
            Assert.That(refusal.GetProperty("what").GetString(), Is.EqualTo("the pack list"));
            Assert.That(refusal.GetProperty("recorded").GetString(), Does.Contain(TheMod));
            Assert.That(refusal.GetProperty("here").GetString(), Does.Contain("missing"));
            Assert.That(
                refusal.GetProperty("recordedContent").GetString(),
                Does.Contain(TheMod),
                "the whole fingerprint of the run, with its parts");
            Assert.That(refusal.GetProperty("contentHere").GetString(), Does.Not.Contain(TheMod));
        });
    }

    // The other side of the same claim: handed both packs the playback is the run again, so the refusal
    // above is about the mod the playback lacks and not about a replay that cannot be played at all.
    [Test]
    public void Replay_OfARunOverBothPacks_GivenBothPacks_ReachesEveryCheckpointWithNoHashDiffering()
    {
        var recording = TheRecordingOfARun();

        var exitCode = TheVerb(
            ["replay", recording, "--pack", BasePack.Folder, "--pack", ModPack, "--threads", OneThread,
                "--json"],
            out var output,
            out var error);

        var played = JsonDocument.Parse(output).RootElement;
        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(played.GetProperty("pass").GetBoolean(), Is.True, "the playback held");
            Assert.That(
                played.GetProperty("checkpointsCompared").GetInt32(),
                Is.GreaterThan(0),
                "there was a trail to hold it to");
        });
    }

    // The replay file a run of the shipped scenario leaves behind, which is the file econ replay is handed.
    private string TheRecordingOfARun()
    {
        Assert.That(TheVerb(["run", Path, "--runs", _runs.Path, "--threads", OneThread], out _, out var error),
            Is.EqualTo(Ok), error);
        return System.IO.Path.Combine(_runs.Runs()[0], "replay.erpl");
    }

    private static int TheVerb(string[] options, out string output, out string error)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(
            options, written, problems, TimeProvider.System, ModuleCatalog.OfTheEngine);
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }

    private static string[] ModuleIdsOf(IModule[] modules) => [.. modules.Select(module => module.Id.ToString())];
}
