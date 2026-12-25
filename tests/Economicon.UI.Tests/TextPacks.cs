// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;
using Economicon.Content.Tests;
using Economicon.Core;
using Economicon.Sim;
using Microsoft.Extensions.Logging;

namespace Economicon.UI.Tests;

/// <summary>
/// Loads text and language defs the way a game does: a folder pack opened through <see cref="PackSet.Open"/>,
/// the def types registered as a module registers them, and the library's own stage attached to the load.
/// Nothing here reaches past the public loading path, so what a test loads is what a modder's pack gets.
/// </summary>
internal static class TextPacks
{
    /// <summary>The pack ID the written packs of these tests use.</summary>
    internal const string Pack = "testpack.themes";

    /// <summary>The file a written pack's defs go into, which a fault names.</summary>
    internal const string DefsFile = "defs/texts.json";

    /// <summary>How many characters a filled text is written into in these tests.</summary>
    internal const int Buffer = 256;

    /// <summary>The committed pack a game's own wording stands in as, copied beside the tests.</summary>
    internal static ImmutableArray<string> CommittedPack =>
        [Path.Combine(AppContext.BaseDirectory, "testpacks", "testpack-themes-base")];

    /// <summary>A log that keeps nothing, for a test that does not read what was logged.</summary>
    internal static JsonLinesLog Log() => new(Stream.Null, world: 1, LogLevel.Information);

    /// <summary>A log that keeps its lines in <paramref name="lines"/> for a test to read back.</summary>
    internal static JsonLinesLog Log(Stream lines) => new(lines, world: 1, LogLevel.Information);

    /// <summary>A library writing to <paramref name="log"/>, as a game's host makes one.</summary>
    internal static TextLibrary Library(JsonLinesLog log)
    {
        ArgumentNullException.ThrowIfNull(log);
        return new TextLibrary(log.CreateLogger("engine:text"));
    }

    /// <summary>Loads folder packs that are already on disk into <paramref name="texts"/>.</summary>
    internal static ContentLoad Loaded(TextLibrary texts, ImmutableArray<string> folders)
    {
        ArgumentNullException.ThrowIfNull(texts);
        using var packs = PackSet.Open(folders);
        return ContentLoad.Of(packs, DefTypes(), new RuleValueCatalogue([]), texts.Load);
    }

    /// <summary>
    /// Writes one def file per pack into <paramref name="folder"/> and loads them in the order given. Every
    /// pack after the first depends on the first, which is how a mod says it comes after what it patches.
    /// </summary>
    internal static ContentLoad Written(
        TextLibrary texts, TestFolder folder, params (string Pack, string Defs)[] packs)
    {
        ArgumentNullException.ThrowIfNull(packs);
        var folders = packs
            .Select((each, at) => TestPacks.PackAt(
                folder, each.Pack, at == 0 ? null : packs[0].Pack, (DefsFile, each.Defs)))
            .ToImmutableArray();
        return Loaded(texts, folders);
    }

    /// <summary>One pack of defs, written and loaded.</summary>
    internal static ContentLoad Written(TextLibrary texts, TestFolder folder, string defs) =>
        Written(texts, folder, (Pack, defs));

    /// <summary>The text of that def ID among the ones the library published.</summary>
    internal static PackText Text(TextLibrary texts, string id)
    {
        ArgumentNullException.ThrowIfNull(texts);
        return texts.Texts.Single(text => string.Equals(text.Id.ToString(), id, StringComparison.Ordinal));
    }

    /// <summary>The text of that ID, filled with the characters given, as a string a test compares against.</summary>
    internal static string Filled(TextLibrary texts, string text, params (string Name, string Value)[] values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var filled = new TextValue[values.Length];
        for (var at = 0; at < values.Length; at++)
        {
            filled[at] = new TextValue(values[at].Name, values[at].Value);
        }

        return FilledWith(texts, text, filled);
    }

    /// <summary>The text of that ID, filled with the values given, as a string a test compares against.</summary>
    internal static string FilledWith(TextLibrary texts, string text, params TextValue[] values)
    {
        ArgumentNullException.ThrowIfNull(texts);
        Span<char> into = new char[Buffer];
        var written = texts.Fill(texts.NumberOf(new NamespacedId(text)), into, values);
        return new string(into[..written]);
    }

    private static DefTypeRegistry DefTypes() => ModuleDefTypes.Of(new ThemeModule());
}
