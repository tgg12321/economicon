// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Sim;
using Economicon.UI;

namespace Economicon.Moments.Tests;

/// <summary>
/// The def types the report's pack is read against, registered here as a game's host registers them: the key
/// a report is collected on, and the screen, widget, view and theme defs the note box is built out of. They
/// are the host's and never the report surface's: this feature brings a pack, not code that reads one.
/// </summary>
internal sealed class ReportDefsModule : IModule
{
    public NamespacedId Id { get; } = new("economicon.moments:host");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
    }

    public void RegisterDefTypes(DefTypeRegistry defTypes)
    {
        ArgumentNullException.ThrowIfNull(defTypes);
        defTypes.Add<InputBindingDef>(InputBindings.DefType, ReportDefs.Default);
        defTypes.Add<ThemeDef>(ThemeLibrary.ThemeDefType, ReportDefs.Default);
        defTypes.Add<StyleDef>(ThemeLibrary.StyleDefType, ReportDefs.Default);
        defTypes.Add<ScreenDef>(ScreenLibrary.ScreenDefType, ReportDefs.Default);
        defTypes.Add<WidgetDef>(ScreenLibrary.WidgetDefType, ReportDefs.Default);
        defTypes.Add<ViewDef>(ScreenLibrary.ViewDefType, ReportDefs.Default);
    }
}
