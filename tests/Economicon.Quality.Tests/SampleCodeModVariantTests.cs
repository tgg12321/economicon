// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The two ways the sample mod could be written that the engine must not let past, each built as the sample
/// itself is built - copied out of the checkout and restored from the packages this checkout packs, so the
/// SDK package is the whole of what the build had (work/m6-sample-mod/goal.md, *Done when*). A variant
/// declaring the authority tier is refused when a lockstep session starts, naming the mod's own system, and
/// runs on its own as before; a variant whose tick calls a banned API never builds at all.
/// </summary>
// Slow because each variant is restored and compiled from the packed feed, and the first one is then run
// twice through econ.
[Category("Slow")]
public class SampleCodeModVariantTests
{
    /// <summary>
    /// The ticks the authority-tier variant's solo run takes: enough that the run is a run and its report
    /// carries a hash trail, and few enough to cost a second.
    /// </summary>
    private const int Ticks = 4;

    /// <summary>The peers the same scenario is offered to, which is the fewest a lockstep session has.</summary>
    private const int Peers = 2;

    /// <summary>
    /// The ID of the system the mod registers, which is the one the refusal has to name: the engine reads
    /// the tier off the assembly the loader opened, so what it refuses is the mod's own code and not the
    /// engine's (samples/SampleCodeMod/TallyModule.cs).
    /// </summary>
    private const string TheModsSystem = "sample.code:tallying";

    /// <summary>The code <c>econ</c> leaves when the engine itself says no (src/Economicon.Cli/ExitCode.cs).</summary>
    private const int EngineError = 3;

    /// <summary>The one error a build may fail with here: the banned API analyzer's (quality/ reads it too).</summary>
    private static readonly string[] OnlyTheBannedSymbolError = ["RS0030"];

    // The tier line of the committed project, and the same line naming the tier whose results hold on one
    // machine. Replaced in the copy rather than passed to the build, so what the variant changes is the one
    // line of the project file a modder writes it on.
    private const string TierL = "<EconomiconSimTier>L</EconomiconSimTier>";
    private const string TierA = "<EconomiconSimTier>A</EconomiconSimTier>";

    // The line the mod's tick adds a part's step with, and the same line routed through System.Math, which
    // every simulation assembly is banned from calling (quality/BannedSymbols.Sim.txt). A modder reaching
    // for the framework's arithmetic is the mistake this is: the ban's message names what to use instead.
    private const string TheTicksArithmetic = "tallied[row] = checked(tallied[row] + step[row]);";
    private const string TheSameArithmeticThroughSystemMath =
        "tallied[row] = checked(tallied[row] + Math.Abs(step[row]));";

