// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// A kind of part of a world that is not a system: a store, a set of components, a job pool, anything a later
/// pack brings with it. A module creates the part and adds it with
/// <see cref="ModuleBuilder.AddPart(IWorldPart)"/>, keeping a reference so the systems it registers reach the
/// part directly. Every part is built once every module has registered and before the schedule is worked out,
/// so a part sees every system of the world it is building for.
/// </summary>
public interface IWorldPart
{
    /// <summary>The part's stable identity, <c>pack:name</c>, which the world's load errors name it by.</summary>
    public NamespacedId Id { get; }

    /// <summary>
    /// Builds whatever the part gives the world, and checks what its module declared to it. Throwing here is
    /// how a part reports a load error: no world is returned, and the message names the module that added it.
    /// </summary>
    public void Build(WorldPartBuilder builder);
}
