// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// <c>econ content validate</c> over a pack that describes a screen: the layout is read through the same def
/// loader and the same position-carrying reader as every other def, so a screen of one container and one text
/// widget passes and a widget of a kind nothing registered is reported with its pack, file and line
/// (goal.md of work/m5-layout-files, <i>Visible</i>). A pack of several mistakes has every one of them
/// reported in the one run, and the <c>--json</c> run says the same as the text run about each.
/// </summary>
public class ContentValidateScreenTests
{
    // Design section 9: 0 no faults, 1 content faults.
    private const int Ok = 0;

    private const int ContentFaults = 1;

    private const string Screens = "defs/screens.json";

    private const string Pack = "screens";

    // Five mistakes in one layout: a screen naming a view model this tool knows none of, a container given a
    // binding although its kind shows no bound value, a widget of a kind nothing registered, a widget held by
    // a widget nothing declares, and a widget on a screen nothing declares.
    private const string FiveMistakes = """
        [
          { "type": "engine:screen", "id": "screens:main",
            "view": "screens:warmth" },
          { "type": "engine:widget", "id": "screens:body", "screen": "screens:main",
            "kind": "engine:column", "binding": "Place" },
          { "type": "engine:widget", "id": "screens:odd", "screen": "screens:main",
            "kind": "screens:nothing" },
          { "type": "engine:widget", "id": "screens:stray", "screen": "screens:main",
            "kind": "engine:text", "text": "Stray", "holder": "screens:gone" },
          { "type": "engine:widget", "id": "screens:elsewhere", "screen": "screens:other",
            "kind": "engine:text", "text": "Elsewhere" }
        ]
        """;

    // What those five are reported as, each at the line its value was written on, in file order.
    private static readonly (string Kind, int Line)[] OneLinePerMistake =
    [
        ("unknown-view-model", 3),
        ("field-the-widget-kind-has-not", 5),
        ("unknown-widget-kind", 7),
        ("widget-not-on-the-screen", 9),
        ("screen-not-declared", 10),
    ];

    [Test]
    public void ContentValidate_APackOfAColumnAndAText_ExitsOkAndNamesNoFault()
    {
        using var folder = PackFolder.Create();
        var packs = OnePack(folder, """
            [
              { "type": "engine:screen", "id": "screens:main" },
              { "type": "engine:widget", "id": "screens:body", "screen": "screens:main", "kind": "engine:column" },
              { "type": "engine:widget", "id": "screens:greeting", "screen": "screens:main",
                "kind": "engine:text", "holder": "screens:body", "text": "Trade" }
            ]
            """);

        var (exitCode, _, error) = Validate(packs);

        Assert.That(exitCode, Is.EqualTo(Ok), error);
    }

    [Test]
    public void ContentValidate_AWidgetOfAKindNothingRegistered_ReportsThePackTheFileAndTheLine()
    {
        using var folder = PackFolder.Create();
        var packs = OnePack(folder, """
            [
              { "type": "engine:screen", "id": "screens:main" },
              { "type": "engine:widget", "id": "screens:body", "screen": "screens:main", "kind": "screens:nothing" }
            ]
            """);

        var (exitCode, output, _) = Validate(packs);

        Assert.That(exitCode, Is.EqualTo(ContentFaults));
        Assert.Multiple(() =>
        {
            Assert.That(output, Does.Contain("screens:nothing"));
            Assert.That(output, Does.Contain(Screens));
            Assert.That(output, Does.Contain("\"line\":3"));
        });
    }

    [Test]
    public void ContentValidate_APackOfFiveMistakesInOneLayout_ExitsOneAndReportsEveryOneOfThem()
    {
        using var folder = PackFolder.Create();
        var packs = OnePack(folder, FiveMistakes);

        var (exitCode, output, _) = Text(packs);

        Assert.That(exitCode, Is.EqualTo(ContentFaults));
        Assert.Multiple(() =>
        {
            Assert.That(output, Does.Contain("5 faults"), "all five in the one run, and nothing else");
            Assert.That(
                OneLinePerMistake.Select(mistake => $"{Pack}/{Screens}:{mistake.Line}"),
                Is.All.Matches(SomewhereIn(output)),
                "each at the pack, file and line of the value that is wrong");
            Assert.That(
                OneLinePerMistake.Select(mistake => mistake.Kind),
                Is.All.Matches(SomewhereIn(output)),
                "and each under its own name for what is wrong");
        });
    }

