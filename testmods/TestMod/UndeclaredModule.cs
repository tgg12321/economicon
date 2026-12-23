// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace TestMod;

/// <summary>
/// A module the mod's declaration leaves out on purpose, so a test can prove the loader never makes one:
/// making this throws, so a loader that gathered the assembly's modules by looking for its public
/// <see cref="IModule"/> types would fail the load instead of quietly adding a module nobody declared.
/// </summary>
public sealed class UndeclaredModule : IModule
{
    public UndeclaredModule() =>
        throw new InvalidOperationException(
            "A module the assembly does not declare must never be made; the loader made this one.");

    public NamespacedId Id => new("testmod:undeclared");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
    }
}
