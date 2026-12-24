// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;
using Economicon.Core;
using Economicon.UI;

namespace Economicon.Cli;

// The presentation content of a load as validate lists it: every screen, theme and text table with the pack,
// file and line it came from, so an agent reads what a pack set would draw a game in without opening a window
// (.claude/rules/visibility.md). Read off the bound defs rather than the theme, text and screen libraries,
// because the tool attaches only the screen stage (ContentCommand.TheDefsOf) and a listing that needed the
// other two could not name a pack's themes or wordings at all. Apart from ContentCommand.cs so neither file
// outgrows the length the guard scan allows.
internal static partial class ContentCommand
{
    /// <summary>
    /// The screens, themes and text tables of the load, each bounded on its own, or three empty listings for
    /// a load that found a fault: nothing loads from content a stage refused, so there is nothing to list.
    /// </summary>
    private static PresentationListing PresentationOf(ContentOptions asked, ContentLoad? load)
    {
        var screens = new List<ScreenListed>();
        var themes = new List<ThemeListed>();
        var languages = new List<(NamespacedId Id, ContentLocation Where, LanguageDef Written)>();
        var wordings = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var def in TheDefThatTookEachSlot(load))
        {
            switch (def.Value)
            {
                case ScreenDef written:
                    screens.Add(new ScreenListed(
                        def.Id.ToString(), def.Where.Pack, def.Where.Path, def.Where.Line, written.View));
                    break;

                case ThemeDef written:
                    themes.Add(new ThemeListed(
                        def.Id.ToString(), def.Where.Pack, def.Where.Path, def.Where.Line, written.BasedOn));
                    break;

                case LanguageDef written:
                    languages.Add((def.Id, def.Where, written));
                    break;

                case TextDef written:
                    wordings[written.Language] = wordings.GetValueOrDefault(written.Language) + 1;
                    break;

                default:
                    break;
            }
        }

        return new PresentationListing(
            new ScreenListing(screens.Count, asked.Skipped, asked.Limit, Page(screens, asked)),
            new ThemeListing(themes.Count, asked.Skipped, asked.Limit, Page(themes, asked)),
            new TextTableListing(
                languages.Count, asked.Skipped, asked.Limit, Page(TheTables(languages, wordings), asked)));
    }

    /// <summary>
    /// One def per ID in load order: a def declared again by a later pack is in the load twice, and the last
    /// of them is the one that took the slot, so that one is listed, at the place it was written
    /// (<see cref="Printed"/>). None for a verb that read no defs and for a load that found a fault, which
    /// leaves <see cref="ContentLoad.Defs"/> empty: nothing loads from content a stage refused.
    /// </summary>
    private static List<BoundDef> TheDefThatTookEachSlot(ContentLoad? load)
    {
        var listedAt = new Dictionary<NamespacedId, int>();
        var kept = new List<BoundDef>();
        foreach (var def in load is null || load.Defs.IsDefault ? ImmutableArray<BoundDef>.Empty : load.Defs)
        {
            if (listedAt.TryGetValue(def.Id, out var already))
            {
                kept[already] = def;
                continue;
            }

            listedAt[def.Id] = kept.Count;
            kept.Add(def);
        }

        return kept;
    }

    // One table per language the load declared, with how many of the load's wordings are in it. The count is
    // over every pack, because a mod wording a base game's lines adds to that language's table rather than
    // bringing one of its own.
    private static List<TextTableListed> TheTables(
        List<(NamespacedId Id, ContentLocation Where, LanguageDef Written)> languages,
        Dictionary<string, int> wordings) =>
        [.. languages.Select(language => new TextTableListed(
            language.Written.Code,
            language.Id.ToString(),
            language.Where.Pack,
            language.Where.Path,
            language.Where.Line,
            language.Written.IsDefault,
            wordings.GetValueOrDefault(language.Written.Code)))];

    /// <summary>
    /// The page of a listing that was asked for, in load order: what a pack declared first is listed first,
    /// which is the order a modder reads the files in and the same order on every machine.
    /// </summary>
    private static ImmutableArray<T> Page<T>(List<T> things, ContentOptions asked)
    {
        var shown = ImmutableArray.CreateBuilder<T>();
        for (var at = asked.Skipped; at < things.Count && shown.Count < asked.Limit; at++)
        {
            shown.Add(things[at]);
        }

        return shown.DrainToImmutable();
    }

    /// <summary>
    /// The three listings as text: a count per kind and one line per thing, with the pack, file and line it
    /// came from and the one thing a reader looks for beside it.
    /// </summary>
    private static void WritePresentation(PresentationListing listed, bool defsChecked, TextWriter output)
    {
        if (!defsChecked)
        {
            output.WriteLine("screens, themes and text tables: not read, no def types reached this run");
            return;
        }

        var screens = listed.Screens;
        output.WriteLine(Counted.Line(screens.Total, "screen", screens.Skipped, screens.Shown.Length));
        foreach (var screen in screens.Shown)
        {
            var view = screen.View is { } named ? $" view {named}" : string.Empty;
            output.WriteLine(FormattableString.Invariant(
                $"  {screen.Id} at {screen.Pack} {screen.File}:{screen.Line}{view}"));
        }

        var themes = listed.Themes;
        output.WriteLine(Counted.Line(themes.Total, "theme", themes.Skipped, themes.Shown.Length));
        foreach (var theme in themes.Shown)
        {
            var basedOn = theme.BasedOn is { } built ? $" on {built}" : string.Empty;
            output.WriteLine(FormattableString.Invariant(
                $"  {theme.Id} at {theme.Pack} {theme.File}:{theme.Line}{basedOn}"));
        }

        var tables = listed.TextTables;
        output.WriteLine(Counted.Line(tables.Total, "text table", tables.Skipped, tables.Shown.Length));
        foreach (var table in tables.Shown)
        {
            var fallback = table.Fallback ? ", the fallback" : string.Empty;
            var wordings = Counted.Line(table.Wordings, "wording", skipped: 0, table.Wordings);
            output.WriteLine(FormattableString.Invariant(
                $"  {table.Language} {table.Id} at {table.Pack} {table.File}:{table.Line}, {wordings}{fallback}"));
        }
    }
}
