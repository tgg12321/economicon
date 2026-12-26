// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Sim;
using Economicon.UI;

namespace Economicon.Cli;

/// <summary>
/// The module that brings the engine's presentation def types - themes, styles, languages, texts, screens, the
/// widgets of a screen and the bindings a key, a button or a stick is read through - so every verb that reads
/// content knows them without a game having to name them.
/// It lives here and not beside the engine's other def types because those are in a simulation assembly,
/// which never reaches presentation (design section 3); a game's own host registers these six the same way,
/// with a serializer context of its own. One module for all of them, because a screen names the style classes
/// and the texts the other four declare and a load that knows one without the others cannot check that
/// (work/m5-layout-files/progress.md, T8). The binding def type joined them so that the engine's own packs of
/// keys - the interface's and the development tools' - validate like any other pack of content
/// (work/m5-devtools-console/progress.md, T6).
/// </summary>
public sealed class PresentationDefsModule : IModule
{
    /// <inheritdoc />
    public NamespacedId Id { get; } = new($"{PackManifest.ReservedId}:ui-defs");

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
        defTypes.Add<ThemeDef>(ThemeLibrary.ThemeDefType, PresentationDefs.Default);
        defTypes.Add<StyleDef>(ThemeLibrary.StyleDefType, PresentationDefs.Default);
        defTypes.Add<LanguageDef>(TextLibrary.LanguageDefType, PresentationDefs.Default);
        defTypes.Add<TextDef>(TextLibrary.TextDefType, PresentationDefs.Default);
        defTypes.Add<ScreenDef>(ScreenLibrary.ScreenDefType, PresentationDefs.Default);
        defTypes.Add<WidgetDef>(ScreenLibrary.WidgetDefType, PresentationDefs.Default);
        defTypes.Add<ViewDef>(ScreenLibrary.ViewDefType, PresentationDefs.Default);
        defTypes.Add<InputBindingDef>(InputBindings.DefType, PresentationDefs.Default);
    }
}
