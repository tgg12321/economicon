// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The engine's set-tunable command type (<see cref="Tunables.CommandType"/>). It reads its payload itself
/// rather than through a <see cref="CommandPayloadReader{TInput}"/> of a module's: a delegate made from a
/// static method would be cached in a static field of this assembly, and a simulation assembly holds no
/// static state a world could reach (the determinism rule).
/// </summary>
internal sealed class SetTunableCommandType(
    NamespacedId id, NamespacedId module, WorldAction<SetTunable> action, NamespacedId unreadablePayload)
    : CommandType(id, module)
{
    internal override ActionVerdict Apply(in SystemContext context, ReadOnlySpan<byte> payload) =>
        SetTunable.TryRead(payload, out var set)
            ? action.Run(in context, in set)
            : ActionVerdict.RejectedBecause(unreadablePayload);
}
