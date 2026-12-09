// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace TestMod;

/// <summary>
/// What the stand-in mod does with the engine's repeatable randomness and its entity IDs: each tick it takes
/// an <see cref="EntityId"/> for every widget it samples from an <see cref="EntityIdAllocator"/> of its own,
/// draws that widget's batch size and the share of it that passes from a <see cref="RandomSource"/> keyed by
/// the mod's own system ID, and gives the IDs back. It reaches the IDs, the allocator and the streams through
/// Economicon.Core's public API alone, as a mod reaches them, and its draws are its own: under one seed they
/// differ from every engine system's, because the key a stream is folded from carries the system's ID.
/// A mod's own benchmark scenario (<see cref="SamplingBenchmark"/>) runs this tick.
/// </summary>
/// <remarks>
/// Test data for a stand-in mod, not a batch size or a share anyone approved: no number here is one a game or
/// a mod would tune (work/m1-rng-ids/goal.md, <c>Moddability</c>).
/// </remarks>
public sealed class WidgetSampling
{
    /// <summary>
    /// The widgets one tick of <see cref="RunTick"/> samples: enough that a tick is tens of microseconds, so
    /// what a mod's draws and its entity IDs cost is a number a report can hold apart from the noise of a
    /// short tick.
    /// </summary>
    public const int WidgetsPerTick = 1_000;

    // The batch a widget's sample stands for: at least one widget and at most a hundred, so the span is one
    // the bounded draw has to reject words for (100 does not divide 2^64) and the counts stay small enough to
    // read.
    private const long SmallestBatch = 1;
    private const long BatchSizes = 100;

    private readonly WorldSeed _seed;
    private readonly EntityIdAllocator _allocator;

    // The widgets the latest tick sampled, one place each: made once here because filling them is a tick's
    // work and the array itself is setup.
    private readonly EntityId[] _widgets;

    /// <summary>
    /// A mod sampling in the world seeded <paramref name="seed"/>, <see cref="WidgetsPerTick"/> widgets a
    /// tick.
    /// </summary>
    public WidgetSampling(WorldSeed seed)
        : this(seed, WidgetsPerTick)
    {
    }

    /// <summary>
    /// A mod sampling <paramref name="widgetsPerTick"/> widgets a tick, for a caller that wants the tick
    /// without the scenario's size: every widget's stream is keyed the same way at any size.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A tick of no widgets samples nothing.</exception>
    public WidgetSampling(WorldSeed seed, int widgetsPerTick)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(widgetsPerTick);

        _seed = seed;

        // The mod says how many entities its own world may hold at once, which is what the allocator names
        // when a world asks for one too many (work/m1-rng-ids/questions.md, A9).
        _allocator = new EntityIdAllocator(widgetsPerTick);
        _widgets = new EntityId[widgetsPerTick];
    }

    /// <summary>
    /// The mod's own ID for the system that samples, in the mod's own pack: the ID that keys its streams, so
    /// a draw of this system is a draw no engine system makes.
    /// </summary>
    public static NamespacedId Sampler { get; } = new("testmod:sampling");

    /// <summary>
    /// The widgets every batch sampled so far held; none until the first tick. Read after a pass to prove the
    /// pass ran: nothing in the loop can be dropped while its count leaves the method.
    /// </summary>
    public long Batched { get; private set; }

    /// <summary>
    /// The widgets of those batches that passed their sample; none until the first tick. It is the one number
    /// both draw kinds reach - the batch's size and the share of it - so a pass that skipped either is a
    /// different number.
    /// </summary>
    public long Passed { get; private set; }

    /// <summary>
    /// How many of the mod's entity IDs are alive now: none between ticks, since a tick gives back every ID
    /// it took, so a tick costs what the next one does.
    /// </summary>
    public int LiveCount => _allocator.LiveCount;

    /// <summary>
    /// The widgets the latest tick sampled, in the order it sampled them; the default ID in every place
    /// until the first tick has run.
    /// </summary>
    public ReadOnlySpan<EntityId> Widgets => _widgets;

    /// <summary>
    /// Samples the tick's widgets: an entity ID for each, its batch size and the share of that batch which
    /// passes drawn from its own stream on tick <paramref name="tick"/>, and the IDs given back at the end.
    /// </summary>
    /// <exception cref="OverflowException">
    /// The widgets batched or passed, with this tick's, are outside the range a <see cref="long"/> holds. A
    /// tick batches at most a hundred widgets each, which keeps both far inside it for any run that ends.
    /// </exception>
    public void RunTick(long tick)
    {
        // The properties are read and written once a tick and the fields once: the loops work on locals, so
        // what they measure is allocating an ID, deriving a stream and drawing from it.
        var allocator = _allocator;
        var widgets = _widgets;
        var seed = _seed;
        var sampler = Sampler;
        var batched = Batched;
        var passed = Passed;

        // Every ID first, as a tick applying a command buffer takes them: the slots the tick before it freed
        // come back here, with further reuse counters, so no two ticks sample the same widgets.
        for (var widget = 0; widget < widgets.Length; widget++)
        {
            widgets[widget] = allocator.Allocate();
        }

        for (var widget = 0; widget < widgets.Length; widget++)
        {
            // The stream of this system, this widget and this tick: nothing of it is kept between widgets, so
            // the same sample comes out whichever order a mod walks them in.
            var sample = RandomSource.ForEntity(seed, sampler, widgets[widget], tick);
            var batch = sample.NextLong(SmallestBatch, SmallestBatch + BatchSizes);

            batched = DMath.Add(batched, batch);
            passed = DMath.Add(passed, DMath.Scale(batch, sample.NextFraction()));
        }

        // Then the IDs back, so the mod's world is empty again at the end of every tick.
        for (var widget = 0; widget < widgets.Length; widget++)
        {
            allocator.Remove(widgets[widget]);
        }

        Batched = batched;
        Passed = passed;
    }
}
