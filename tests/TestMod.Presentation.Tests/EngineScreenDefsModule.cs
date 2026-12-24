// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;
using Economicon.UI;

namespace TestMod.Presentation.Tests;

/// <summary>
/// The engine's own screen and widget def types, registered here as a game's host registers them. They are
/// the host's and never the mod's: a mod brings the def type of its own kind alone
/// (<see cref="TestMod.Presentation.ScreenModule"/>), and both arrive at the load through the same call.
/// </summary>
internal sealed class EngineScreenDefsModule : IModule
{
    public NamespacedId Id { get; } = new("testpack.bars:host");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
    }

    public void RegisterDefTypes(DefTypeRegistry defTypes)
    {
        ArgumentNullException.ThrowIfNull(defTypes);
        defTypes.Add<ScreenDef>(ScreenLibrary.ScreenDefType, EngineScreenDefs.Default);

        // Named in full: the mod this project tests has a simulation side that declares a WidgetDef of its
        // own (a widget in the shop's sense), and the enclosing namespace finds that one first.
        defTypes.Add<Economicon.UI.WidgetDef>(ScreenLibrary.WidgetDefType, EngineScreenDefs.Default);
    }
}
