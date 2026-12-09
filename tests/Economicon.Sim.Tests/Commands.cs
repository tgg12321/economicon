// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// What the command tests share: submitting a posting, reading a world's queue and trail back, and a system
/// that looks at the ledger.
/// </summary>
internal static class Commands
{
    /// <summary>Submits a command of the test module's posting type.</summary>
    internal static void Post(World world, long tick, int slot, long sequence, int row, long amount) =>
        world.Submit(
            new Command(new NamespacedId(PostingsModule.Post), slot, tick, sequence, new Posting(row, amount).ToBytes()));

    /// <summary>Submits the postings of <paramref name="orders"/> at the indices given, in that order.</summary>
    internal static void PostAll(World world, PostingOrder[] orders, params ReadOnlySpan<int> submitted)
    {
        foreach (var at in submitted)
        {
            var order = orders[at];
            Post(world, order.Tick, order.Slot, order.Sequence, order.Row, order.Amount);
        }
    }

    /// <summary>
    /// The world's queued commands as its read-back lists them, each as one line of text: its type, player
    /// slot, target tick, sequence and payload bytes.
    /// </summary>
    internal static string[] Queued(World world)
    {
        var queued = new string[world.QueuedCommandCount];
        for (var i = 0; i < queued.Length; i++)
        {
            var command = world.GetQueuedCommand(i);
            queued[i] = string.Create(
                CultureInfo.InvariantCulture,
                $"{command.Type} slot {command.PlayerSlot} tick {command.TargetTick} sequence {command.Sequence} "
                + $"payload {Convert.ToHexString(command.Payload)}");
        }

        return queued;
    }

    /// <summary>The line <see cref="Queued"/> gives for a posting.</summary>
    internal static string QueuedPosting(long tick, int slot, long sequence, int row, long amount) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"{PostingsModule.Post} slot {slot} tick {tick} sequence {sequence} "
            + $"payload {Convert.ToHexString(new Posting(row, amount).ToBytes())}");

    /// <summary>Every entry of the world's hash trail, oldest first.</summary>
    internal static HashTrailEntry[] Trail(World world)
    {
        var entries = new HashTrailEntry[world.HashTrail.Count];
        for (var i = 0; i < entries.Length; i++)
        {
            entries[i] = world.HashTrail[i];
        }

        return entries;
    }

    internal static void Advance(World world, int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            world.Advance();
        }
    }

    /// <summary>
    /// A system of the ApplyCommands phase, constrained against nothing, that notes what the ledger's first
    /// row holds when it runs.
    /// </summary>
    internal static SystemDeclaration Reader(string id, TableStore ledger, List<long> seen) =>
        new(
            new NamespacedId(id),
            SystemPhase.ApplyCommands,
            new ActingSystem(_ => seen.Add(ledger.Read<long>(PostingsModule.Column)[0])))
        {
            Reads = [new NamespacedId(PostingsModule.Ledger)],
        };
}
