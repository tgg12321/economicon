// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace TestMod.Throws;

/// <summary>
/// A module whose constructor throws, which is what a mod with a bug in its own setup looks like to the
/// loader: the type is declared, implements the interface and can be made without arguments, and making it
/// still fails (goal m6-mod-loader, T7).
/// </summary>
public sealed class TillThatWillNotOpen : IModule
{
    public TillThatWillNotOpen() =>
        throw new InvalidOperationException("the till has no drawer");

    /// <inheritdoc/>
    public NamespacedId Id => new("testthrows:till");

    /// <inheritdoc/>
    public ModuleVersion Version => new(1, 0, 0);

    /// <inheritdoc/>
    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <inheritdoc/>
    public void Register(ModuleBuilder builder)
    {
    }
}
