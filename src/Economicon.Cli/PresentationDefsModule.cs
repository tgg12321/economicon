// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;
using Economicon.UI;

namespace Economicon.Cli;

/// <summary>
/// The module that brings the engine's look and wording def types - themes, styles, languages and texts - so
/// every verb that reads content knows them without a game having to name them. It lives here and not beside
/// the engine's other def types because those are in a simulation assembly, which never reaches presentation
/// (design section 3); a game's own host registers these four the same way, with a serializer context of its
/// own.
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
    }
}
