// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// A command type as the world holds it, whatever its action's input is: the one thing the command step
/// needs of it is to apply a payload.
/// </summary>
internal abstract class CommandType(NamespacedId id)
{
    internal NamespacedId Id { get; } = id;

    /// <summary>Runs the command type's action on what <paramref name="payload"/> holds.</summary>
    internal abstract void Apply(in SystemContext context, ReadOnlySpan<byte> payload);
}
