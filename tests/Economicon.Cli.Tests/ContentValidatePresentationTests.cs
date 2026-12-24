// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// <c>econ content validate</c> over a pack set that brings screens, themes and text tables: each is listed
/// with the pack it came from, so an agent reads what a load's presentation content holds without a window
/// (goal.md of work/m5-layout-files, <i>Visible</i>; .claude/rules/visibility.md). Every listing is bounded
/// the way the report's others are, and the text run says the same as the <c>--json</c> one.
/// </summary>
public class ContentValidatePresentationTests
{
    private const int Ok = 0;

    private const string Defs = "defs/look.json";

    // Two packs, because the pack each thing came from is what the listing is for: the base pack brings a
    // screen, a theme and English, and the mod brings a second screen, a theme built on the first and French.
    private const string Base = "look";

    private const string Mod = "more";

    private const string BasePackDefs = """
        [
          { "type": "engine:ui-theme", "id": "look:day" },
          { "type": "engine:ui-language", "id": "look:english", "code": "en", "isDefault": true },
          { "type": "engine:ui-text", "id": "look:title-en", "text": "look:title",
            "language": "en", "value": "Readings" },
          { "type": "engine:ui-text", "id": "look:total-en", "text": "look:total",
            "language": "en", "value": "Total" },
          { "type": "engine:screen", "id": "look:main" },
          { "type": "engine:widget", "id": "look:body", "screen": "look:main", "kind": "engine:column" }
        ]
        """;

    // The three listings, by the name each has in the report.
    private static readonly string[] EveryListing = ["screens", "themes", "textTables"];

    private const string ModPackDefs = """
        [
          { "type": "engine:ui-theme", "id": "more:night", "basedOn": "look:day" },
          { "type": "engine:ui-language", "id": "more:french", "code": "fr", "isDefault": false },
          { "type": "engine:ui-text", "id": "more:title-fr", "text": "look:title",
            "language": "fr", "value": "Releves" },
          { "type": "engine:screen", "id": "more:panel" },
          { "type": "engine:widget", "id": "more:body", "screen": "more:panel", "kind": "engine:column" }
        ]
        """;