    /// <summary>
    /// A field written on a widget whose kind reads none of it: the tool names the pack, the file, the line,
    /// the screen, the widget and the field, in the text run a modder reads and in the <c>--json</c> run a
    /// tool reads (goal.md of work/panel-look, <i>How the owner will check it</i>).
    /// </summary>
    [Test]
    public void ContentValidate_AColumnGivenAPadding_NamesThePackTheScreenTheWidgetAndTheFieldBothWays()
    {
        using var folder = PackFolder.Create();
        var packs = OnePack(folder, AColumnGivenAPadding);

        var (asJson, written, _) = Validate(packs);
        var (asText, output, _) = Text(packs);

        Assert.That(asJson, Is.EqualTo(ContentFaults));
        Assert.That(asText, Is.EqualTo(ContentFaults));
        var fault = JsonDocument.Parse(written).RootElement.GetProperty("errors")
            .GetProperty("shown").EnumerateArray().Single();
        Assert.Multiple(() =>
        {
            Assert.That(fault.GetProperty("kind").GetString(), Is.EqualTo("field-the-widget-kind-has-not"));
            Assert.That(fault.GetProperty("pack").GetString(), Is.EqualTo(Pack));
            Assert.That(fault.GetProperty("path").GetString(), Is.EqualTo(Screens));
            Assert.That(fault.GetProperty("line").GetInt32(), Is.EqualTo(5), "the line 'padding' is on");
            Assert.That(
                fault.GetProperty("ids").EnumerateArray().Single().GetString(),
                Is.EqualTo("screens:body"),
                "the widget the field was written on");
            Assert.That(
                fault.GetProperty("message").GetString(),
                Does.Contain("padding").And.Contain("screens:body").And.Contain("screens:main")
                    .And.Contain("engine:column"));
            Assert.That(output, Does.Contain($"{Pack}/{Screens}:5"), "and the text run says it all too");
            Assert.That(output, Does.Contain("field-the-widget-kind-has-not"));
            Assert.That(
                output,
                Does.Contain("padding").And.Contain("screens:body").And.Contain("screens:main"));
        });
    }

    // A column given the margin only a theme's style gives a container: a field engine:column reads none of.
    private const string AColumnGivenAPadding = """
        [
          { "type": "engine:screen", "id": "screens:main" },
          { "type": "engine:widget", "id": "screens:body", "screen": "screens:main",
            "kind": "engine:column",
            "padding": { "left": 12, "top": 12, "right": 12, "bottom": 12 } }
        ]
        """;

    /// <summary>
    /// A pack says in data what its screens read, so the one tool that reads content checks the bindings of
    /// a pack whose game is not running: no view model is registered in a run of the verb, and the screen
    /// still binds to the value its own pack declared (goal.md of work/m5-layout-files, T15).
    /// </summary>
    [Test]
    public void ContentValidate_AScreenBoundToAValueItsOwnPackDeclares_ExitsOkAndNamesNoFault()
    {
        using var folder = PackFolder.Create();
        var packs = OnePack(folder, """
            [
              { "type": "engine:view", "id": "screens:warmth",
                "shows": [ { "name": "Place", "holds": "text" } ], "gives": [ "warm" ] },
              { "type": "engine:screen", "id": "screens:main", "view": "screens:warmth" },
              { "type": "engine:widget", "id": "screens:body", "screen": "screens:main",
                "kind": "engine:column" },
              { "type": "engine:widget", "id": "screens:reading", "screen": "screens:main",
                "kind": "engine:text", "holder": "screens:body", "binding": "Place" },
              { "type": "engine:widget", "id": "screens:warmer", "screen": "screens:main",
                "kind": "engine:button", "holder": "screens:body", "text": "Warm", "command": "warm" }
            ]
            """);

        var (exitCode, _, error) = Validate(packs);

        Assert.That(exitCode, Is.EqualTo(Ok), error);
    }

