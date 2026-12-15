// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Economicon.Core;
using Economicon.Persistence;
using NUnit.Framework;
using static Economicon.Cli.Tests.WorkshopScenario;

namespace Economicon.Cli.Tests;

/// <summary>
/// A failure bundle reaches <c>econ replay</c> in a bug report, so the verb treats it as untrusted input: a
/// bundle cut short, one recorded on other engine behaviour, and one whose run was played by a module this
/// catalog has not are each refused with a message naming what was wrong and the exit code a fault of the
/// command line uses, never with a crash and never with a pass. The reader's own bounds (a chunk claiming
/// more bytes than it has, a bundle over the caller's limit, bundles damaged at random) are proven where
/// they live, in the persistence tests.
/// </summary>
public class ReplayBundleRefusalTests
{
    /// <summary>What the verb leaves the shell for a file it will not play: a fault of the command line.</summary>
    private const int UsageError = 2;

    /// <summary>What a run of the workshop scenario leaves the shell, since its rule breaks.</summary>
    private const int ScenarioFailed = 1;

    /// <summary>Which bytes of a bundle say what engine behaviour the run was recorded on.</summary>
    private const int SimulationVersionAt = 5;

    /// <summary>What a bundle's head spends before its first text field: the magic and both versions.</summary>
    private const int TheOpeningBytes = SimulationVersionAt + sizeof(uint);

    /// <summary>The version of the stand-in mod the scenario names, which the bundle records.</summary>
    private const string TheModsVersion = "2.1.0";

    /// <summary>A failing tick far past any run of this scenario, which stops where its rule breaks.</summary>
    private const long ATickFarPastTheRun = 200_000;

    /// <summary>A failing tick a reader that believed it would be simulating until the sun goes out.</summary>
    private const long ATickNearTheEndOfTime = long.MaxValue - 1;

    /// <summary>
    /// How long a refusal of a forged failing tick may take. The run itself plays six ticks in a few hundred
    /// milliseconds, so a refusal that does not simulate is far inside this; a reader that played the ticks
    /// the forged head names would need hours. Wide enough to hold while the owner games on the machine.
    /// </summary>
    private static readonly TimeSpan LongestARefusalMayTake = TimeSpan.FromSeconds(10);

    // A bundle of this run is a few kilobytes: a tenth of it ends inside the head, a third inside the chunks.
    private const int ATenth = 10;
    private const int AThird = 3;

    // Nothing here splits its work, so each run and each playback gets the one thread that calls it.
    private const string OneThread = "1";

    private static readonly DateTimeOffset Now = new(2026, 12, 14, 8, 0, 0, TimeSpan.Zero);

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

