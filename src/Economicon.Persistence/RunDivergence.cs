// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Persistence;

/// <summary>
/// Where two recordings of the same scenario first part ways: the tick, the stores that differ at it, and
/// the fields inside those stores. A desync is found between two runs the way a failing playback is found
/// inside one (design section 6), except that nothing here is the authority: both runs are re-simulated and
/// compared with each other.
/// </summary>
/// <remarks>
/// <para>
/// The checkpoint trails the two recordings carry are compared first. They hold one hash per checkpoint
/// tick, so they say which checkpoint interval the runs parted ways in and nothing finer; the tick itself is
/// found by re-simulating. Two runs of different lengths share only the checkpoints up to where the shorter
/// one's trail runs out, so the stretch to search is bounded by the last tick both runs hashed instead. Each
/// run is re-simulated exactly once, from its start to no later than the end of that stretch, and the two playbacks are walked a tick at a time together: a replayed world hashes every
/// store every tick, so after each tick the hash of every store of one world is compared with the other's and
/// the first tick where any pair differs is the answer. Walking them together is what keeps it to one
/// re-simulation each - at the differing tick both worlds are standing there to be diffed, where a pass that
/// recorded hashes and then came back for the state would have to re-simulate one of them twice.
/// </para>
/// <para>
/// Both worlds are compared from their first tick on, not only from the start of the interval the trails
/// point at: the ticks before it are re-simulated either way, so comparing them costs nothing and catches a
/// run that parted ways between two checkpoints and happened to agree again at the next one.
/// </para>
/// </remarks>
public sealed class RunDivergence
{
    private RunDivergence(
        long? tick,
        IReadOnlyList<NamespacedId> stores,
        StateDifferences differences,
        long? intervalFrom,
        long? intervalTo,
        long firstTicks,
        long secondTicks,
        int reSimulations,
        int checkpointsCompared)
    {
        Tick = tick;
        Stores = stores;
        Differences = differences;
        IntervalFrom = intervalFrom;
        IntervalTo = intervalTo;
        FirstTicks = firstTicks;
        SecondTicks = secondTicks;
        ReSimulations = reSimulations;
        CheckpointsCompared = checkpointsCompared;
    }

    /// <summary>The first tick the two runs differ at, or null where they never do.</summary>
    public long? Tick { get; }

    /// <summary>The stores whose hashes differ at <see cref="Tick"/>, in the order the worlds hold them.</summary>
    public IReadOnlyList<NamespacedId> Stores { get; }

    /// <summary>What differs inside those stores: the row or entity and the field, with both values.</summary>
    public StateDifferences Differences { get; }

    /// <summary>The first tick of the stretch the trails pointed at, or null where nothing was searched.</summary>
    public long? IntervalFrom { get; }

    /// <summary>
    /// The last tick of that stretch, which is the checkpoint tick the trails first disagree at, or, where
    /// they agree at every tick they share but one of them ran out first, the last tick both runs hashed.
    /// Null where nothing was searched.
    /// </summary>
    public long? IntervalTo { get; }

    /// <summary>How many ticks the first run was re-simulated.</summary>
    public long FirstTicks { get; }

    /// <summary>How many ticks the second run was re-simulated.</summary>
    public long SecondTicks { get; }

    /// <summary>
    /// How many playbacks the bisect started: one of each run where the trails part ways or run out short
    /// of each other, none where they cover both runs and agree. This is the cost of a bisect, and the
    /// number a second pass over either run would change.
    /// </summary>
    public int ReSimulations { get; }

    /// <summary>How many ticks of the two trails were compared: where they agree, that is every shared one.</summary>
    public int CheckpointsCompared { get; }

