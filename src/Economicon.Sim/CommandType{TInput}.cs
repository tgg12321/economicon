// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// A command type that runs one action. The payload is read through the engine's byte format, which bounds
/// every read by the bytes it was given; bytes the format refuses, or bytes left over after the input, are a
/// rejection rather than a failed tick, because a payload comes from a player, a peer or a save.
/// </summary>
internal sealed class CommandType<TInput>(
    NamespacedId id,
    NamespacedId module,
    WorldAction<TInput> action,
    CommandPayloadReader<TInput> read,
    NamespacedId unreadablePayload) : CommandType(id, module)
    where TInput : unmanaged
{
    internal override ActionVerdict Apply(in SystemContext context, ReadOnlySpan<byte> payload) =>
        TryRead(payload, out var input)
            ? action.Run(in context, in input)
            : ActionVerdict.RejectedBecause(unreadablePayload);

    // The one place a payload's bytes are turned into an input. The format refuses by throwing, which is
    // caught here and nowhere else: this is the boundary untrusted bytes cross, and past it an input is a
    // value of its type like any other.
    private bool TryRead(ReadOnlySpan<byte> payload, out TInput input)
    {
        try
        {
            var reader = new ByteReader(payload);
            input = read(ref reader);

            // Bytes after the input are refused, not ignored: a payload has one byte form, so what a peer
            // sent and what the tick read are the same question on every machine.
            reader.ExpectEnd();
            return true;
        }
        catch (ByteFormatException)
        {
            input = default;
            return false;
        }
    }
}
