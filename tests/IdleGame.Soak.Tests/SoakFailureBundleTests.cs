// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Persistence;
using Economicon.Sim;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace IdleGame.Soak.Tests;

/// <summary>
/// The failure bundle a soak leaves for the first seed whose world broke a rule, which is the same bundle a
/// failed <c>econ run</c> leaves beside its report (design section 9). A nightly shard uploads the folder the
/// soak writes into, so a red seed hands back a file that plays the failure again rather than a line of text
/// about it.
/// </summary>
[TestFixture]
internal sealed class SoakFailureBundleTests
{
    // The seed the probe module breaks a rule on, and the tick of that world it breaks on. The seed is in
    // the middle of the range the soak is asked for, so seeds before and after it play clean.
    private const ulong TheBrokenSeed = 2;
    private const long TheBrokenTick = 9;

    // The soak played a seed that broke a rule, which is what it leaves the shell.
    private const int CheckFailed = 1;

    private string _folder = string.Empty;

    [SetUp]
    public void MakeAFolderOfItsOwn() =>
        _folder = Directory.CreateTempSubdirectory("soak-failure-bundle").FullName;

    [TearDown]
    public void TakeTheFolderAway() => Directory.Delete(_folder, recursive: true);

    /// <summary>
    /// The bundle lands beside the report, and the failure it records is the one the soak reported: the
    /// rule, the part of the world it came out of, the module that registered it and the tick.
    /// </summary>
    [Test]
    public void Soak_OfASeedThatBrokeARule_LeavesTheBundleOfThatFailureBesideItsReport()
    {
        var exit = SoakTheProbe(out var error);

        var bundle = TheBundleWritten();
        Assert.Multiple(() =>
        {
            Assert.That(exit, Is.EqualTo(CheckFailed), error);
            Assert.That(bundle.Failure.Kind, Is.EqualTo(BundledFailure.BrokenRule));
            Assert.That(bundle.Failure.Rule, Is.EqualTo(BreaksOnOneSeedModule.RuleId));
            Assert.That(bundle.Failure.Tick, Is.EqualTo(TheBrokenTick));
            Assert.That(bundle.Failure.Message, Is.EqualTo(BreaksOnOneSeedModule.RuleBroken));
            Assert.That(bundle.RunId, Does.Contain(TheBrokenSeed.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            Assert.That(bundle.TicksRun, Is.EqualTo(TheBrokenTick));
        });
    }

    /// <summary>
    /// The bundle reproduces: played back out of its own replay, the same rule breaks again on the same
    /// tick, in the same part of the world and under the same module. That is what a red nightly seed hands
    /// back.
    /// </summary>
    [Test]
    public void Bundle_OfABrokenSeed_PlayedBack_BreaksTheSameRuleOnTheSameTick()
    {
        SoakTheProbe(out _);

        var broken = TheFailureMetPlayingBack(TheBundleWritten());

        Assert.Multiple(() =>
        {
            Assert.That(broken.Failures[0].Invariant.ToString(), Is.EqualTo(BreaksOnOneSeedModule.RuleId));
            Assert.That(broken.Failures[0].Source.ToString(), Is.EqualTo(BreaksOnOneSeedModule.RuleId));
            Assert.That(broken.Failures[0].Tick, Is.EqualTo(TheBrokenTick));
            Assert.That(broken.Failures[0].Message, Is.EqualTo(BreaksOnOneSeedModule.RuleBroken));
        });
    }

    /// <summary>A soak every seed of which played clean leaves no bundle: there is no failure to carry.</summary>
    [Test]
    public void Soak_EverySeedOfWhichPlayedClean_LeavesNoBundle()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exit = Program.Run(
            ["--seeds", "0-3", "--ticks", "20", "--bots", "greedy", "--reports", _folder], output, error);

        Assert.Multiple(() =>
        {
            Assert.That(exit, Is.EqualTo(0), error.ToString());
            Assert.That(File.Exists(Path.Combine(_folder, SoakFailureBundle.File)), Is.False);
        });
    }

    /// <summary>
    /// A soak with no folder to write into leaves no bundle and says so on its error stream, rather than
    /// writing a file into whatever folder it was started from.
    /// </summary>
    [Test]
    public void Soak_OfASeedThatBrokeARule_WithNoFolderToWriteInto_SaysNoBundleWasLeft()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exit = Program.Run(
            ["--seeds", "0-3", "--ticks", "20", "--bots", "greedy"],
            output,
            error,
            [new IdleModule(), new BreaksOnOneSeedModule(TheBrokenSeed, TheBrokenTick)]);

        Assert.Multiple(() =>
        {
            Assert.That(exit, Is.EqualTo(CheckFailed));
            Assert.That(error.ToString(), Does.Contain("no folder"));
        });
    }

    private int SoakTheProbe(out string error)
    {
        using var output = new StringWriter();
        using var problems = new StringWriter();
        var exit = Program.Run(
            ["--seeds", "0-3", "--ticks", "20", "--bots", "greedy", "--reports", _folder],
            output,
            problems,
            [new IdleModule(), new BreaksOnOneSeedModule(TheBrokenSeed, TheBrokenTick)]);
        error = problems.ToString();
        return exit;
    }

    private FailureBundle TheBundleWritten()
    {
        using var file = File.OpenRead(Path.Combine(_folder, SoakFailureBundle.File));
        return FailureBundle.ReadFrom(file, new FailureBundleReadLimits());
    }

    // The bundle's own replay, played back in a world built from the same modules and the same content the
    // soak built its own from: the playback is handed the bundle's modules by ID, as econ replay is.
    private static InvariantFailedException TheFailureMetPlayingBack(FailureBundle bundle)
    {
        IModule[] modules = [new IdleModule(), new BreaksOnOneSeedModule(TheBrokenSeed, TheBrokenTick)];
        var content = GameContent.Of(modules, []);
        using var jobs = new JobScheduler(threadCount: 1);
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        using var metrics = new MetricSampler(capacity: 8, ticksPerSample: 1);
        using var bytes = new MemoryStream(bundle.Replay.ToArray(), writable: false);
        var played = ReplayedRun.Of(
            Replay.ReadFrom(bytes, new ReplayReadLimits()),
            id => Array.Find(modules, module => module.Id == id),
            new ReplayWorldHost
            {
                Time = TimeProvider.System,
                Log = log,
                Metrics = metrics,
                Profiler = new Profiler(TimeProvider.System, capacity: 8),
                Jobs = jobs,
                Defs = content.Defs,
                Rules = content.Rules,
                Content = content.Fingerprint,
                CheckInterval = bundle.CheckInterval,
            });

        return Assert.Throws<InvariantFailedException>(() => played.PlayTicks(bundle.Failure.Tick + 1))!;
    }
}
