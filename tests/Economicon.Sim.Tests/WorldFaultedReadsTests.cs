// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Text.Json;
using Economicon.Core;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// What a faulted world still answers. Keeping a broken world rather than throwing it away is only worth
/// something if a host can look at what the failed tick left, so every read of its state and of its
/// diagnostics works, and so do the subscriptions a host changes while it is broken
/// (work/m2-faulted-world/goal.md, <em>What a faulted world still does</em>).
/// </summary>
public class WorldFaultedReadsTests
{
    // The tick the breaking system throws on, with two ticks finished before it, so the reads below are of a
    // world that ran and the trail has more than one entry to end at.
    private const long FailingTick = 2;

    /// <summary>The last tick that finished, whose hash and publication a faulted world still gives.</summary>
    private const long LastFinishedTick = FailingTick - 1;

    // The tick the posting queued before the failure applies on, which the failed tick never reached.
    private const long PostedFor = FailingTick + 1;

    private const string Breaks = "a:breaks";
    private const string Thrown = "This system cannot do its work.";

    /// <summary>
    /// What the breaking system writes to the ledger before it throws, one more each tick, so the partial
    /// state the failed tick left is not the state the last tick that finished left.
    /// </summary>
    private const long HalfWritten = 77;

    /// <summary>The ledger row of a faulted world: what the system that then threw wrote.</summary>
    private const long HalfWrittenOnTheFailedTick = HalfWritten + FailingTick;

    // The category of the line the breaking system writes before it throws, which the log of a faulted world
    // still holds.
    private const string Category = "sim.breaks";

    private const string Line = "about to break";

    // The engine step that applies the tick's commands, which writes the line about the one it refused.
    private const string CommandsStep = "engine:apply-commands";

    private static readonly NamespacedId Ledger = new(PostingsModule.Ledger);

    /// <summary>
    /// Every read goal.md lists under what a faulted world still does, in one test, because a host reading
    /// one of them reads the rest in the same breath. The bug this catches: a refusal put in front of a read
    /// rather than in front of a write, so the one state a host could have looked at to see what broke - the
    /// partial state of the failed tick - is the one state nothing can read.
    /// </summary>
    [Test]
    public void Reads_OfAFaultedWorld_EachAnswerAndShowWhatTheFailedTickLeft()
    {
        using var host = new WorldHost();
        var (world, handover) = Faulted(host);

        Assert.Multiple(() =>
        {
            // The tick that failed is still the world's: nothing closed it.
            Assert.That(world.Tick, Is.EqualTo(FailingTick));

            // The stores hold what the failed tick wrote, through the interface a snapshot reads them by.
            Assert.That(LedgerRowOf(world), Is.EqualTo(HalfWrittenOnTheFailedTick));
            Assert.That(world.GetStore(Ledger).Hash(), Is.EqualTo(StateHash.Of(BytesOf(world.GetStore(Ledger)))));
            Assert.That(StoreIdsOf(world), Does.Contain(Ledger.ToString()));

            // The partial state as one number is not the state of any finished tick.
            Assert.That(world.StateHashNow(), Is.Not.EqualTo(world.FinalStateHash()));

            // The schedule, its phases and its modules, and what each system took.
            Assert.That(SystemsOf(world), Does.Contain($"{Breaks} {SystemPhase.Update} {PostingsModule.Module}"));
            Assert.That(world.TimedTickCount, Is.EqualTo(FailingTick));
            Assert.That(world.GetSystemTime(order: 0, timedTick: 0), Is.Not.Negative);

            // The command the failed tick never got to, and the one it refused.
            Assert.That(Commands.Queued(world), Is.EqualTo(new[]
            {
                Commands.QueuedPosting(PostedFor, slot: 0, sequence: 0, row: 0, amount: 5),
            }));
            Assert.That(RejectedTypesOf(world), Is.EqualTo(new[] { PostingsModule.Post }));

            // The tunables its modules registered, with their current values.
            Assert.That(TunableIdsOf(world), Does.Contain(TunablesModule.Rate));

            // The publication list, and the rows the last tick that finished handed the reader.
            Assert.That(PublicationIdsOf(world), Does.Contain(PlacesModule.View.ToString()));
            Assert.That(world.CopyCountOf(PlacesModule.View), Is.EqualTo(FailingTick));
            Assert.That(handover.TryTake(out var taken), Is.True);
            Assert.That(taken.Tick, Is.EqualTo(LastFinishedTick));
        });
    }

    /// <summary>
    /// The bug this catches: a log that drops or withholds the lines of the tick that broke, which are the
    /// ones a host reads first to see what the world was doing when it went. The failed tick's lines are both
    /// its own refusal of a command and the line the system wrote before it threw.
    /// </summary>
    [Test]
    public void Log_OfAFaultedWorld_HoldsTheFailedTicksLinesAndStillFlushes()
    {
        using var host = new WorldHost();
        Faulted(host);

        // Lines() flushes the log of the faulted world and reads what it wrote.
        var lines = TickAndSystemOnEachLine(host);

        Assert.That(lines, Is.EqualTo(new[]
        {
            $"0 {Breaks}",
            $"{LastFinishedTick} {Breaks}",
            $"{FailingTick} {CommandsStep}",
            $"{FailingTick} {Breaks}",
        }));
    }