    [Test]
    public void ContentValidate_APackSetOfScreensThemesAndTextTables_ListsEachWithThePackItCameFrom()
    {
        using var folder = PackFolder.Create();

        var (exitCode, written, error) = Validate(TwoPacks(folder));

        Assert.That(exitCode, Is.EqualTo(Ok), error);
        var report = JsonDocument.Parse(written).RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(
                Listed(report, "screens"), Is.EqualTo(new[] { $"look:main at {Base}", $"more:panel at {Mod}" }));
            Assert.That(
                Listed(report, "themes"), Is.EqualTo(new[] { $"look:day at {Base}", $"more:night at {Mod}" }));
            Assert.That(
                Listed(report, "textTables"),
                Is.EqualTo(new[] { $"look:english at {Base}", $"more:french at {Mod}" }));
        });
    }

    /// <summary>
    /// What a reader looks for beside each thing: the view model a screen reads, the theme a theme is built
    /// on, and the language code and wording count of a text table.
    /// </summary>
    [Test]
    public void ContentValidate_APackSetOfScreensThemesAndTextTables_SaysWhatEachOneNamesBesideIt()
    {
        using var folder = PackFolder.Create();

        var (_, written, _) = Validate(TwoPacks(folder));

        var report = JsonDocument.Parse(written).RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(One(report, "themes", 1).GetProperty("basedOn").GetString(), Is.EqualTo("look:day"));
            Assert.That(One(report, "screens", 0).GetProperty("view").GetString(), Is.Null);
            var english = One(report, "textTables", 0);
            Assert.That(english.GetProperty("language").GetString(), Is.EqualTo("en"));
            Assert.That(english.GetProperty("fallback").GetBoolean(), Is.True, "English named itself the default");
            Assert.That(english.GetProperty("wordings").GetInt32(), Is.EqualTo(2));
            Assert.That(One(report, "textTables", 1).GetProperty("wordings").GetInt32(), Is.EqualTo(1));
        });
    }

    /// <summary>Each listing says what it holds in all, what was passed over and the limit of a page.</summary>
    [Test]
    public void ContentValidate_AskedForOneOfEachPastTheFirst_BoundsEveryListingAndSaysWhatItPassedOver()
    {
        using var folder = PackFolder.Create();

        var (_, written, _) = Validate(TwoPacks(folder), "--skip", "1", "--limit", "1");

        var report = JsonDocument.Parse(written).RootElement;
        Assert.Multiple(() =>
        {
            foreach (var listing in EveryListing)
            {
                Assert.That(Listing(report, listing).GetProperty("total").GetInt32(), Is.EqualTo(2), listing);
                Assert.That(Listing(report, listing).GetProperty("skipped").GetInt32(), Is.EqualTo(1), listing);
                Assert.That(Listing(report, listing).GetProperty("limit").GetInt32(), Is.EqualTo(1), listing);
                Assert.That(
                    Listing(report, listing).GetProperty("shown").GetArrayLength(), Is.EqualTo(1), listing);
            }

            Assert.That(
                Listed(report, "screens"), Is.EqualTo(new[] { $"more:panel at {Mod}" }), "the second of each");
        });
    }

    /// <summary>
    /// A modder reads the text run and a tool reads the <c>--json</c> one: both name every screen, theme and
    /// text table of the load with its pack.
    /// </summary>
    [Test]
    public void ContentValidate_TheSamePackSetAsText_PrintsTheSameScreensThemesAndTextTables()
    {
        using var folder = PackFolder.Create();
        var packs = TwoPacks(folder);

        var (asJson, written, _) = Validate(packs);
        var (asText, output, _) = Text(packs);

        Assert.That(asJson, Is.EqualTo(asText), "the two runs end the same way");
        var report = JsonDocument.Parse(written).RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(output, Does.Contain("2 screens"));
            Assert.That(output, Does.Contain("2 themes"));
            Assert.That(output, Does.Contain("2 text tables"));
            Assert.That(
                EveryListing.SelectMany(listing => Listed(report, listing)),
                Is.All.Matches<string?>(thing =>
                    thing is not null && output.Contains(thing, StringComparison.Ordinal)),
                "every thing the JSON run names is in the text run too, with the same pack");

            Assert.That(output, Does.Contain($"{Base} {Defs}:6"), "the screen at the line it was written on");
            Assert.That(output, Does.Contain("2 wordings, the fallback"), "English, with what it holds");
            Assert.That(output, Does.Contain("1 wording"), "and French, worded once");
            Assert.That(output, Does.Contain("on look:day"), "the theme the mod's theme is built on");
            Assert.That(output, Does.Not.Contain("view "), "neither screen reads a view model");
        });
    }

    // Each thing of one listing as "<id> at <pack>", which is what the listing is for and the start of the
    // line the text run prints for it.
    private static string[] Listed(JsonElement report, string listing) =>
        [.. Listing(report, listing).GetProperty("shown").EnumerateArray()
            .Select(thing => $"{thing.GetProperty("id").GetString()} at {thing.GetProperty("pack").GetString()}")];

    private static JsonElement One(JsonElement report, string listing, int at) =>
        Listing(report, listing).GetProperty("shown")[at];

    private static JsonElement Listing(JsonElement report, string listing) =>
        report.GetProperty("presentation").GetProperty(listing);

    private static string[] TwoPacks(PackFolder folder) =>
    [
        folder.Pack(Base, PackFolder.Manifest(Base), (Defs, BasePackDefs)),
        folder.Pack(Mod, PackFolder.Manifest(Mod), (Defs, ModPackDefs)),
    ];

    private static (int ExitCode, string Output, string Error) Validate(string[] packs, params string[] rest) =>
        Run(packs, ["--json", .. rest]);

    private static (int ExitCode, string Output, string Error) Text(string[] packs) => Run(packs, []);

    private static (int ExitCode, string Output, string Error) Run(string[] packs, string[] rest)
    {
        string[] arguments = ["content", "validate", .. packs, .. rest];
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = Program.Run(arguments, output, error);
        TestContext.Out.WriteLine($"econ {string.Join(' ', arguments)} -> {exitCode}");
        TestContext.Out.WriteLine(output.ToString());
        return (exitCode, output.ToString(), error.ToString());
    }
}
