// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Platform.WindowAndInput.Tests;

/// <summary>
/// The module the test pack's def types come from: a binding def and one other def type, declared the way a
/// mod declares its own, since that is the only way a def type reaches a load.
/// </summary>
internal sealed class BindingModule : IModule
{
    public NamespacedId Id => new("input-test:bindings");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>The module exists for its def types; no test here builds a world from it.</summary>
    public void Register(ModuleBuilder builder)
    {
    }

    public void RegisterDefTypes(DefTypeRegistry defTypes)
    {
        ArgumentNullException.ThrowIfNull(defTypes);
        defTypes.Add<InputBindingDef>(InputBindings.DefType, BindingDefs.Default);
        defTypes.Add<OtherDef>(new NamespacedId(BindingPack.OtherType), BindingDefs.Default);
    }
}
