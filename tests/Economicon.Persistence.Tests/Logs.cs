// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Persistence.Tests;

/// <summary>
/// What the command log's tests share: the command types a log names, a writer over bytes a test keeps, and
/// a log read back as one line of text per command.
/// </summary>
internal static class Logs
{
    /// <summary>The command types these logs carry, in the order a module list hands them over.</summary>
    internal static readonly NamespacedId[] Types =
        [new("play:post"), new("play:cancel")];

    /// <summary>The payload of every command these tests record unless they say otherwise.</summary>
    internal static readonly byte[] Payload = [1, 2, 3, 4];

    /// <summary>The most payload bytes a command of these logs carries: a world's own default.</summary>
    internal const int PayloadByteLimit = 1024;

    /// <summary>A writer of a log into <paramref name="into"/>, with the defaults a run uses.</summary>
    internal static CommandLogWriter Writer(
        Stream into,
        int payloadByteLimit = PayloadByteLimit,
        int bufferByteCapacity = CommandLogWriter.DefaultBufferByteCapacity) =>
        new(into, Types, payloadByteLimit, bufferByteCapacity);

    /// <summary>
    /// The bytes of a log holding <paramref name="commands"/>, written and flushed: what a run leaves in a
    /// file.
    /// </summary>
    internal static byte[] BytesOf(params (long Tick, int Slot, long Sequence, int Type)[] commands)
    {
        using var into = new MemoryStream();
        using (var writer = Writer(into))
        {
            foreach (var (tick, slot, sequence, type) in commands)
            {
                writer.Record(new Command(Types[type], slot, tick, sequence, Payload));
            }
        }

        return into.ToArray();
    }

    /// <summary>
    /// Every command of <paramref name="log"/> as one line of text: the tick, the player slot, the sequence,
    /// the command type and the payload bytes, which is everything a record holds.
    /// </summary>
    internal static string[] CommandsIn(ReadOnlySpan<byte> log)
    {
        var read = new List<string>();
        var reader = new CommandLogReader(log);
        while (reader.TryReadNext(out var command))
        {
            read.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"tick {command.TargetTick} slot {command.PlayerSlot} sequence {command.Sequence} "
                + $"{command.Type} payload {Convert.ToHexString(command.Payload)}"));
        }

        return [.. read];
    }
}
