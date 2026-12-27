// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Core;
using Mercator.Sim;

namespace Mercator.Cli;

/// <summary>
/// One module of a <see cref="ModuleCatalog"/>: what a scenario, a replay or a save names it by - its ID and
/// its version - and the code that makes one for a world.
/// </summary>
internal sealed record CatalogedModule(NamespacedId Id, ModuleVersion Version, Func<IModule> New)
{
    public override string ToString() => FormattableString.Invariant($"{Id} {Version}");
}
