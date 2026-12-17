// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The module the engine's input-binding def type reaches a load through, which is what the
/// <c>engine:input-frame</c> scenario's own pack is read against (<see cref="ModuleDefTypes.Of"/>).
/// </summary>
internal sealed class InputFrameModule : IModule
{
    public NamespacedId Id { get; } = new($"{InputFrameBindings.PackId}:bindings");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
    }

    public void RegisterDefTypes(DefTypeRegistry defTypes)
    {
        ArgumentNullException.ThrowIfNull(defTypes);
        defTypes.Add<InputBindingDef>(InputBindings.DefType, InputFrameDefs.Default);
    }
}