    private static readonly TimeSpan RunTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(3));

    // The econ built beside these tests, which is the program a player's game runs.
    private static readonly string Econ = Path.Combine(AppContext.BaseDirectory, "econ.dll");

    private ScratchFolder _authorityTier = null!;
    private ScratchFolder _bannedCall = null!;
    private BuildResult _authorityTierBuild = null!;
    private BuildResult _bannedCallBuild = null!;
    private CommandResult _offeredToPeers = null!;
    private CommandResult _ranAlone = null!;

    [OneTimeSetUp]
    public async Task BuildBothVariantsAndRunTheAuthorityTierOneAsync()
    {
        _authorityTier = ScratchFolder.CreateOutsideTheRepository();
        _bannedCall = ScratchFolder.CreateOutsideTheRepository();

        _authorityTierBuild = await SampleCodeModBuild.VariantInAsync(_authorityTier, DeclareTheAuthorityTier);
        _bannedCallBuild = await SampleCodeModBuild.VariantInAsync(_bannedCall, CallSystemMathInTheTick);
        if (_authorityTierBuild.ExitCode != 0)
        {
            return;
        }

        // One scenario of one pack list, offered to a lockstep session of two peers and then run on its own:
        // what differs between the two runs is only how many machines the run is for.
        string[] packs =
            [SampleCodeModScenario.TheBasePack, SampleCodeModBuild.PackIn(_authorityTier)];
        _offeredToPeers = await RunAsync(
            "peered", packs, "--peers", Peers.ToString(CultureInfo.InvariantCulture));
        _ranAlone = await RunAsync("alone", packs, "--runs", _authorityTier.PathOf("runs-alone"));
    }

    [OneTimeTearDown]
    public void RemoveTheFolders()
    {
        _authorityTier.Dispose();
        _bannedCall.Dispose();
    }

    /// <summary>
    /// A variant that declares the authority tier still builds and still lays out its pack: the tier is what
    /// a run is for, not a fault in the mod, and the refusal below has to be the engine's rather than a
    /// build that never produced a pack to load.
    /// </summary>
    [Test]
    public void BuildOfTheVariantDeclaringTheAuthorityTier_SucceedsAndLaysOutItsPack()
    {
        Assert.Multiple(() =>
        {
            Assert.That(_authorityTierBuild.ExitCode, Is.Zero, _authorityTierBuild.Output);
            Assert.That(
                Path.Combine(SampleCodeModBuild.PackIn(_authorityTier), "code", "SampleCodeMod.dll"),
                Does.Exist);
        });
    }

    /// <summary>
    /// The same scenario offered to two peers of one lockstep game is refused before a tick is run, and the
    /// refusal names the mod's own system and the tier it came to the engine stamped with (goal.md, *Done
    /// when*). The bug this catches is a mod whose code the engine ticks in a multiplayer game without ever
    /// reading the tier its author declared - which no run of one world can show, because one world is
    /// exactly what the authority tier is for.
    /// </summary>
    [Test]
    public void TheAuthorityTierVariantOfferedToTwoPeers_IsRefusedNamingTheModsOwnSystem()
    {
        Assert.That(_authorityTierBuild.ExitCode, Is.Zero, _authorityTierBuild.Output);
        using var answer = JsonDocument.Parse(_offeredToPeers.StandardOutput);
        var refused = answer.RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(_offeredToPeers.ExitCode, Is.EqualTo(EngineError), _offeredToPeers.Output);
            Assert.That(refused.GetProperty("pass").GetBoolean(), Is.False, _offeredToPeers.Output);
            Assert.That(refused.GetProperty("what").GetString(), Is.EqualTo("a system of the authority tier"));
            Assert.That(refused.GetProperty("found").GetString(), Is.EqualTo(TheModsSystem));

            // The line a person reads, on the error stream: it names the mod's system, the tier and that a
            // tier A result holds on one machine, so a modder knows which of their systems to move.
            Assert.That(_offeredToPeers.StandardError, Does.Contain($"system '{TheModsSystem}'"));
            Assert.That(_offeredToPeers.StandardError, Does.Contain("tier A assembly"));
        });
    }

    /// <summary>
    /// The same world the peers were refused runs on its own, every tick of it, and its report says it holds
    /// on one machine and which system makes it so (goal.md, *Done when*). The bug this catches is an engine
    /// that treats the authority tier as a fault in the mod rather than as what one machine may run - a
    /// single-player game with this mod would refuse to start - and a report that leaves the reason out,
    /// which is the only thing that tells a reader these hashes cannot be compared with another machine's.
    /// </summary>
    [Test]
    public void TheAuthorityTierVariantRunAlone_RunsEveryTickAndItsReportSaysWhyItHoldsOnOneMachine()
    {
        Assert.That(_authorityTierBuild.ExitCode, Is.Zero, _authorityTierBuild.Output);
        var report = TheReportOfTheRunAlone();
        var single = report.GetProperty("singleMachine");
        Assert.Multiple(() =>
        {
            Assert.That(_ranAlone.ExitCode, Is.Zero, _ranAlone.Output);
            Assert.That(report.GetProperty("hashTrail").GetArrayLength(), Is.EqualTo(Ticks));

            Assert.That(single.GetProperty("is").GetBoolean(), Is.True);
            Assert.That(
                single.GetProperty("systems").EnumerateArray().Select(system => system.GetString()),
                Is.EqualTo(new[] { TheModsSystem }));
            Assert.That(single.GetProperty("why").GetString(), Does.Contain(TheModsSystem));
        });
    }

    /// <summary>
    /// A variant whose tick calls a banned API fails its own build, with the engine's own error and nothing
    /// else, naming the call and what to use instead - and the SDK package is the whole of what that build
    /// had, so the rule travelled to the modder's folder rather than living in this checkout (goal.md, *Done
    /// when*). The bug this catches is an SDK package that ships the engine's assemblies without the rules
    /// they are written under, which no build inside this repository would ever show.
    /// </summary>
    [Test]
    public void BuildOfTheVariantCallingABannedApi_FailsWithTheEnginesOwnErrorNamingTheCall()
    {
        Assert.Multiple(() =>
        {
            Assert.That(_bannedCallBuild.ExitCode, Is.Not.Zero, _bannedCallBuild.Output);
            Assert.That(
                _bannedCallBuild.Errors.Select(error => error.Code),
                Is.EqualTo(OnlyTheBannedSymbolError),
                _bannedCallBuild.Output);
            Assert.That(
                _bannedCallBuild.Errors.Select(error => error.Message),
                Has.All.Contains("'Math'"),
                _bannedCallBuild.Output);
            Assert.That(
                _bannedCallBuild.Errors.Select(error => error.Message),
                Has.All.Contains("Use DMath in tier L"),
                _bannedCallBuild.Output);

            // And no pack: a build that failed lays out nothing for a game to load.
            Assert.That(SampleCodeModBuild.PackIn(_bannedCall), Does.Not.Exist);
        });
    }

    // The tier the project declares, changed in the copy: one line, and the build fails loudly here rather
    // than quietly proving nothing if the committed project ever stops writing it this way.
    private static void DeclareTheAuthorityTier(string mod) =>
        ReplaceOnce(Path.Combine(mod, "SampleCodeMod.csproj"), TierL, TierA);

    // The mod's own tick, routed through the framework's arithmetic instead of its own.
    private static void CallSystemMathInTheTick(string mod) =>
        ReplaceOnce(Path.Combine(mod, "TallyModule.cs"), TheTicksArithmetic, TheSameArithmeticThroughSystemMath);

    private static void ReplaceOnce(string file, string find, string replacement)
    {
        var text = File.ReadAllText(file);
        var occurrences = text.Split(find).Length - 1;
        if (occurrences != 1)
        {
            throw new InvalidOperationException(
                $"'{Path.GetFileName(file)}' holds '{find}' {occurrences} times, so the variant this test "
                + "builds is not the change it means to make. Follow the committed sample's wording.");
        }

        File.WriteAllText(file, text.Replace(find, replacement, StringComparison.Ordinal));
    }

    private JsonElement TheReportOfTheRunAlone() =>
        JsonDocument.Parse(File.ReadAllText(Directory
            .EnumerateFiles(_authorityTier.PathOf("runs-alone"), "report.json", SearchOption.AllDirectories)
            .Single())).RootElement;

    private async Task<CommandResult> RunAsync(string run, string[] packs, params string[] options) =>
        await Command.RunAsync(
            Worktree.Root,
            RunTimeout,
            "dotnet",
            [
                Econ, "run", SampleCodeModScenario.WrittenIn(_authorityTier, run, Ticks, packs),
                "--json", .. options,
            ]);
}
