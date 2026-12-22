// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;
using TestLibrary;

namespace TestMod.NeedsLibrary;

/// <summary>
/// A module whose ID and version come out of the private library its pack carries, so what it answers says
/// which build of that library the pack was handed (goal m6-mod-loader, T6).
/// </summary>
public sealed class ShelfFromALibrary : IModule
{
    /// <inheritdoc/>
    public NamespacedId Id => new($"{Shipped.Pack}:shelf");

    /// <inheritdoc/>
    public ModuleVersion Version => new(Shipped.Version, 0, 0);

    /// <inheritdoc/>
    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <inheritdoc/>
    public void Register(ModuleBuilder builder)
    {
    }
}
