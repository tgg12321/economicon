// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Sim;
using Economicon.UI;

namespace TestMod.Presentation.Tests;

/// <summary>
/// The engine's own screen, theme, text and binding def types, registered here as a game's host registers
/// them. They are the host's and never the mod's: a mod brings the def type of its own kind alone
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
        defTypes.Add<ViewDef>(ScreenLibrary.ViewDefType, EngineScreenDefs.Default);
        defTypes.Add<ThemeDef>(ThemeLibrary.ThemeDefType, EngineScreenDefs.Default);
        defTypes.Add<StyleDef>(ThemeLibrary.StyleDefType, EngineScreenDefs.Default);

        // The language, the wording and the keys the engine's own development tools arrive with: the one run
        // that proves the mod's pieces together loads their pack beside the mod's, and a load that does not
        // know these types reports those files as unknown.
        defTypes.Add<LanguageDef>(TextLibrary.LanguageDefType, EngineScreenDefs.Default);
        defTypes.Add<TextDef>(TextLibrary.TextDefType, EngineScreenDefs.Default);
        defTypes.Add<InputBindingDef>(InputBindings.DefType, EngineScreenDefs.Default);
    }
}
