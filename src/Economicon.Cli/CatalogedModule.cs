// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// One module of a <see cref="ModuleCatalog"/>: what a scenario, a replay or a save names it by - its ID and
/// its version - and the code that makes one for a world.
/// </summary>
internal sealed record CatalogedModule(NamespacedId Id, ModuleVersion Version, Func<IModule> New)
{
    public override string ToString() => FormattableString.Invariant($"{Id} {Version}");
}
