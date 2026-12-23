// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// Which half of the engine an assembly a pack carries runs in. A manifest marks every assembly it names,
/// because the two halves are held to different rules: simulation code must give the same result on every
/// machine, presentation code never runs in a headless host at all.
/// </summary>
public enum PackAssemblyRuns
{
    /// <summary>The assembly runs in the simulation, under the determinism rules of its tier stamp.</summary>
    Simulation,

    /// <summary>The assembly runs in presentation, and a headless host loads none of it.</summary>
    Presentation,
}
