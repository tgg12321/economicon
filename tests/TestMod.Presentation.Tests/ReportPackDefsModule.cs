// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Sim;
using Economicon.UI;

namespace TestMod.Presentation.Tests;

/// <summary>
/// The def types the engine's own report pack is read against, registered here as this game's host registers
/// them: the key a report would be collected on, and the screen, widget, view and theme defs the note box is
/// built out of. They are the host's and never the report surface's, so a second game declares them again
/// with a serializer context of its own.
/// </summary>
internal sealed class ReportPackDefsModule : IModule
{
    public NamespacedId Id { get; } = new("testmod.floor:host");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
    }

    public void RegisterDefTypes(DefTypeRegistry defTypes)
    {
        ArgumentNullException.ThrowIfNull(defTypes);
        defTypes.Add<InputBindingDef>(InputBindings.DefType, ReportPackDefs.Default);
        defTypes.Add<ThemeDef>(ThemeLibrary.ThemeDefType, ReportPackDefs.Default);
        defTypes.Add<StyleDef>(ThemeLibrary.StyleDefType, ReportPackDefs.Default);
        defTypes.Add<ScreenDef>(ScreenLibrary.ScreenDefType, ReportPackDefs.Default);

        // Named in full: the mod this project tests has a simulation side that declares a WidgetDef of its
        // own (a widget in the shop's sense), and the enclosing namespace finds that one first.
        defTypes.Add<Economicon.UI.WidgetDef>(ScreenLibrary.WidgetDefType, ReportPackDefs.Default);
        defTypes.Add<ViewDef>(ScreenLibrary.ViewDefType, ReportPackDefs.Default);
    }
}
