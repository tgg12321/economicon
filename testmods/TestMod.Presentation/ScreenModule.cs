// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

namespace TestMod.Presentation;

/// <summary>
/// How this mod brings the def type of its own widget kind to a load: one module of the mod's own, through
/// the one public call the engine's own def types go through (<c>DefTypeRegistry.Add</c>). The engine's
/// screen and widget def types arrive from whoever hosts the load, as they do for a game; nothing in the
/// engine names this class.
/// </summary>
public sealed class ScreenModule : IModule
{
    /// <inheritdoc />
    public NamespacedId Id { get; } = new("testmod:screens");

    /// <inheritdoc />
    public ModuleVersion Version => new(1, 0, 0);

    /// <inheritdoc />
    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>The mod's screens need nothing of a world: this module brings a def type alone.</summary>
    public void Register(ModuleBuilder builder)
    {
    }

    /// <inheritdoc />
    public void RegisterDefTypes(DefTypeRegistry defTypes)
    {
        ArgumentNullException.ThrowIfNull(defTypes);
        defTypes.Add<WarmthBarDef>(WarmthBarType.WidgetDefType, PresentationDefs.Default);
    }
}
