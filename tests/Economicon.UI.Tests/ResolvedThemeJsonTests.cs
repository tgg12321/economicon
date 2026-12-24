// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// A resolved theme read back from its JSON, so an agent checking its own work sees every widget kind, every
/// style class, every value and the pack each value came from without a window to look at
/// (goal work/m5-themes-text, *Visibility*).
/// </summary>
public class ResolvedThemeJsonTests
{
    [Test]
    public void Write_AResolvedTheme_ListsEveryWidgetKindAndStyleClassItStyles()
    {
        var written = Written("testpack.themes:dark");

        Assert.That(written.RootElement.GetProperty("theme").GetString(), Is.EqualTo("testpack.themes:dark"));
        var styles = written.RootElement.GetProperty("styles").EnumerateArray().ToArray();
        Assert.That(styles, Has.Length.EqualTo(6));
        Assert.Multiple(() =>
        {
            Assert.That(Slot(styles[0]), Is.EqualTo((0, "", "")), "the style a widget nothing styles gets");
            Assert.That(Slot(styles[1]), Is.EqualTo((1, "engine:column", "")));
            Assert.That(Slot(styles[2]), Is.EqualTo((2, "engine:focus-mark", "")));
            Assert.That(Slot(styles[3]), Is.EqualTo((3, "engine:line-chart", "")));
            Assert.That(Slot(styles[4]), Is.EqualTo((4, "engine:table", "")));
            Assert.That(Slot(styles[5]), Is.EqualTo((5, "engine:table", "header")));
        });
    }

    [Test]
    public void Write_AValueOfAStyle_NamesItAndTheStyleAndPackItCameFrom()
    {
        var written = Written("testpack.themes:dark");

        var header = Styled(written, "engine:table", "header").GetProperty("values");
        Assert.Multiple(() =>
        {
            Assert.That(header.GetProperty("foreground").GetProperty("value").GetString(), Is.EqualTo("#e6e6e6ff"));
            Assert.That(
                header.GetProperty("foreground").GetProperty("style").GetString(),
                Is.EqualTo("testpack.themes:dark-table"));
            Assert.That(
                header.GetProperty("foreground").GetProperty("theme").GetString(),
                Is.EqualTo("testpack.themes:dark"));
            Assert.That(
                header.GetProperty("foreground").GetProperty("pack").GetString(),
                Is.EqualTo("testpack.themes"));
            Assert.That(
                header.GetProperty("foreground").GetProperty("file").GetString(),
                Is.EqualTo("defs/themes.json"));
            Assert.That(header.GetProperty("foreground").GetProperty("line").GetInt32(), Is.GreaterThan(0));
            Assert.That(header.GetProperty("fontSize").GetProperty("value").GetInt32(), Is.EqualTo(16));
            Assert.That(
                header.GetProperty("fontSize").GetProperty("style").GetString(),
                Is.EqualTo("testpack.themes:plain-table-header"));
        });
    }

    [Test]
    public void Write_EveryKindOfValueAStyleSets_WritesItAsTheStyleFileSpellsIt()
    {
        var written = Written("testpack.themes:plain");

        var column = Styled(written, "engine:column", "").GetProperty("values");
        var table = Styled(written, "engine:table", "").GetProperty("values");
        Assert.Multiple(() =>
        {
            Assert.That(column.GetProperty("mainAlignment").GetProperty("value").GetString(), Is.EqualTo("start"));
            Assert.That(column.GetProperty("crossAlignment").GetProperty("value").GetString(), Is.EqualTo("stretch"));
            Assert.That(column.GetProperty("gap").GetProperty("value").GetInt32(), Is.EqualTo(6));
            Assert.That(table.GetProperty("font").GetProperty("value").GetString(), Is.EqualTo("testpack.themes:body"));
            Assert.That(table.GetProperty("icon").GetProperty("value").GetString(), Is.EqualTo("testpack.themes:icon"));
            Assert.That(Inset(table.GetProperty("padding").GetProperty("value")), Is.EqualTo((8, 4, 8, 4)));
            Assert.That(table.GetProperty("background").GetProperty("value").GetString(), Is.EqualTo("#f0f0f0ff"));
        });
    }

    [Test]
    public void Write_AFieldNoStyleOfTheThemeSets_IsThereAndEmpty()
    {
        var written = Written("testpack.themes:plain");

        var column = Styled(written, "engine:column", "").GetProperty("values");

        Assert.Multiple(() =>
        {
            Assert.That(column.GetProperty("background").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(column.GetProperty("padding").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(column.GetProperty("font").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(column.GetProperty("icon").ValueKind, Is.EqualTo(JsonValueKind.Null));
        });
    }

    [Test]
    public void Write_AColourThatIsNotOpaque_WritesThePremultipliedChannelsTheEngineDrawsWith()
    {
        var written = Written("testpack.themes:dark");

        var table = Styled(written, "engine:table", "").GetProperty("values");

        Assert.That(table.GetProperty("surface").GetProperty("value").GetString(), Is.EqualTo("#80808080"));
    }

    private static JsonDocument Written(string theme)
    {
        var themes = new ThemeLibrary();
        var load = ThemePacks.Loaded(themes, ThemePacks.CommittedPack);
        Assert.That(load.Errors, Is.Empty);
        using var output = new MemoryStream();

        ResolvedThemeJson.Write(themes.Resolve(new NamespacedId(theme)), output);

        return JsonDocument.Parse(output.ToArray());
    }

    private static JsonElement Styled(JsonDocument written, string widget, string styleClass) =>
        written.RootElement.GetProperty("styles").EnumerateArray().Single(
            style => Slot(style) is var (_, named, classed)
                && string.Equals(named, widget, StringComparison.Ordinal)
                && string.Equals(classed, styleClass, StringComparison.Ordinal));

    private static (int Style, string Widget, string StyleClass) Slot(JsonElement style) => (
        style.GetProperty("style").GetInt32(),
        style.GetProperty("widget").GetString()!,
        style.GetProperty("styleClass").GetString()!);

    private static (int Left, int Top, int Right, int Bottom) Inset(JsonElement padding) => (
        padding.GetProperty("left").GetInt32(),
        padding.GetProperty("top").GetInt32(),
        padding.GetProperty("right").GetInt32(),
        padding.GetProperty("bottom").GetInt32());
}
