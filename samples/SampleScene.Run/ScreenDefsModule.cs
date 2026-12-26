// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;
using Economicon.UI;

namespace SampleScene.Run;

/// <summary>
/// Says what fields the def types of every pack this program draws screens from have - the moment report's
/// own, and the development tools' two in a build that has them - so their screens and their themes can be
/// read. Whoever draws a pack's screens registers the types they are written in, exactly as the scene's own
/// look is registered (<see cref="SampleLookModule"/>): those packs bring data, not code that reads one. The
/// module registers nothing with the world; screens are drawn, not simulated.
/// </summary>
internal sealed class ScreenDefsModule : IModule
{
    public NamespacedId Id => new("sample.scene:screens");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
    }

    public void RegisterDefTypes(DefTypeRegistry defTypes)
    {
        ArgumentNullException.ThrowIfNull(defTypes);
        defTypes.Add<ThemeDef>(ThemeLibrary.ThemeDefType, ScreenDefs.Default);
        defTypes.Add<StyleDef>(ThemeLibrary.StyleDefType, ScreenDefs.Default);
        defTypes.Add<ScreenDef>(ScreenLibrary.ScreenDefType, ScreenDefs.Default);
        defTypes.Add<WidgetDef>(ScreenLibrary.WidgetDefType, ScreenDefs.Default);
        defTypes.Add<ViewDef>(ScreenLibrary.ViewDefType, ScreenDefs.Default);
        // The language their words are in, and the wordings of it. A reload of the packs switches the look
        // and the wording of the running game together, which is refused for a language no loaded pack
        // declares, so a run that reloads the tools' screens reads the language their pack declares too.
        defTypes.Add<LanguageDef>(TextLibrary.LanguageDefType, ScreenDefs.Default);
        defTypes.Add<TextDef>(TextLibrary.TextDefType, ScreenDefs.Default);
    }
}
