// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Sim;
using Economicon.UI;

namespace SampleScreen.Run;

/// <summary>
/// The engine's view, screen, widget, theme and style def types and the input binding def type, registered
/// here as a game's own host
/// registers them: the
/// engine's presentation assemblies hold no static field of their own, so the program that loads the content
/// is what names them. It brings def types and nothing else.
/// </summary>
internal sealed class ScreenDefsModule : IModule
{
    /// <inheritdoc />
    public NamespacedId Id { get; } = new("samplescreen:host");

    /// <inheritdoc />
    public ModuleVersion Version => new(1, 0, 0);

    /// <inheritdoc />
    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>The module brings def types and nothing else: no load of it builds a world.</summary>
    public void Register(ModuleBuilder builder)
    {
    }

    /// <inheritdoc />
    public void RegisterDefTypes(DefTypeRegistry defTypes)
    {
        ArgumentNullException.ThrowIfNull(defTypes);
        defTypes.Add<ViewDef>(ScreenLibrary.ViewDefType, ScreenDefs.Default);
        defTypes.Add<ScreenDef>(ScreenLibrary.ScreenDefType, ScreenDefs.Default);
        defTypes.Add<WidgetDef>(ScreenLibrary.WidgetDefType, ScreenDefs.Default);
        defTypes.Add<ThemeDef>(ThemeLibrary.ThemeDefType, ScreenDefs.Default);
        defTypes.Add<StyleDef>(ThemeLibrary.StyleDefType, ScreenDefs.Default);

        // And the keys a player walks the screen by, which ship as an ordinary data pack: the def type is the
        // platform library's, which no simulation module may reference, so the program that draws the screen
        // registers it as it does the presentation def types above.
        defTypes.Add<InputBindingDef>(InputBindings.DefType, KeyDefs.Default);
    }
}
