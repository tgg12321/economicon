// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

namespace TestMod;

/// <summary>
/// How the stand-in mod declares the kind of content it brings: a module of its own pack whose def-type call
/// is the only way a def type reaches the engine, the same call the engine's own sample content makes
/// (<see cref="ModuleDefTypes.Of"/>). Nothing in the engine names this class; whoever starts a load lists it.
/// </summary>
public sealed class WidgetModule : IModule
{
    public NamespacedId Id { get; } = new("testmod:widgets");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>The mod's content needs nothing of a world: this module brings def types alone.</summary>
    public void Register(ModuleBuilder builder)
    {
    }

    /// <inheritdoc />
    public void RegisterDefTypes(DefTypeRegistry defTypes) => WidgetPack.Register(defTypes);
}
