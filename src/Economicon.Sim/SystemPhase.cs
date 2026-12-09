// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim;

/// <summary>
/// The six parts of a tick, in the order they run (design section 4.4). The numeric order is the run order,
/// so a phase is also how far through a tick its systems are. The six are fixed by the design and are not
/// content a pack adds.
/// </summary>
public enum SystemPhase
{
    /// <summary>The players' and the AI's commands for this tick are applied.</summary>
    ApplyCommands,

    /// <summary>Before the tick's own work: what the rest of the tick reads is made ready.</summary>
    PreUpdate,

    /// <summary>The tick's own work: the simulation changes.</summary>
    Update,

    /// <summary>After the tick's own work, still on this tick's state.</summary>
    PostUpdate,

    /// <summary>
    /// The engine's own phase, where the changes a tick asked for to the shape of the world are applied. A
    /// module's systems may not take it; the engine's own parts add their steps to it.
    /// </summary>
    ApplyStructuralChanges,

    /// <summary>What the frame, the log and the metrics read is published, and the tick is sampled.</summary>
    Publish,
}
