// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The trail's entity-ID section: the IDs an <see cref="EntityIdAllocator"/> hands out and takes back over a
/// fixed script of steps. An ID is a slot and a reuse counter, so this section moves if a slot is handed out
/// in a different order, if a counter is bumped a different number of times, or if a freed slot comes back at
/// a different moment - the three ways the allocator could differ between machines without any single ID
/// looking wrong.
/// </summary>
public static class AllocatorScript
{
    // How many IDs the script's world may hold at once, as RandomFingerprintTests' script bounds it: small on
    // purpose, so the script hands every slot out many times over and the section is as much about the reuse
    // order as about the first ID of each slot.
    private const int SlotBound = 256;

    private const string Allocate = "allocate";
    private const string Remove = "remove";

    /// <summary>
    /// Runs the script and writes the first <paramref name="sampleLines"/> steps in full, then one fold line
    /// per action over every step of it. Each step allocates or removes by the word the generator gives it,
    /// except that nothing is removed when nothing is alive and nothing is allocated when the world is full:
    /// the script never asks the allocator for what it refuses, so this section is about the IDs rather than
    /// about the two refusals, which <c>EntityIdAllocatorLimitTests</c> covers.
    /// </summary>
    public static void WriteTo(HashTrail trail, int steps, int sampleLines)
    {
        ArgumentNullException.ThrowIfNull(trail);

        var allocator = new EntityIdAllocator(SlotBound);
        var live = new EntityId[SlotBound];
        var liveCount = 0;
        var allocations = 0;
        var removals = 0;
        var allocated = TrailFingerprint.OffsetBasis;
        var removed = TrailFingerprint.OffsetBasis;
        for (var step = 0; step < steps; step++)
        {
            var (action, which) = TrailInputs.StepAt(step);
            if (liveCount == 0 || (liveCount < SlotBound && (action & 1) == 0))
            {
                var id = allocator.Allocate();
                live[liveCount++] = id;
                allocations++;
                allocated = TrailFingerprint.Folded(allocated, BitsOf(id));
                WriteStep(trail, Allocate, step, sampleLines, id);
            }
            else
            {
                // The live ID the step's second word names, with the last live ID taking its place, so which
                // ID goes is a function of the step alone.
                var at = (int)(which % (ulong)liveCount);
                var id = live[at];
                live[at] = live[--liveCount];
                allocator.Remove(id);
                removals++;
                removed = TrailFingerprint.Folded(removed, BitsOf(id));
                WriteStep(trail, Remove, step, sampleLines, id);
            }
        }

        // A fold per action rather than one over the whole script: a step that changed from one action to the
        // other moves both counts, and an ID that moved moves one fold.
        FoldLine(trail, Allocate, allocations, allocated);
        FoldLine(trail, Remove, removals, removed);
    }

    // An ID as one 64-bit word: its reuse counter above its slot, the form RandomSource takes it in.
    private static ulong BitsOf(EntityId id) => ((ulong)id.Reuse << 32) | (uint)id.Slot;

    private static void WriteStep(HashTrail trail, string action, int step, int sampleLines, EntityId id)
    {
        if (step < sampleLines)
        {
            trail.Line(action, step.ToString("x8", CultureInfo.InvariantCulture), "ok", TrailRow.Hex(BitsOf(id)));
        }
    }

    private static void FoldLine(HashTrail trail, string action, int count, ulong fold) =>
        trail.Line(action, "fold", count.ToString(CultureInfo.InvariantCulture), TrailRow.Hex(fold));
}
