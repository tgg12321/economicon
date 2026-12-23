// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace TestMod.Shelf;

/// <summary>
/// The module of a mod another mod builds on: a shelf other packs widen. It is left open on purpose, because
/// what this fixture stands for is a modder naming a type of a pack he declared a dependency on
/// (goal m6-mod-loader, T6), and inheriting the type is the plainest way for a test to see that both packs
/// were handed the same <see cref="Type"/>.
/// </summary>
public class WidgetShelf : IModule
{
    /// <inheritdoc/>
    public virtual NamespacedId Id => new("testshelf:shelf");

    /// <inheritdoc/>
    public ModuleVersion Version => new(1, 0, 0);

    /// <inheritdoc/>
    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>How many widgets fit on the shelf, which a wider shelf answers with more.</summary>
    public virtual int Room => 1;

    /// <inheritdoc/>
    public virtual void Register(ModuleBuilder builder)
    {
    }
}
