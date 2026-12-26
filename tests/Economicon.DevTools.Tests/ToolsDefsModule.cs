// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Sim;
using Economicon.UI;

namespace Economicon.DevTools.Tests;

/// <summary>
/// The def types the tools' pack is read against, registered here as a game's host registers them. They are
/// the host's and never the tools': the tools bring a pack, not code that reads one.
/// </summary>
internal sealed class ToolsDefsModule : IModule
{
    public NamespacedId Id { get; } = new("economicon.devtools:host");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
    }

    public void RegisterDefTypes(DefTypeRegistry defTypes)
    {
        ArgumentNullException.ThrowIfNull(defTypes);
        defTypes.Add<ThemeDef>(ThemeLibrary.ThemeDefType, ToolsDefs.Default);
        defTypes.Add<StyleDef>(ThemeLibrary.StyleDefType, ToolsDefs.Default);
        defTypes.Add<ScreenDef>(ScreenLibrary.ScreenDefType, ToolsDefs.Default);
        defTypes.Add<WidgetDef>(ScreenLibrary.WidgetDefType, ToolsDefs.Default);
        defTypes.Add<ViewDef>(ScreenLibrary.ViewDefType, ToolsDefs.Default);
        defTypes.Add<InputBindingDef>(InputBindings.DefType, ToolsDefs.Default);

        // The language the tools' own pack declares and the wording of it: a game in mod-development mode
        // reads them, and a load that does not know these types reports the pack's own file as unknown.
        defTypes.Add<LanguageDef>(TextLibrary.LanguageDefType, ToolsDefs.Default);
        defTypes.Add<TextDef>(TextLibrary.TextDefType, ToolsDefs.Default);
    }
}
