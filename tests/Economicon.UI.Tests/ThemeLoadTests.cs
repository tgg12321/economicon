// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Content.Tests;
using Economicon.Core;
using Economicon.Render;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// Themes and styles as pack content (design section 10, goal work/m5-themes-text): one def per style, each
/// naming the theme, the widget kind and the style class it styles, loaded through the def registry and
/// checked by the library's own stage. A value that is no colour, no size, no ID and no choice the engine
/// names is reported with the pack, the file and the line it was written on, and a load that reported
/// anything publishes nothing.
/// </summary>
public class ThemeLoadTests
{
    private const string PlainTable = "testpack.themes:plain-table";

    private const string Header = "testpack.themes:plain-table-header";

    private const string DarkTable = "testpack.themes:dark-table";

    private const string Column = "testpack.themes:plain-column";

    /// <summary>
    /// The line the one field under test sits on in <see cref="StyleWriting"/>: the def file opens with a
    /// theme, then the style, its type, its ID, its theme and its widget, and the field under test is last.
    /// </summary>
    private const int LineOfTheLastField = 8;

    private static readonly string[] TheTwoThemesOfTheCommittedPack =
        ["testpack.themes:dark", "testpack.themes:plain"];

    [Test]
    public void Load_AFolderPacksStyles_ReadsEveryValueOfTheOneWrittenWholeAndWhereItCameFrom()
    {
        var themes = new ThemeLibrary();

        var load = ThemePacks.Loaded(themes, ThemePacks.CommittedPack);

        Assert.That(load.Errors, Is.Empty);
        var table = ThemePacks.Style(themes, PlainTable);
        Assert.Multiple(() =>
        {
            Assert.That(table.Theme, Is.EqualTo(new NamespacedId("testpack.themes:plain")));
            Assert.That(table.Widget, Is.EqualTo(WidgetTree.Table));
            Assert.That(table.StyleClass, Is.Null);
            Assert.That(table.Background, Is.EqualTo(new Rgba(240, 240, 240, 255)));
            Assert.That(table.Surface, Is.EqualTo(new Rgba(255, 255, 255, 255)));
            Assert.That(table.Foreground, Is.EqualTo(new Rgba(27, 27, 27, 255)));
            Assert.That(table.Accent, Is.EqualTo(new Rgba(59, 110, 165, 255)));
            Assert.That(table.HoveredSurface, Is.EqualTo(new Rgba(232, 232, 232, 255)));
            Assert.That(table.DisabledSurface, Is.EqualTo(new Rgba(208, 208, 208, 255)));
            Assert.That(table.DisabledForeground, Is.EqualTo(new Rgba(140, 140, 140, 255)));
            Assert.That(table.Font, Is.EqualTo(new NamespacedId("testpack.themes:body")));
            Assert.That(table.Icon, Is.EqualTo(new NamespacedId("testpack.themes:icon")));
            Assert.That(table.FontSize, Is.EqualTo(14));
            Assert.That(table.Height, Is.EqualTo(22));
            Assert.That(table.Padding, Is.EqualTo(new Padding(8, 4, 8, 4)));
            Assert.That(table.Where.Pack, Is.EqualTo("testpack.themes"));
            Assert.That(table.Where.Path, Is.EqualTo("defs/themes.json"));
        });
    }

    [Test]
    public void Load_AStyleClass_SetsTheFieldsItNamesAndLeavesTheRestUnset()
    {
        var themes = new ThemeLibrary();

        ThemePacks.Loaded(themes, ThemePacks.CommittedPack);

        var header = ThemePacks.Style(themes, Header);
        Assert.Multiple(() =>
        {
            Assert.That(header.StyleClass, Is.EqualTo("header"));
            Assert.That(header.Foreground, Is.EqualTo(new Rgba(0, 0, 0, 255)));
            Assert.That(header.FontSize, Is.EqualTo(16));
            Assert.That(header.Background, Is.Null, "a class sets no field it did not name");
            Assert.That(header.Height, Is.Null);
            Assert.That(header.Padding, Is.Null);
            Assert.That(header.Font, Is.Null);
        });
    }

