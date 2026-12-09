// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// A command type that runs one action. Turning payload bytes into the action's input is the reader's job
/// alone: nothing else in the engine looks inside a payload.
/// </summary>
internal sealed class CommandType<TInput>(
    NamespacedId id, WorldAction<TInput> action, CommandPayloadReader<TInput> read) : CommandType(id)
    where TInput : unmanaged
{
    internal override void Apply(in SystemContext context, ReadOnlySpan<byte> payload)
    {
        if (read(payload, out var input))
        {
            action.Run(in context, in input);
        }
    }
}