    /// <summary>
    /// The bug this catches: the zone of the system that threw left open, so the profiler of a faulted world
    /// holds no record of the one system a host wants to see the time of.
    /// </summary>
    [Test]
    public void Profiler_OfAFaultedWorld_HoldsTheClosedZoneOfTheSystemThatThrew()
    {
        using var host = new WorldHost();
        Faulted(host);

        Assert.That(ZoneNamesOf(host), Does.Contain(Breaks));
    }

    /// <summary>
    /// A tick that did not finish closes no metric sample, for the same reason it records no hash: the sample
    /// is published where the tick closes and the failed tick never reached it (<see cref="World.Advance"/>).
    /// The bug this catches: a sampler left mid-tick by the failure, so a host can read none of the samples
    /// of the ticks that did finish.
    /// </summary>
    [Test]
    public void Metrics_OfAFaultedWorld_HoldASampleOfEveryFinishedTickAndNoneOfTheFailedOne()
    {
        using var host = new WorldHost();
        Faulted(host);

        Assert.That(SampledTicksOf(host), Is.EqualTo(new long[] { 0, LastFinishedTick }));
    }

    /// <summary>
    /// The bug this catches: a failed tick recording a hash under its own number, which would make
    /// <see cref="World.FinalStateHash"/> name a state no tick ever finished in and every peer compare
    /// against it.
    /// </summary>
    [Test]
    public void HashTrail_OfAFaultedWorld_EndsAtTheLastFinishedTickWhoseHashFinalStateHashGives()
    {
        using var host = new WorldHost();
        var world = host.Build([Postings(host), new PlacesModule(), new TunablesModule(withASystem: false)]);
        Trail.AdvanceTicks(world, ticks: (int)FailingTick);
        var hashOfTheLastFinishedTick = world.FinalStateHash();

        Assert.Throws<InvalidOperationException>(world.Advance);

        Assert.Multiple(() =>
        {
            Assert.That(HashTicksOf(world), Is.EqualTo(new[] { 0L, LastFinishedTick }));
            Assert.That(world.FinalStateHash(), Is.EqualTo(hashOfTheLastFinishedTick));
        });
    }

    /// <summary>
    /// The bug this catches: a view that attaches to a broken world and is handed the rows of the tick that
    /// failed, or one that is refused outright, so a host cannot put its presentation back together over a
    /// world it is about to restore.
    /// </summary>
    [Test]
    public void Subscribe_OfAFaultedWorld_IsTakenAndHandsOverNothingUntilARestoredWorldTicks()
    {
        using var host = new WorldHost();
        var world = host.Build([Postings(host), new PlacesModule(), new TunablesModule(withASystem: false)]);
        var saved = SavedWorldState.SnapshotOf(world);
        Trail.AdvanceTicks(world, ticks: (int)FailingTick);
        Assert.Throws<InvalidOperationException>(world.Advance);

        var handover = NewHandover();
        world.Subscribe(PlacesModule.View, new Publication<PublishedPlace>(handover, new PublishedPlaceWriter()));

        Assert.That(handover.TryTake(out _), Is.False, "A faulted world handed a new view rows.");
        world.Restore(saved);
        world.Advance();
        Assert.That(handover.TryTake(out var taken), Is.True);
        Assert.That(taken.Tick, Is.EqualTo(0));
    }

    /// <summary>
    /// The bug this catches: a view that cannot detach from a broken world, so a host that is tearing its
    /// presentation down has to keep handing the world buffers it no longer owns.
    /// </summary>
    [Test]
    public void Unsubscribe_OfAFaultedWorld_IsTakenAndTheNextTickOfARestoredWorldHandsOverNothing()
    {
        using var host = new WorldHost();
        var world = host.Build([Postings(host), new PlacesModule(), new TunablesModule(withASystem: false)]);
        var handover = NewHandover();
        world.Subscribe(PlacesModule.View, new Publication<PublishedPlace>(handover, new PublishedPlaceWriter()));
        var saved = SavedWorldState.SnapshotOf(world);
        Trail.AdvanceTicks(world, ticks: (int)FailingTick);
        Assert.Throws<InvalidOperationException>(world.Advance);
        while (handover.TryTake(out _))
        {
            // Everything the ticks before the failure handed over, so what is left is of the ticks after it.
            handover.Release();
        }

        world.Unsubscribe(PlacesModule.View);

        world.Restore(saved);
        world.Advance();
        Assert.That(handover.TryTake(out _), Is.False);
    }