    [Test]
    public void Load_TheChoicesAStyleNames_ReadsThemAsTheEnginesOwnValues()
    {
        var themes = new ThemeLibrary();

        ThemePacks.Loaded(themes, ThemePacks.CommittedPack);

        var column = ThemePacks.Style(themes, Column);
        Assert.Multiple(() =>
        {
            Assert.That(column.Gap, Is.EqualTo(6));
            Assert.That(column.MainAlignment, Is.EqualTo(MainAlignment.Start));
            Assert.That(column.CrossAlignment, Is.EqualTo(CrossAlignment.Stretch));
        });
    }

    [Test]
    public void Load_AColourThatIsNotOpaque_PremultipliesItsChannels()
    {
        var themes = new ThemeLibrary();

        ThemePacks.Loaded(themes, ThemePacks.CommittedPack);

        // #ffffff80: the alpha stays as written and each channel is multiplied by it, as every colour the
        // engine draws with is already multiplied.
        Assert.That(ThemePacks.Style(themes, DarkTable).Surface, Is.EqualTo(new Rgba(128, 128, 128, 128)));
    }

    [Test]
    public void Load_AThemeBuiltOnAnother_KeepsWhatItIsBuiltOnAndSortsTheThemesById()
    {
        var themes = new ThemeLibrary();

        ThemePacks.Loaded(themes, ThemePacks.CommittedPack);

        Assert.That(
            themes.Themes.Select(theme => theme.Id.ToString()),
            Is.EqualTo(TheTwoThemesOfTheCommittedPack));
        Assert.Multiple(() =>
        {
            Assert.That(themes.Themes[0].BasedOn, Is.EqualTo(new NamespacedId("testpack.themes:plain")));
            Assert.That(themes.Themes[1].BasedOn, Is.Null);
        });
    }

