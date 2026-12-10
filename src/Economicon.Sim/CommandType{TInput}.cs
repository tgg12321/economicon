// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// A command type that runs one action. Turning payload bytes into the action's input is the reader's job
/// alone: nothing else in the engine looks inside a payload.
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
        read(payload, out var input)
            ? action.Run(in context, in input)
            : ActionVerdict.RejectedBecause(unreadablePayload);
}
