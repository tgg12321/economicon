// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace TestMod.BadDeclaration;

/// <summary>
/// A module whose size comes from a constructor argument, which is what a declared module may not do: a
/// module's numbers come from content, so the loader can make every declared module with no arguments.
/// </summary>
public sealed class SizedFloorModule(int benches) : IModule
{
    public NamespacedId Id { get; } = new("baddeclaration:floor");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>How many benches the floor was made with.</summary>
    public int Benches => benches;

    public void Register(ModuleBuilder builder)
    {
    }
}