    [TestCase("\"background\": \"#1b1b1\"", "is no colour")]
    [TestCase("\"background\": \"1b1b1b\"", "is no colour")]
    [TestCase("\"background\": \"#1b1b1g\"", "is no colour")]
    [TestCase("\"background\": \"#1b1b1 \"", "is no colour")]
    [TestCase("\"mainAlignment\": \"middle\"", "is no 'mainAlignment' the engine names")]
    [TestCase("\"crossAlignment\": \"Stretch\"", "is no 'crossAlignment' the engine names")]
    [TestCase("\"styleClass\": \"\"", "A style class is a name")]
    [TestCase("\"icon\": \"icon\"", "is no 'icon'")]
    public void Load_AValueTheEngineCannotRead_ReportsThePackFileAndLineOfThatValue(string written, string said)
    {
        using var folder = TestFolder.Create();
        var themes = new ThemeLibrary();

        var load = ThemePacks.Written(themes, folder, StyleWriting(written));

        var fault = load.Errors.Single();
        Assert.Multiple(() =>
        {
            Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.WrongFieldType));
            Assert.That(fault.Stage, Is.EqualTo(ContentStage.Checks));
            Assert.That(fault.Where.Pack, Is.EqualTo(ThemePacks.Pack));
            Assert.That(fault.Where.Path, Is.EqualTo("defs/themes.json"));
            Assert.That(fault.Where.Line, Is.EqualTo(LineOfTheLastField), "the line the value is on");
            Assert.That(fault.Message, Does.Contain(said));
        });
    }

    [TestCase("\"plain\"", "\"engine:table\"", "\"testpack.themes:body\"", 6, "is no 'theme'")]
    [TestCase("\"testpack.themes:plain\"", "\"engine table\"", "\"testpack.themes:body\"", 7, "is no 'widget'")]
    [TestCase("\"testpack.themes:plain\"", "\"engine:table\"", "\"testpack.themes:\"", 8, "is no 'font'")]
    public void Load_AnIdThatIsNotNamedPackName_ReportsThePackFileAndLineOfThatValue(
        string theme, string widget, string font, int line, string said)
    {
        using var folder = TestFolder.Create();
        var themes = new ThemeLibrary();

        var load = ThemePacks.Written(themes, folder, StyleNaming(theme, widget, font));

        var fault = load.Errors.Single();
        Assert.Multiple(() =>
        {
            Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.WrongFieldType));
            Assert.That(fault.Where.Line, Is.EqualTo(line));
            Assert.That(fault.Message, Does.Contain(said));
        });
    }

    [TestCase("\"fontSize\": { \"pixels\": -1 }")]
    [TestCase("\"padding\": { \"left\": 0, \"top\": -2, \"right\": 0, \"bottom\": 0 }")]
    public void Load_ASizeOutsideWhatAStyleMaySet_ReportsThePackFileAndLineOfThatValue(string written)
    {
        using var folder = TestFolder.Create();
        var themes = new ThemeLibrary();

        var load = ThemePacks.Written(themes, folder, StyleWriting(written));

        var fault = load.Errors.Single();
        Assert.Multiple(() =>
        {
            Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.FieldOutOfRange));
            Assert.That(fault.Where.Line, Is.EqualTo(LineOfTheLastField));
            Assert.That(fault.Message, Does.Contain("is no size in pixels"));
        });
    }

    [TestCase("\"fontSize\": { \"pixels\": 0 }")]
    [TestCase("\"fontSize\": { \"pixels\": 513 }")]
    public void Load_AFontSizeNoGlyphCanBeRasterizedAt_ReportsThePackFileAndLineOfThatValue(string written)
    {
        using var folder = TestFolder.Create();
        var themes = new ThemeLibrary();

        var load = ThemePacks.Written(themes, folder, StyleWriting(written));

        var fault = load.Errors.Single();
        Assert.Multiple(() =>
        {
            Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.FieldOutOfRange));
            Assert.That(fault.Where.Line, Is.EqualTo(LineOfTheLastField));
            Assert.That(fault.Message, Does.Contain("is no font size in pixels"));
        });
    }

    [Test]
    public void Load_AFieldNoStyleHas_ReportsThePackFileAndLineOfThatField()
    {
        using var folder = TestFolder.Create();
        var themes = new ThemeLibrary();

        var load = ThemePacks.Written(themes, folder, StyleWriting("\"shadow\": \"#000000\""));

        var fault = load.Errors.Single();
        Assert.Multiple(() =>
        {
            Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.UnknownField));
            Assert.That(fault.Where.Pack, Is.EqualTo(ThemePacks.Pack));
            Assert.That(fault.Where.Line, Is.EqualTo(LineOfTheLastField));
            Assert.That(fault.Message, Does.Contain("shadow"));
        });
    }

    [Test]
    public void Load_AStyleOfAThemeNoPackDeclares_ReportsThePackFileAndLineOfThatValue()
    {
        using var folder = TestFolder.Create();
        var themes = new ThemeLibrary();

        var load = ThemePacks.Written(themes, folder, """
            [
              { "type": "engine:ui-theme", "id": "testpack.themes:plain" },
              {
                "type": "engine:ui-style",
                "id": "testpack.themes:plain-table",
                "theme": "testpack.themes:plane",
                "widget": "engine:table"
              }
            ]
            """);

        var fault = load.Errors.Single();
        Assert.Multiple(() =>
        {
            Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.MissingReference));
            Assert.That(fault.Where.Line, Is.EqualTo(6));
            Assert.That(fault.Message, Does.Contain("'testpack.themes:plane' is no theme"));
        });
    }

    [Test]
    public void Load_AThemeBuiltOnOneNoPackDeclares_ReportsThePackFileAndLineOfThatValue()
    {
        using var folder = TestFolder.Create();
        var themes = new ThemeLibrary();

        var load = ThemePacks.Written(themes, folder, """
            [
              {
                "type": "engine:ui-theme",
                "id": "testpack.themes:dark",
                "basedOn": "testpack.themes:plain"
              }
            ]
            """);

        var fault = load.Errors.Single();
        Assert.Multiple(() =>
        {
            Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.MissingReference));
            Assert.That(fault.Where.Line, Is.EqualTo(5));
        });
    }

    [Test]
    public void Load_ThemesBuiltOnEachOtherInACircle_ReportsTheCircleRatherThanWalkingIt()
    {
        using var folder = TestFolder.Create();
        var themes = new ThemeLibrary();

        var load = ThemePacks.Written(themes, folder, """
            [
              { "type": "engine:ui-theme", "id": "testpack.themes:one", "basedOn": "testpack.themes:two" },
              { "type": "engine:ui-theme", "id": "testpack.themes:two", "basedOn": "testpack.themes:one" }
            ]
            """);

        Assert.That(load.Errors.Select(fault => fault.Kind), Is.All.EqualTo(ContentErrorKind.ParentCycle));
        Assert.That(load.Errors, Is.Not.Empty);
        Assert.That(load.Errors[0].Message, Does.Contain("is built on itself"));
    }

    [Test]
    public void Load_TwoValuesTheEngineCannotRead_ReportsBothInOneRun()
    {
        using var folder = TestFolder.Create();
        var themes = new ThemeLibrary();

        var load = ThemePacks.Written(
            themes, folder, StyleWriting("\"background\": \"nope\",\n    \"mainAlignment\": \"middle\""));

        Assert.That(load.Errors, Has.Length.EqualTo(2));
    }

    [Test]
    public void Load_ALoadThatReportedAFault_LeavesTheStylesAlreadyInUseInUse()
    {
        using var folder = TestFolder.Create();
        var themes = new ThemeLibrary();
        ThemePacks.Loaded(themes, ThemePacks.CommittedPack);
        var before = themes.Styles;

        var load = ThemePacks.Written(themes, folder, StyleWriting("\"background\": \"nope\""));

        Assert.That(load.Errors, Is.Not.Empty);
        Assert.Multiple(() =>
        {
            Assert.That(themes.Styles, Is.EqualTo(before));
            Assert.That(themes.Themes.Select(theme => theme.Id.ToString()), Does.Contain("testpack.themes:dark"));
        });
    }

    [Test]
    public void Load_AModPatchingOneColour_ChangesThatColourAndLeavesTheRestOfTheStyle()
    {
        using var folder = TestFolder.Create();
        var themes = new ThemeLibrary();

        var load = ThemePacks.Written(
            themes,
            folder,
            (ThemePacks.Pack, """
                [
                  { "type": "engine:ui-theme", "id": "testpack.themes:plain" },
                  {
                    "type": "engine:ui-style",
                    "id": "testpack.themes:plain-table",
                    "theme": "testpack.themes:plain",
                    "widget": "engine:table",
                    "foreground": "#1b1b1b",
                    "fontSize": { "pixels": 14 }
                  }
                ]
                """),
            ("testpack.restyle", """
                [
                  {
                    "type": "engine:ui-style",
                    "id": "testpack.themes:plain-table",
                    "patch": { "foreground": "#ffd080" }
                  }
                ]
                """));

        Assert.That(load.Errors, Is.Empty);
        var table = ThemePacks.Style(themes, PlainTable);
        Assert.Multiple(() =>
        {
            Assert.That(table.Foreground, Is.EqualTo(new Rgba(255, 208, 128, 255)));
            Assert.That(table.FontSize, Is.EqualTo(14), "a patch leaves the fields it does not name");
        });
    }

    /// <summary>
    /// Two mods over one style, each naming a field the other does not: both patches are in the style the
    /// load publishes (goal.md, <i>Moddability</i>). A load that took one mod's patch as the whole style
    /// would leave the other's field at the base pack's value.
    /// </summary>
    [Test]
    public void Load_TwoModsPatchingDifferentFieldsOfOneStyle_TakesBoth()
    {
        using var folder = TestFolder.Create();
        var themes = new ThemeLibrary();

        var load = TwoModsOverThePlainTable(
            themes,
            folder,
            """ "surface": "#101010" """,
            """ "foreground": "#f0f0f0" """);

        Assert.That(load.Errors, Is.Empty);
        var table = ThemePacks.Style(themes, PlainTable);
        Assert.Multiple(() =>
        {
            Assert.That(table.Surface, Is.EqualTo(new Rgba(16, 16, 16, 255)), "the first mod's field");
            Assert.That(table.Foreground, Is.EqualTo(new Rgba(240, 240, 240, 255)), "the second mod's field");
            Assert.That(table.FontSize, Is.EqualTo(14), "the field neither mod names");
        });
    }

    /// <summary>
    /// Two mods over one field of one style: the one later in load order wins, which is the order the second
    /// depending on the first fixes (goal.md, <i>Moddability</i>).
    /// </summary>
    [Test]
    public void Load_TwoModsPatchingOneFieldOfOneStyle_TakesTheOneLaterInLoadOrder()
    {
        using var folder = TestFolder.Create();
        var themes = new ThemeLibrary();

        var load = TwoModsOverThePlainTable(
            themes,
            folder,
            """ "surface": "#101010" """,
            """ "surface": "#202020" """);

        Assert.That(load.Errors, Is.Empty);
        Assert.That(
            ThemePacks.Style(themes, PlainTable).Surface, Is.EqualTo(new Rgba(32, 32, 32, 255)));
    }

    /// <summary>
    /// The base pack's plain table under two mods, each patching it with the fields handed in. The second
    /// mod depends on the first, so the load order is fixed by what the packs declare and not by how the
    /// folders were handed over.
    /// </summary>
    private static ContentLoad TwoModsOverThePlainTable(
        ThemeLibrary themes, TestFolder folder, string first, string second)
    {
        var packs = new[]
        {
            TestPacks.PackAt(folder, ThemePacks.Pack, null, ("defs/themes.json", $$"""
                [
                  { "type": "engine:ui-theme", "id": "testpack.themes:plain" },
                  {
                    "type": "engine:ui-style",
                    "id": "{{PlainTable}}",
                    "theme": "testpack.themes:plain",
                    "widget": "engine:table",
                    "surface": "#ffffff",
                    "foreground": "#1b1b1b",
                    "fontSize": { "pixels": 14 }
                  }
                ]
                """)),
            TestPacks.PackAt(folder, "testpack.restyle-first", ThemePacks.Pack, ("defs/themes.json", $$"""
                [{ "type": "engine:ui-style", "id": "{{PlainTable}}", "patch": { {{first}} } }]
                """)),
            TestPacks.PackAt(
                folder, "testpack.restyle-second", "testpack.restyle-first", ("defs/themes.json", $$"""
                [{ "type": "engine:ui-style", "id": "{{PlainTable}}", "patch": { {{second}} } }]
                """)),
        };

        using var opened = PackSet.Open([.. packs]);
        Assert.That(opened.Errors, Is.Empty);
        Assert.That(
            opened.Packs.Select(pack => pack.Manifest.Id),
            Is.EqualTo(new[] { ThemePacks.Pack, "testpack.restyle-first", "testpack.restyle-second" }),
            "the load order the two mods' dependencies fix");
        return ThemePacks.Loaded(themes, opened);
    }

    [Test]
    public void Load_NoThemeOrStyleAtAll_PublishesNothingAndReportsNothing()
    {
        using var folder = TestFolder.Create();
        var themes = new ThemeLibrary();

        var load = ThemePacks.Written(themes, folder, "[]");

        Assert.That(load.Errors, Is.Empty);
        Assert.Multiple(() =>
        {
            Assert.That(themes.Themes, Is.Empty);
            Assert.That(themes.Styles, Is.Empty);
        });
    }

    [TestCase("#000000", 0, 0, 0, 255)]
    [TestCase("#FFFFFF", 255, 255, 255, 255)]
    [TestCase("#3b6ea5ff", 59, 110, 165, 255)]
    [TestCase("#ffffff00", 0, 0, 0, 0)]
    public void ColourOf_AColourAsAStyleWritesIt_IsThatColourPremultiplied(
        string written, int red, int green, int blue, int alpha)
    {
        Assert.That(
            ThemeLibrary.ColourOf(written),
            Is.EqualTo(new Rgba((byte)red, (byte)green, (byte)blue, (byte)alpha)));
    }

    private static string StyleWriting(string field) => $$"""
        [
          { "type": "engine:ui-theme", "id": "testpack.themes:plain" },
          {
            "type": "engine:ui-style",
            "id": "testpack.themes:plain-table",
            "theme": "testpack.themes:plain",
            "widget": "engine:table",
            {{field}}
          }
        ]
        """;

    private static string StyleNaming(string theme, string widget, string font) => $$"""
        [
          { "type": "engine:ui-theme", "id": "testpack.themes:plain" },
          {
            "type": "engine:ui-style",
            "id": "testpack.themes:plain-table",
            "theme": {{theme}},
            "widget": {{widget}},
            "font": {{font}}
          }
        ]
        """;
}
