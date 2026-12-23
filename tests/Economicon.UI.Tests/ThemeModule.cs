// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.UI.Tests;

/// <summary>
/// The module the engine's theme, style, language and text def types reach a load through, which is what a pack of themes is
/// read against. A game's host registers them the same way, with its own serializer context.
/// </summary>
internal sealed class ThemeModule : IModule
{
    public NamespacedId Id { get; } = new("testpack.themes:themes");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
    }

    public void RegisterDefTypes(DefTypeRegistry defTypes)
    {
        ArgumentNullException.ThrowIfNull(defTypes);
        defTypes.Add<ThemeDef>(ThemeLibrary.ThemeDefType, ThemeDefs.Default);
        defTypes.Add<StyleDef>(ThemeLibrary.StyleDefType, ThemeDefs.Default);
        defTypes.Add<LanguageDef>(TextLibrary.LanguageDefType, ThemeDefs.Default);
        defTypes.Add<TextDef>(TextLibrary.TextDefType, ThemeDefs.Default);
    }
}