    /// <summary>
    /// A world whose Update system wrote half a ledger, wrote a log line and then threw, with one posting
    /// queued for a tick it never reached, one posting it refused, a view subscribed since before its first
    /// tick, and the reader that view hands its rows to.
    /// </summary>
    private static (World World, PublicationHandover<PublishedPlace> Handover) Faulted(WorldHost host)
    {
        var world = host.Build([Postings(host), new PlacesModule(), new TunablesModule(withASystem: false)]);
        var handover = NewHandover();
        world.Subscribe(PlacesModule.View, new Publication<PublishedPlace>(handover, new PublishedPlaceWriter()));

        // Refused by the posting action on the tick that then failed, so the refusals a faulted world lists
        // are the failed tick's own.
        Commands.Post(world, FailingTick, slot: 0, sequence: 0, row: 0, amount: 0);
        Commands.Post(world, PostedFor, slot: 0, sequence: 0, row: 0, amount: 5);
        Trail.AdvanceTicks(world, ticks: (int)FailingTick);
        Assert.Throws<InvalidOperationException>(world.Advance);
        return (world, handover);
    }

    private static PublicationHandover<PublishedPlace> NewHandover() =>
        new(PublicationHandover<PublishedPlace>.MinimumBufferCount, PlacesModule.Rows);

    private static PostingsModule Postings(WorldHost host)
    {
        var logger = host.Log.CreateLogger(Category);
        return new PostingsModule((ledger, _) =>
        [
            new SystemDeclaration(
                new NamespacedId(Breaks),
                SystemPhase.Update,
                new ContextSystem((in SystemContext context) =>
                {
                    logger.Write(LogLevel.Information, Line);
                    ledger.Write<long>(PostingsModule.Column)[0] = HalfWritten + context.Tick;
                    if (context.Tick == FailingTick)
                    {
                        throw new InvalidOperationException(Thrown);
                    }
                }))
            {
                Writes = [Ledger],
            },
        ]);
    }

    private static long LedgerRowOf(World world) =>
        ((TableStore)world.GetStore(Ledger)).Read<long>(PostingsModule.Column)[0];

    // What a snapshot and the trail see of a store: only the store interface.
    private static byte[] BytesOf(IStateStore store)
    {
        var writer = new ArrayBufferWriter<byte>();
        store.WriteBytes(writer);
        return writer.WrittenSpan.ToArray();
    }

    private static string[] StoreIdsOf(World world)
    {
        var ids = new string[world.StoreCount];
        for (var order = 0; order < ids.Length; order++)
        {
            ids[order] = world.GetStore(order).Id.ToString();
        }

        return ids;
    }

    private static string[] SystemsOf(World world)
    {
        var systems = new string[world.SystemCount];
        for (var order = 0; order < systems.Length; order++)
        {
            systems[order] = $"{world.GetSystem(order)} {world.GetPhase(order)} {world.GetModule(order)}";
        }

        return systems;
    }

    private static string[] RejectedTypesOf(World world)
    {
        var types = new string[world.RejectedCommandCount];
        for (var index = 0; index < types.Length; index++)
        {
            types[index] = world.GetRejectedCommand(index).Type.ToString();
        }

        return types;
    }

    private static string[] TunableIdsOf(World world)
    {
        var ids = new string[world.TunableCount];
        for (var index = 0; index < ids.Length; index++)
        {
            ids[index] = world.GetTunable(index).Id.ToString();
        }

        return ids;
    }

    private static string[] PublicationIdsOf(World world)
    {
        var ids = new string[world.PublicationCount];
        for (var order = 0; order < ids.Length; order++)
        {
            ids[order] = world.GetPublication(order).ToString();
        }

        return ids;
    }

    private static string[] TickAndSystemOnEachLine(WorldHost host)
    {
        var lines = host.Lines();
        var written = new string[lines.Length];
        for (var i = 0; i < lines.Length; i++)
        {
            using var line = JsonDocument.Parse(lines[i]);
            var root = line.RootElement;
            written[i] = $"{root.GetProperty("tick")} {root.GetProperty("system")}";
        }

        return written;
    }

    private static string[] ZoneNamesOf(WorldHost host)
    {
        var names = new string[host.Profiler.RecordCount];
        for (var index = 0; index < names.Length; index++)
        {
            names[index] = host.Profiler.GetRecord(index).Name;
        }

        return names;
    }

    // The ticks the trail holds, each once: it holds one entry per store at every tick it kept.
    private static long[] HashTicksOf(World world)
    {
        var trail = world.HashTrail;
        var ticks = new long[trail.Count / trail.StoreCount];
        for (var tick = 0; tick < ticks.Length; tick++)
        {
            ticks[tick] = trail[tick * trail.StoreCount].Tick;
        }

        return ticks;
    }

    private static long[] SampledTicksOf(WorldHost host)
    {
        var ticks = new long[host.Metrics.SampleCount];
        for (var sample = 0; sample < ticks.Length; sample++)
        {
            ticks[sample] = host.Metrics.GetTick(sample);
        }

        return ticks;
    }
}
