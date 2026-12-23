// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace TestMod.NoDeclaration;

/// <summary>
/// The module of a mod that never declared it: this assembly carries no
/// <see cref="DeclaredModulesAttribute"/>, which is the mistake a modder is most likely to make. Carrying an
/// <see cref="IModule"/> is not what makes a module part of a run - the declaration is - so the loader
/// refuses this assembly rather than finding this type.
/// </summary>
public sealed class ForgottenModule : IModule
{
    public NamespacedId Id { get; } = new("forgotten:module");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
    }
}
