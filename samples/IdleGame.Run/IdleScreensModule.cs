// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;
using Economicon.UI;

namespace IdleGame.Run;

/// <summary>
/// Says what fields a screen, a widget, a theme, a style, a language, a wording and a view have, so the pack
/// that holds the game's screens can be read. The seven def types live in the interface library, which no
/// simulation module may reference, so the program that draws the game registers them, exactly as it
/// registers the material def type of the workshops' look (work/m4-sample/questions.md, A2). One module for
/// all seven, because a layout names the style classes and the wordings the other five declare and a load
/// that knows one without the others cannot check that (work/m5-layout-files/progress.md, T8). The module
/// registers nothing with the world: a screen is drawn, not simulated.
/// </summary>
internal sealed class IdleScreensModule : IModule
{
    /// <inheritdoc />
    public NamespacedId Id { get; } = new("idle.screens:screens");

    /// <inheritdoc />
    public ModuleVersion Version => new(1, 0, 0);

    /// <inheritdoc />
    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <inheritdoc />
    public void Register(ModuleBuilder builder)
    {
    }

    /// <inheritdoc />
    public void RegisterDefTypes(DefTypeRegistry defTypes)
    {
        ArgumentNullException.ThrowIfNull(defTypes);
        defTypes.Add<ThemeDef>(ThemeLibrary.ThemeDefType, IdleScreensJson.Default);
        defTypes.Add<StyleDef>(ThemeLibrary.StyleDefType, IdleScreensJson.Default);
        defTypes.Add<LanguageDef>(TextLibrary.LanguageDefType, IdleScreensJson.Default);
        defTypes.Add<TextDef>(TextLibrary.TextDefType, IdleScreensJson.Default);
        defTypes.Add<ScreenDef>(ScreenLibrary.ScreenDefType, IdleScreensJson.Default);
        defTypes.Add<WidgetDef>(ScreenLibrary.WidgetDefType, IdleScreensJson.Default);
        defTypes.Add<ViewDef>(ScreenLibrary.ViewDefType, IdleScreensJson.Default);
    }
}
