// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// What the command tests share: submitting a posting, reading a world's queue back, and a system that looks
/// at the ledger.
/// </summary>
internal static class Commands
{
    /// <summary>Room for the payload of any of the test modules' commands, none of which is large.</summary>
    private const int MostPayloadBytes = 256;

    /// <summary>The engine's series of how many commands a tick applied.</summary>
    internal const string AppliedSeries = "engine:commands.applied";

    /// <summary>The engine's series of how many commands a tick rejected.</summary>
    internal const string RejectedSeries = "engine:commands.rejected";

    /// <summary>The ID of the system that runs the posting action directly.</summary>
    internal const string Caller = "a:caller";

    /// <summary>Submits a command of the test module's posting type.</summary>
    internal static void Post(World world, long tick, int slot, long sequence, int row, long amount) =>
        world.Submit(
            new NamespacedId(PostingsModule.Post), slot, tick, sequence, new Posting(row, amount), Posting.Write);

    /// <summary>Submits a command of the test module's post-to-an-empty-row type.</summary>
    internal static void PostToAnEmptyRow(World world, long tick, int slot, long sequence, int row, long amount) =>
        world.Submit(
            new NamespacedId(PostingsModule.PostToAnEmptyRow),
            slot,
            tick,
            sequence,
            new Posting(row, amount),
            Posting.Write);

    /// <summary>Submits a command of the signalling module's type, whose action publishes a sim event.</summary>
    internal static void Emit(World world, long tick, int slot, long sequence, int row, long amount) =>
        world.Submit(
            new NamespacedId(SignallingModule.Emit), slot, tick, sequence, new Posting(row, amount), Posting.Write);

    /// <summary>
    /// The payload bytes of <paramref name="input"/>, for a test that submits bytes rather than a value:
    /// what a peer, an old command log or a save hands in.
    /// </summary>
    internal static byte[] PayloadOf<TInput>(in TInput input, CommandPayloadWriter<TInput> write)
        where TInput : unmanaged
    {
        var writer = new ByteWriter(MostPayloadBytes);
        write(writer, in input);
        return writer.Written.ToArray();
    }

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
            + $"payload {Convert.ToHexString(PayloadOf(new Posting(row, amount), Posting.Write))}");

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

    /// <summary>
    /// A world whose own system runs the posting action directly every tick, and that system. The system
    /// declares the write the action makes, which is what a system that calls an action has to declare,
    /// unless <paramref name="writes"/> says otherwise.
    /// </summary>
    internal static (World World, CallingSystem Caller) CallingWorld(
        WorldHost host, Posting input, string[]? writes = null)
    {
        CallingSystem? caller = null;
        var world = host.Build([new PostingsModule((_, post) =>
        {
            caller = new CallingSystem(post, input);
            return
            [
                new SystemDeclaration(new NamespacedId(Caller), SystemPhase.Update, caller)
                {
                    Writes = Array.ConvertAll(
                        writes ?? [PostingsModule.Ledger], static id => new NamespacedId(id)),
                },
            ];
        })]);

        return (world, caller!);
    }

    /// <summary>
    /// Every tick's value of one of the world's metric series, found by name: which series the engine's are
    /// depends on how many the world's modules registered first.
    /// </summary>
    internal static long[] SamplesOf(WorldHost host, string series)
    {
        var at = -1;
        for (var i = 0; i < host.Metrics.SeriesCount; i++)
        {
            if (string.Equals(host.Metrics.GetSeriesName(i), series, StringComparison.Ordinal))
            {
                at = i;
            }
        }

        Assert.That(at, Is.Not.Negative, $"The world has no metric series '{series}'.");
        var values = new long[host.Metrics.SampleCount];
        for (var sample = 0; sample < values.Length; sample++)
        {
            values[sample] = host.Metrics.GetValue(at, sample);
        }

        return values;
    }
}
