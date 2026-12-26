// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Render;
using Economicon.Sim;
using Economicon.UI;

namespace Economicon.Cli;

/// <summary>
/// The two looks and two languages the <c>theme-switch</c> scene changes between, loaded from the data pack
/// they ship in through the calls a game's own content goes through: the packs opened, their defs loaded into
/// the engine's theme and text libraries, and the fonts the styles name registered and read.
/// </summary>
internal sealed class SwitchLoadPack : IDisposable
{
    private const string Id = "economicon.switch-load";

    // What each switch goes to, in turn; the scene's first frame is drawn in the first of them.
    private static readonly (NamespacedId Theme, string Language)[] Sets =
        [(new($"{Id}:first"), "en"), (new($"{Id}:second"), "xx")];

    private readonly PackSet _packs;
    private readonly PresentationContent _content;

    /// <summary>Loads the pack, and its fonts into <paramref name="fonts"/>, on the thread that calls it.</summary>
    /// <exception cref="InvalidOperationException">The pack beside the binary did not load.</exception>
    internal SwitchLoadPack(FontLibrary fonts, JsonLinesLogger logger)
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "packs", Id);
        _packs = PackSet.Open([folder]);
        try
        {
            var themes = new ThemeLibrary();
            Texts = new TextLibrary(logger);
            var load = ContentLoad.Of(
                _packs,
                ModuleDefTypes.Of(new PresentationDefsModule()),
                new RuleValueCatalogue([]),
                themes.Load,
                Texts.Load);
            var faults = new List<ContentError>(load.Errors);
            _content = new PresentationContent(themes, fonts, _packs.Lookup, NoIconIsNamed);
            _content.RegisterTheFontsTheStylesName(faults);
            if (faults.Count > 0)
            {
                throw new InvalidOperationException($"The pack under '{folder}' did not load: {faults[0]}");
            }

            fonts.Load();
        }
        catch
        {
            _packs.Dispose();
            throw;
        }
    }

    /// <summary>The line of text under the table, whose <c>{Frame}</c> the scene fills every frame.</summary>
    internal static NamespacedId Line => new($"{Id}:line");

    /// <summary>The wordings of both languages.</summary>
    internal TextLibrary Texts { get; }

    /// <summary>The load of the switch numbered <paramref name="number"/>, for the engine's switch to run.</summary>
    internal PresentationLoad Switch(int number)
    {
        var (theme, language) = Sets[number % Sets.Length];
        return _content.Switching(theme, language);
    }

    public void Dispose() => _packs.Dispose();

    private static ArtTexture NoIconIsNamed(NamespacedId icon) =>
        throw new InvalidOperationException($"No style of the pack names an icon, and '{icon}' was asked for.");
}
