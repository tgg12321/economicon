// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// A command type as the world holds it, whatever its action's input is: the one thing the command step
/// needs of it is to apply a payload.
/// </summary>
internal abstract class CommandType(NamespacedId id, NamespacedId module, int[] contentReferencesAt)
{
    internal NamespacedId Id { get; } = id;

    /// <summary>The module that registered the type, which is what a load error about a shared ID names.</summary>
    internal NamespacedId Module { get; } = module;

    /// <summary>
    /// The first byte of each content reference a payload of this type carries, in payload order and empty
    /// when its input holds none: what a restore puts on this run's numbering (<see cref="ContentRemap"/>).
    /// </summary>
    internal int[] ContentReferencesAt { get; } = contentReferencesAt;

    /// <summary>
    /// Runs the command type's action on what <paramref name="payload"/> holds, and says whether the
    /// action's own validation accepted it.
    /// </summary>
    internal abstract ActionVerdict Apply(in SystemContext context, ReadOnlySpan<byte> payload);

    /// <summary>
    /// Whether <paramref name="payload"/> reads as the action's input, which is the first thing
    /// <see cref="Apply"/> asks of it: what a host checks bytes of its own by before it submits them.
    /// </summary>
    internal abstract bool PayloadReads(ReadOnlySpan<byte> payload);
}