    /// <summary>
    /// The whole point of the declaration: a binding the pack's own declaration has no name for is reported
    /// as that, with the pack, file and line of the binding (goal.md, <i>Done when</i> 2, "unknown binding").
    /// </summary>
    [Test]
    public void ContentValidate_ABindingTheDeclaredViewHasNoNameFor_ReportsThePackTheFileAndTheLine()
    {
        using var folder = PackFolder.Create();
        var packs = OnePack(folder, """
            [
              { "type": "engine:view", "id": "screens:warmth",
                "shows": [ { "name": "Place", "holds": "text" } ] },
              { "type": "engine:screen", "id": "screens:main", "view": "screens:warmth" },
              { "type": "engine:widget", "id": "screens:reading", "screen": "screens:main",
                "kind": "engine:text", "binding": "Plaice" }
            ]
            """);

        var (exitCode, output, _) = Text(packs);

        Assert.That(exitCode, Is.EqualTo(ContentFaults));
        Assert.Multiple(() =>
        {
            Assert.That(output, Does.Contain("1 fault"));
            Assert.That(output, Does.Contain("unknown-binding"));
            Assert.That(output, Does.Contain("Plaice"));
            Assert.That(output, Does.Contain($"{Pack}/{Screens}:6"), "the line the binding was written on");
        });
    }

    /// <summary>
    /// A kind of value the engine has no reader for is a value no <c>holds</c> can hold, reported where the
    /// declaration wrote it rather than against every screen that goes on to name the view.
    /// </summary>
    [Test]
    public void ContentValidate_AViewDeclaringAKindOfValueTheEngineHasNone_ReportsTheLineItWasWrittenOn()
    {
        using var folder = PackFolder.Create();
        var packs = OnePack(folder, """
            [
              { "type": "engine:view", "id": "screens:warmth",
                "shows": [ { "name": "Place", "holds": "weather" } ] }
            ]
            """);

        var (exitCode, output, _) = Text(packs);

        Assert.That(exitCode, Is.EqualTo(ContentFaults));
        Assert.Multiple(() =>
        {
            Assert.That(output, Does.Contain("1 fault"));
            Assert.That(output, Does.Contain("weather"));
            Assert.That(output, Does.Contain($"{Pack}/{Screens}:3"));
        });
    }

    /// <summary>
    /// A style class and a text ID are checked against the styles and wordings of the same load, so the one
    /// tool that reads a pack says where a typo in either is (goal.md of work/m5-layout-files, T8).
    /// </summary>
    [Test]
    public void ContentValidate_AWidgetStyledAndWordedByWhatThePackDeclares_ExitsOkAndNamesNoFault()
    {
        using var folder = PackFolder.Create();
        var packs = OnePack(folder, TheLookAndOneScreen(
            "\"styleClass\": \"header\", \"says\": \"screens:title\""));

        var (exitCode, _, error) = Validate(packs);

        Assert.That(exitCode, Is.EqualTo(Ok), error);
    }

    [Test]
    public void ContentValidate_AWidgetNamingAStyleClassAndATextNothingDeclares_ExitsOneAndReportsBoth()
    {
        using var folder = PackFolder.Create();
        var packs = OnePack(folder, TheLookAndOneScreen(
            "\"styleClass\": \"banner\", \"says\": \"screens:nothing-words-this\""));

        var (exitCode, output, _) = Text(packs);

        Assert.That(exitCode, Is.EqualTo(ContentFaults));
        Assert.Multiple(() =>
        {
            Assert.That(output, Does.Contain("2 faults"));
            Assert.That(output, Does.Contain("style-class-nothing-styles"));
            Assert.That(output, Does.Contain("text-nothing-words"));
            Assert.That(output, Does.Contain($"{Pack}/{Screens}:11"), "both at the line they were written on");
        });
    }

    /// <summary>
    /// A screen of one text widget beside the look and the wording it names, with
    /// <paramref name="styledAndWorded"/> written on the widget at line 11 of the file.
    /// </summary>
    private static string TheLookAndOneScreen(string styledAndWorded) => $$"""
        [
          { "type": "engine:ui-theme", "id": "screens:look" },
          { "type": "engine:ui-style", "id": "screens:text-header", "theme": "screens:look",
            "widget": "engine:text", "styleClass": "header", "foreground": "#c8b400" },
          { "type": "engine:ui-language", "id": "screens:english", "code": "en", "isDefault": true },
          { "type": "engine:ui-text", "id": "screens:title-en", "text": "screens:title",
            "language": "en", "value": "Readings" },
          { "type": "engine:screen", "id": "screens:main" },
          { "type": "engine:widget", "id": "screens:heading", "screen": "screens:main",
            "kind": "engine:text",
            {{styledAndWorded}} }
        ]
        """;