    /// <summary>
    /// Compares the two recordings, re-simulating each of them once with <paramref name="modules"/> and its
    /// own host, and pages what differs at the first differing tick by <paramref name="page"/>.
    /// </summary>
    /// <param name="first">The recording the report calls the first.</param>
    /// <param name="second">The recording the report calls the second.</param>
    /// <param name="modules">The modules both playbacks are built from, by id.</param>
    /// <param name="firstHost">Everything but the recording the first playback runs with.</param>
    /// <param name="secondHost">The same for the second playback: its own log, metrics and profiler.</param>
    /// <param name="page">Which of the differences at the first differing tick the report holds.</param>
    /// <param name="atTheSplit">
    /// Called with the first differing tick and both worlds standing at it, where there is one: the only
    /// moment the two states exist together, so a caller that wants more than the report (a snapshot of each
    /// world, say) takes it here. Not called where the runs never part ways.
    /// </param>
    /// <exception cref="RunsCannotBeComparedException">
    /// The two runs cannot be lined up tick for tick, or one of them does not play its own recording back.
    /// </exception>
    public static RunDivergence Between(
        Replay first,
        Replay second,
        Func<NamespacedId, IModule?> modules,
        ReplayWorldHost firstHost,
        ReplayWorldHost secondHost,
        StatePage page,
        Action<long, World, World>? atTheSplit = null)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);

        RefuseUnlessTheTrailsLineUp(first, second);
        var compared = TheTrailsCompared(
            first.Checkpoints, second.Checkpoints, out var differsAt, out var agreedAt);
        var searchTo = differsAt >= 0
            ? differsAt
            : TheTrailsRunOutAt(first.Checkpoints, second.Checkpoints, compared);
        if (searchTo < 0)
        {
            return new RunDivergence(
                null, [], StateDifferences.On(page), null, null, 0, 0, 0, compared);
        }

        var reSimulations = 0;
        var firstRun = ReSimulated(first, modules, firstHost, ref reSimulations);
        var secondRun = ReSimulated(second, modules, secondHost, ref reSimulations);
        var start = firstRun.World.Tick;
        RefuseUnlessTheSameStores(firstRun.World, secondRun.World);

        var stores = new List<NamespacedId>();
        var tick = TheFirstTickThatDiffers(firstRun, secondRun, searchTo, stores);
        var differences = StateDifferences.On(page);
        foreach (var store in stores)
        {
            WorldStateDiff.Between(firstRun.World, secondRun.World, store, differences);
        }

        if (tick is { } split)
        {
            atTheSplit?.Invoke(split, firstRun.World, secondRun.World);
        }

        return new RunDivergence(
            tick,
            stores,
            differences,
            agreedAt < 0 ? start : agreedAt + 1,
            searchTo,
            firstRun.World.Tick - start,
            secondRun.World.Tick - start,
            reSimulations,
            compared);
    }

    // Every playback a bisect builds goes through here, so the count the report carries is the count of the
    // re-simulations it started and not a number written down beside them.
    private static ReplayedRun ReSimulated(
        Replay replay, Func<NamespacedId, IModule?> modules, ReplayWorldHost host, ref int started)
    {
        started++;
        return ReplayedRun.Of(replay, modules, host);
    }

    // Two recordings whose trails are at different ticks, or that begin at different ticks, cannot be lined
    // up at all, and the trails are the only thing that says where to look.
    private static void RefuseUnlessTheTrailsLineUp(Replay first, Replay second)
    {
        var interval = first.WorldInputs.CheckpointInterval;
        var other = second.WorldInputs.CheckpointInterval;
        if (interval != other)
        {
            throw Refused(string.Create(
                CultureInfo.InvariantCulture,
                $"the first checkpointed every {interval} ticks and the second every {other} ticks"));
        }

        var start = first.Snapshot?.Tick ?? 0;
        var otherStart = second.Snapshot?.Tick ?? 0;
        if (start != otherStart)
        {
            throw Refused(string.Create(
                CultureInfo.InvariantCulture,
                $"the first begins at tick {start} and the second at tick {otherStart}"));
        }
    }

    // Walked by tick, because two runs of different lengths hash their own last tick and so hold one
    // checkpoint the other has not. Returns how many shared ticks were compared; `differsAt` is the first
    // shared tick whose hashes differ, or -1 where every shared tick agrees, and `agreedAt` the last shared
    // tick before it, or -1 where the first shared tick already differs.
    private static int TheTrailsCompared(
        IReadOnlyList<ReplayCheckpoint> first,
        IReadOnlyList<ReplayCheckpoint> second,
        out long differsAt,
        out long agreedAt)
    {
        var compared = 0;
        differsAt = -1;
        agreedAt = -1;
        for (int at = 0, other = 0; at < first.Count && other < second.Count;)
        {
            if (first[at].Tick != second[other].Tick)
            {
                _ = first[at].Tick < second[other].Tick ? at++ : other++;
                continue;
            }

            compared++;
            if (first[at].Hash != second[other].Hash)
            {
                differsAt = first[at].Tick;
                return compared;
            }

            agreedAt = first[at].Tick;
            at++;
            other++;
        }

        return compared;
    }

    // Where the trails stop saying anything, for two runs whose trails agreed at every tick they share: the
    // last tick both runs hashed, when one trail ran out before the other's, and -1 when every entry of both
    // was compared and so the trails cover the runs whole. A run cut short holds its own last tick as a
    // checkpoint and the ticks after it as nothing at all, so the trails of a 600-tick and a 160-tick run of
    // the same scenario share their first two checkpoints and nothing more; answering "they never part ways"
    // from that agreement reports two runs that really differ as the same (round 1, F1). The search goes as
    // far as both runs ran instead, which is all two recordings can be asked.
    private static long TheTrailsRunOutAt(
        IReadOnlyList<ReplayCheckpoint> first, IReadOnlyList<ReplayCheckpoint> second, int compared)
    {
        // A run that hashed nothing - a recording of no ticks - leaves no tick to compare at and no bound to
        // search to, which is the one case where agreeing trails really are the whole answer.
        if (first.Count == 0 || second.Count == 0)
        {
            return -1;
        }

        var last = first[^1].Tick;
        var otherLast = second[^1].Tick;
        return compared == first.Count && compared == second.Count ? -1
            : last < otherLast ? last
            : otherLast;
    }

    // One pass over both playbacks together, up to and including the tick the trails pointed at.
    private static long? TheFirstTickThatDiffers(
        ReplayedRun first, ReplayedRun second, long last, List<NamespacedId> stores)
    {
        while (first.World.Tick <= last)
        {
            var tick = first.World.Tick;
            first.PlayTicks(1);
            second.PlayTicks(1);
            RefuseUnlessItPlayedItself(first, "first");
            RefuseUnlessItPlayedItself(second, "second");
            TheStoresThatDiffer(first.World, second.World, stores);
            if (stores.Count > 0)
            {
                return tick;
            }
        }

        return null;
    }

    private static void TheStoresThatDiffer(World first, World second, List<NamespacedId> into)
    {
        for (var order = 0; order < first.StoreCount; order++)
        {
            var store = first.GetStore(order);
            if (store.Hash() != second.GetStore(order).Hash())
            {
                into.Add(store.Id);
            }
        }
    }

    // A playback stops where it parts ways with its own recording and plays no further tick, so the walk
    // would have nothing left to advance and would never reach the tick it is walking to. What such a run
    // differs from is itself, which playing it back alone is what reports.
    private static void RefuseUnlessItPlayedItself(ReplayedRun run, string which)
    {
        if (run.FirstDifference is { } difference)
        {
            throw Refused(string.Create(
                CultureInfo.InvariantCulture,
                $"the {which} does not play its own recording back, parting ways with it at tick "
                + $"{difference.Tick}"));
        }
    }

    // The stores are paired by the order the worlds hold them in, which is the order their modules
    // registered them: two runs of the same scenario hold the same stores in the same order, and two runs
    // whose module lists differ are not the same scenario at all.
    private static void RefuseUnlessTheSameStores(World first, World second)
    {
        var stores = first.StoreCount > second.StoreCount ? first.StoreCount : second.StoreCount;
        for (var order = 0; order < stores; order++)
        {
            var one = TheStoreAt(first, order);
            var other = TheStoreAt(second, order);
            if (one != other)
            {
                throw Refused($"the first holds {Named(one)} where the second holds {Named(other)}");
            }
        }
    }

    private static NamespacedId? TheStoreAt(World world, int order) =>
        order < world.StoreCount ? world.GetStore(order).Id : null;

    private static string Named(NamespacedId? store) => store?.ToString() ?? "no store";

    private static RunsCannotBeComparedException Refused(string why) =>
        RunsCannotBeComparedException.Of(why);
}
