// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Platform;
using Economicon.Sim;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using SampleBasePack;

namespace SampleScene.Run.Tests;

/// <summary>
/// The tunables side of the sample's development tools: what the panel lists for a run of the sample, read
/// off the world the run built rather than written into the program, and what a set typed into the panel
/// gives the simulation. A set is a command, so what these record is the command the run submitted - its
/// type, the tunable it names and the value it carries - which is what the owner's own check comes down to
/// (work/m5-devtools-console/goal.md, <i>How the owner will check it</i>).
/// </summary>
[TestFixture]
internal sealed class SampleTunablesTests
{
    /// <summary>A value inside the east span's range that is not the one the scene is built with.</summary>
    private const long Narrower = 3;

    /// <summary>A value past the widest box the scene takes, which the panel must refuse.</summary>
    private const long TooWide = SampleSceneModule.WidestEastSpan + 1;

    /// <summary>What the sample's world registers, as the panel lists it: the one line of the scene's own.</summary>
    private static string TheEastSpanLine => ListedAt(SampleSceneModule.DefaultEastSpan);

    [Test]
    public void Listing_ReadFromTheSamplesOwnWorld_NamesItsEastSpanWithItsTypeRangeAndValue()
    {
        using var built = new SampleWorld();
        var tunables = new SampleTunables(() => throw new InvalidOperationException("no set was made"));

        tunables.ReadFrom(built.World);

        Assert.That(tunables.Listing, Is.EqualTo(TheEastSpanLine));
    }

    [Test]
    public void Change_OfTheEastSpanInsideItsRange_SubmitsTheEnginesSetTunableWithThatValue()
    {
        using var built = new SampleWorld();
        var tunables = ReadyOver(built, out var submitted);

        var answer = Answered(tunables, SampleSceneModule.EastSpan.ToString(), Narrower);

        Assert.Multiple(() =>
        {
            Assert.That(submitted, Has.Count.EqualTo(1), answer);
            Assert.That(submitted[0].Type, Is.EqualTo(new NamespacedId(Tunables.CommandType)));
            Assert.That(
                submitted[0].Set,
                Is.EqualTo(new SetTunable(SampleSceneModule.EastSpan.Key, TunableValueType.Whole, Narrower)));
            Assert.That(answer, Does.Contain(Narrower.ToString(CultureInfo.InvariantCulture)));
        });
    }

    [Test]
    public void Change_OfTheEastSpanInsideItsRange_ListsTheValueTheNextTickWillRead()
    {
        using var built = new SampleWorld();
        var tunables = ReadyOver(built, out _);

        _ = Answered(tunables, SampleSceneModule.EastSpan.ToString(), Narrower);

        Assert.That(tunables.Listing, Is.EqualTo(ListedAt(Narrower)));
    }

    [Test]
    public void Change_OfAValueOutsideTheRange_IsRefusedNamingItAndSubmitsNothing()
    {
        using var built = new SampleWorld();
        var tunables = ReadyOver(built, out var submitted);

        var answer = Answered(tunables, SampleSceneModule.EastSpan.ToString(), TooWide);

        Assert.Multiple(() =>
        {
            Assert.That(submitted, Is.Empty);
            Assert.That(answer, Does.Contain(TooWide.ToString(CultureInfo.InvariantCulture)));
            Assert.That(answer, Does.Contain(SampleSceneModule.EastSpan.ToString()));
            Assert.That(tunables.Listing, Is.EqualTo(TheEastSpanLine), "and the panel still lists the value");
        });
    }

    [Test]
    public void Change_OfATunableTheWorldNeverRegistered_IsRefusedNamingItAndSubmitsNothing()
    {
        using var built = new SampleWorld();
        var tunables = ReadyOver(built, out var submitted);

        var answer = Answered(tunables, "sample:no-such-knob", Narrower);

        Assert.Multiple(() =>
        {
            Assert.That(submitted, Is.Empty);
            Assert.That(answer, Does.Contain("sample:no-such-knob"));
        });
    }

    [Test]
    public void Change_OfAValueThatIsNotAWholeNumber_IsRefusedNamingItAndSubmitsNothing()
    {
        using var built = new SampleWorld();
        var tunables = ReadyOver(built, out var submitted);
        var answer = new char[ToolsScreenRoom];

        var written = tunables.Change(SampleSceneModule.EastSpan.ToString(), "three", answer);
        var shown = new string(answer, 0, written);

        Assert.Multiple(() =>
        {
            Assert.That(submitted, Is.Empty);
            Assert.That(shown, Does.Contain("three"));
        });
    }

    /// <summary>How much room the tools give an answer, which is what the panel hands the change.</summary>
    private static int ToolsScreenRoom => 256;

    // The one line the panel shows for the scene's east span, at whatever the value is.
    private static string ListedAt(long value) => FormattableString.Invariant(
        $"{SampleSceneModule.EastSpan} whole {SampleSceneModule.NarrowestEastSpan} to {SampleSceneModule.WidestEastSpan} = {value}");

    // The tunables of a sample world, with the commands a set gives recorded rather than submitted to a
    // simulation: this is the panel's whole path, and what it hands the host is a command.
    private static SampleTunables ReadyOver(SampleWorld built, out List<(NamespacedId Type, SetTunable Set)> submitted)
    {
        var recorded = new List<(NamespacedId, SetTunable)>();
        submitted = recorded;
        var commands = new ActionCommands(
            (type, payload) =>
            {
                var reader = new ByteReader(payload);
                recorded.Add((type, SetTunable.Read(ref reader)));
            },
            SetTunable.ByteCount);
        var tunables = new SampleTunables(() => commands);
        tunables.ReadFrom(built.World);
        return tunables;
    }

    private static string Answered(SampleTunables tunables, string tunable, long value)
    {
        var answer = new char[ToolsScreenRoom];
        var written = tunables.Change(tunable, value.ToString(CultureInfo.InvariantCulture), answer);
        return new string(answer, 0, written);
    }

    // One world of the sample's own scene module, built as the sample's program builds it: the panel lists
    // what this registered and nothing the program wrote down itself.
    private sealed class SampleWorld : IDisposable
    {
        private readonly JobScheduler _jobs = new(1);
        private readonly JsonLinesLog _log = new(Stream.Null, world: 1, LogLevel.Information);
        private readonly MetricSampler _metrics = new(capacity: 8);

        internal SampleWorld() =>
            this.World = new WorldBuilder([new SampleSceneModule()])
            {
                Seed = new WorldSeed(1),
                Time = TimeProvider.System,
                Log = _log,
                Metrics = _metrics,
                Jobs = _jobs,
                ChunkSize = 16,
                Profiler = new Profiler(TimeProvider.System, capacity: 8),
                MaximumLiveEntityIds = SampleSceneModule.DefaultFigures,
                TimedTickCapacity = 1,
            }.Build();

        internal World World { get; }

        public void Dispose()
        {
            _metrics.Dispose();
            _log.Dispose();
            _jobs.Dispose();
        }
    }
}