    /// <summary>
    /// A widget is one def, so two widgets under one ID and a value of a type no field of a widget holds are
    /// the def loader's own faults, found before the layout is read at all: both are reported in the one run
    /// that reads the file, and no fault of a layout is ever a follow-on of another (design section 7).
    /// </summary>
    [Test]
    public void ContentValidate_AWidgetIdWrittenTwiceAndAValueOfTheWrongType_ExitsOneAndReportsBoth()
    {
        using var folder = PackFolder.Create();
        var packs = OnePack(folder, """
            [
              { "type": "engine:screen", "id": "screens:main" },
              { "type": "engine:widget", "id": "screens:body", "screen": "screens:main",
                "kind": "engine:column" },
              { "type": "engine:widget", "id": "screens:body", "screen": "screens:main",
                "kind": 7 }
            ]
            """);

        var (exitCode, output, _) = Text(packs);

        Assert.That(exitCode, Is.EqualTo(ContentFaults));
        Assert.Multiple(() =>
        {
            Assert.That(output, Does.Contain("2 faults"));
            Assert.That(output, Does.Contain("def-id-twice-in-pack"));
            Assert.That(output, Does.Contain("wrong-field-type"));
            Assert.That(output, Does.Contain($"{Pack}/{Screens}:5"), "the second widget under that ID");
            Assert.That(output, Does.Contain($"{Pack}/{Screens}:6"), "and the value no 'kind' could hold");
        });
    }

    /// <summary>
    /// A tool reads the <c>--json</c> run and a modder reads the text one: both are the same faults, so each
    /// kind, pack, file and line of the one is in the other (goal.md, <i>Visible</i>).
    /// </summary>
    [Test]
    public void ContentValidate_TheSamePackAsJsonAndAsText_ReportsTheSameKindPackFileAndLineForEachFault()
    {
        using var folder = PackFolder.Create();
        var packs = OnePack(folder, FiveMistakes);

        var (asJson, written, _) = Validate(packs);
        var (asText, output, _) = Text(packs);

        Assert.That(asJson, Is.EqualTo(asText), "the two runs end the same way");
        var faults = JsonDocument.Parse(written).RootElement.GetProperty("errors").GetProperty("shown");
        Assert.That(faults.GetArrayLength(), Is.EqualTo(OneLinePerMistake.Length));
        Assert.That(
            faults.EnumerateArray().Select(OneLineOf),
            Is.All.Matches(SomewhereIn(output)),
            "and says the same about every fault of the pack");
    }

    // True of a line the run wrote somewhere in its output, so a test says what every fault must say
    // without walking them itself.
    private static Predicate<string?> SomewhereIn(string output) =>
        expected => expected is not null && output.Contains(expected, StringComparison.Ordinal);

    // One fault of the JSON run as the text run writes it: the place and the kind, which is what a modder
    // fixing the pack and a tool matching on the fault both go by.
    private static string OneLineOf(JsonElement fault) =>
        $"{fault.GetProperty("pack").GetString()}/{fault.GetProperty("path").GetString()}"
        + $":{fault.GetProperty("line").GetInt32()}:{fault.GetProperty("column").GetInt32()}: "
        + fault.GetProperty("kind").GetString();

    private static string[] OnePack(PackFolder folder, string defs) =>
        [folder.Pack(Pack, PackFolder.Manifest(Pack), (Screens, defs))];

    /// <summary>
    /// Runs the verb over a pack set with the catalog <c>econ</c> itself runs with, so the screen def types
    /// reach it the way they reach the binary, and writes what it wrote into the test's own output
    /// (.claude/rules/visibility.md).
    /// </summary>
    private static (int ExitCode, string Output, string Error) Validate(string[] packs) => Run(packs, "--json");

    /// <summary>The same run as the text a modder reads rather than as JSON.</summary>
    private static (int ExitCode, string Output, string Error) Text(string[] packs) => Run(packs);

    private static (int ExitCode, string Output, string Error) Run(string[] packs, params string[] rest)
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