    [TestCase(ATenth)]
    [TestCase(AThird)]
    public void Replay_OfABundleCutShort_IsRefusedNamingTheFileAndWhatRanOut(int part)
    {
        TheFailedRun();
        var whole = File.ReadAllBytes(TheBundlePath());
        File.WriteAllBytes(TheBundlePath(), whole[..(whole.Length / part)]);

        var exitCode = ReplayTheBundle(TheCatalog(Capacity), out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError), error);
            Assert.That(error, Does.Contain("failure.ebun"));
            Assert.That(error, Does.Contain("At byte"), "a clear refusal says where the bytes ran out");
            Assert.That(output, Is.Empty, "a bundle that was not read has no failure to report");
        });
    }

    /// <summary>
    /// A bundle recorded on engine behaviour this build does not have is refused the way a replay of one is:
    /// before a tick runs, naming both versions, and in JSON as the fields a tool reads without English.
    /// </summary>
    [Test]
    public void Replay_OfABundleOfAnotherEngineVersion_IsRefusedNamingBothVersions()
    {
        TheFailedRun();
        var whole = File.ReadAllBytes(TheBundlePath());
        var elsewhere = EngineInfo.SimulationVersion + 1;
        BinaryPrimitives.WriteUInt32LittleEndian(whole.AsSpan(SimulationVersionAt), (uint)elsewhere);
        File.WriteAllBytes(TheBundlePath(), whole);

        var exitCode = ReplayTheBundle(TheCatalog(Capacity), out var output, out var error);

        var refusal = JsonDocument.Parse(output).RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError), error);
            Assert.That(refusal.GetProperty("pass").GetBoolean(), Is.False);
            Assert.That(refusal.GetProperty("what").GetString(), Is.EqualTo("engine version"));
            Assert.That(refusal.GetProperty("recorded").GetString(), Is.EqualTo(Text(elsewhere)));
            Assert.That(
                refusal.GetProperty("here").GetString(),
                Is.EqualTo(Text(EngineInfo.SimulationVersion)));
            Assert.That(error, Does.Contain("engine version"));
        });
    }

    /// <summary>
    /// A bundle whose run was played by a module this build's catalog has not is refused naming that module
    /// with the version the run had of it, and saying what the catalog does hold instead.
    /// </summary>
    [Test]
    public void Replay_OfABundleOfAModuleTheCatalogLacks_IsRefusedNamingItAndItsVersion()
    {
        TheFailedRun();

        var exitCode = ReplayTheBundle(
            new ModuleCatalog(() => new DiagModule()), out var output, out var error);

        var refusal = JsonDocument.Parse(output).RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError), error);
            Assert.That(error, Does.Contain(TheMod));
            Assert.That(error, Does.Contain(TheModsVersion));
            Assert.That(refusal.GetProperty("what").GetString(), Is.EqualTo("module list"));
        });
    }

    /// <summary>
    /// The adversary's own probe: a bundle <c>econ run</c> wrote, with nothing changed but the failing tick
    /// its head names. Every chunk is byte for byte the run's own, so only the head's own consistency can
    /// catch it - and it has to, because the tick is what says how many ticks to play again.
    /// </summary>
    [TestCase(ATickFarPastTheRun)]
    [TestCase(ATickNearTheEndOfTime)]
    public void Replay_OfABundleWhoseFailingTickWasForged_IsRefusedAtOnceNamingTheField(long forged)
    {
        TheFailedRun();
        ForgeTheFailingTick(forged);

        var started = Stopwatch.GetTimestamp();
        var exitCode = ReplayTheBundle(TheCatalog(Capacity), out var output, out var error);
        var took = Stopwatch.GetElapsedTime(started);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError), error);
            Assert.That(error, Does.Contain("failure tick"));
            Assert.That(error, Does.Contain(forged.ToString(CultureInfo.InvariantCulture)));
            Assert.That(
                error, Does.Contain(TheTickTheRuleBreaks.ToString(CultureInfo.InvariantCulture)));
            Assert.That(output, Is.Empty, "a bundle that was not read has no failure to report");
            Assert.That(error, Does.Not.Contain("differed"), "a forged tick is not a difference in a run");
            Assert.That(took, Is.LessThan(LongestARefusalMayTake), "a refusal never simulates a tick");
        });
    }

    [Test]
    public void Replay_OfABundleWhoseFailingTickAndTicksRunWereForged_IsRefusedNamingTheRecordingBound()
    {
        TheFailedRun();
        ForgeTheFailingTick(ATickFarPastTheRun, rewriteTicksRun: true);

        var exitCode = ReplayTheBundle(TheCatalog(Capacity), out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError), error);
            Assert.That(error, Does.Contain("failure.ebun"));
            Assert.That(error, Does.Contain("The replay holds no tick past"));
            Assert.That(output, Is.Empty, "a damaged bundle has no replayed failure to report");
            Assert.That(output, Does.Not.Contain("\"kind\":\"error\""));
            Assert.That(output, Does.Not.Contain("differed"));
        });
    }

    // The failing tick sits right after the head's text fields, which the bundle itself says the length of:
    // the magic, the layout version, the engine version, the run id, the scenario and the failure's kind.
    private void ForgeTheFailingTick(long forged, bool rewriteTicksRun = false)
    {
        var whole = File.ReadAllBytes(TheBundlePath());
        FailureBundle bundle;
        using (var file = File.OpenRead(TheBundlePath()))
        {
            bundle = FailureBundle.ReadFrom(file, new FailureBundleReadLimits());
        }

        var at = TheOpeningBytes
            + TextBytes(bundle.RunId)
            + TextBytes(bundle.Scenario)
            + TextBytes(bundle.Failure.Kind);
        Assert.That(
            BinaryPrimitives.ReadInt64LittleEndian(whole.AsSpan(at)),
            Is.EqualTo(bundle.Failure.Tick),
            "the failing tick is where the documented layout puts it");

        BinaryPrimitives.WriteInt64LittleEndian(whole.AsSpan(at), forged);
        if (rewriteTicksRun)
        {
            var ticksRunAt = at + sizeof(long)
                + TextBytes(bundle.Failure.Rule)
                + TextBytes(bundle.Failure.Source)
                + TextBytes(bundle.Failure.Module)
                + TextBytes(bundle.Failure.Message)
                + sizeof(long) + sizeof(int);
            Assert.That(
                BinaryPrimitives.ReadInt64LittleEndian(whole.AsSpan(ticksRunAt)),
                Is.EqualTo(bundle.TicksRun));
            BinaryPrimitives.WriteInt64LittleEndian(whole.AsSpan(ticksRunAt), forged);
        }

        File.WriteAllBytes(TheBundlePath(), whole);
    }

    // A text field is a count of bytes and that many bytes of UTF-8.
    private static int TextBytes(string text) => sizeof(uint) + Encoding.UTF8.GetByteCount(text);

    private static string Text(int version) => version.ToString(null as IFormatProvider);

    // A run of the workshop scenario that failed, which is a run that left a bundle beside its report.
    private void TheFailedRun()
    {
        var path = _scenarios.Write(TheWorkshopScenario());
        using var output = new StringWriter();
        using var error = new StringWriter();
        Assert.That(
            Program.Run(
                ["run", path, "--runs", _runs.Path, "--threads", OneThread],
                output,
                error,
                new FakeClock(Now),
                TheCatalog(Capacity)),
            Is.EqualTo(ScenarioFailed),
            "the run was meant to break its rule and bundle the failure");
    }

    private string TheBundlePath() => Path.Combine(_runs.Runs()[0], "failure.ebun");

    private int ReplayTheBundle(ModuleCatalog catalog, out string output, out string error)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(
            ["replay", TheBundlePath(), "--threads", OneThread, "--json"],
            written,
            problems,
            new FakeClock(Now),
            catalog);
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }
}
