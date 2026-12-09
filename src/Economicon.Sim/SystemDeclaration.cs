// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// A system as its module declares it: its stable ID, the phase of the tick it belongs to, the object that
/// runs it, and which other systems it has to run after or before. The constraints name systems by ID, so a
/// mod orders its own systems against the engine's without either knowing the other's code.
/// </summary>
public sealed class SystemDeclaration
{
    /// <summary>Declares one system of a module.</summary>
    /// <param name="id">The system's stable identity, <c>pack:name</c>. Two systems may not share one.</param>
    /// <param name="phase">The part of the tick the system runs in.</param>
    /// <param name="system">What runs the system's work each tick.</param>
    public SystemDeclaration(NamespacedId id, SystemPhase phase, ISystem system)
    {
        ArgumentNullException.ThrowIfNull(system);
        Id = id;
        Phase = phase;
        System = system;
    }

    /// <summary>The system's stable identity, <c>pack:name</c>.</summary>
    public NamespacedId Id { get; }

    /// <summary>The part of the tick the system runs in.</summary>
    public SystemPhase Phase { get; }

    /// <summary>What runs the system's work each tick.</summary>
    public ISystem System { get; }

    /// <summary>
    /// The IDs of the systems this one runs after. Every one of them has to be a system some module
    /// registered, or the world fails to load.
    /// </summary>
    public IReadOnlyList<NamespacedId> After { get; init; } = [];

    /// <summary>The IDs of the systems this one runs before, under the same rule as <see cref="After"/>.</summary>
    public IReadOnlyList<NamespacedId> Before { get; init; } = [];

    /// <summary>
    /// The IDs of the stores this system reads. Every one of them has to be a store some module registered,
    /// or the world fails to load. A world that checks fails a system that touches a store it named neither
    /// here nor in <see cref="Writes"/> (<see cref="WorldBuilder.ChecksStoreAccess"/>).
    /// </summary>
    public IReadOnlyList<NamespacedId> Reads { get; init; } = [];

    /// <summary>
    /// The IDs of the stores this system writes, under the same rule as <see cref="Reads"/>. A store named
    /// here may be read too, and counts as written by every run of the system, so it is hashed again.
    /// </summary>
    public IReadOnlyList<NamespacedId> Writes { get; init; } = [];
}
