// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Content.Tests;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// A widget a layout file turned off: every kind that holds whether it is on reads the field, an input named
/// by widget ID is refused as disabled, and a kind that is on whenever the screen shows it reports a file
/// that wrote the field with the pack, the file and the line.
/// </summary>
/// <remarks>
/// The field is what lets a pack - the base game's or a mod's - ship a button nothing can press yet. Without
/// it only code could turn one off, which is a widget no mod can reach (.claude/rules/moddability.md).
/// </remarks>
internal sealed class TurnedOffWidgetTests
{
    private const int PixelSize = 13;

    private const string Screen = "testpack.screens:main";

    private const string TurnedOffField = "turnedOff";

    // One widget of each kind that holds whether it is on, each turned off by the file, beside a button the
    // file said nothing about: the one that was left alone is what says the field and not the kind turned
    // the others off.
    private const string EveryKindThatCanBeTurnedOff = """
        [
          { "type": "engine:screen", "id": "testpack.screens:main" },
          { "type": "engine:widget", "id": "testpack.screens:save",
            "screen": "testpack.screens:main", "kind": "engine:button", "text": "Save",
            "turnedOff": { "truth": true } },
          { "type": "engine:widget", "id": "testpack.screens:load",
            "screen": "testpack.screens:main", "kind": "engine:button", "text": "Load" },
          { "type": "engine:widget", "id": "testpack.screens:pause",
            "screen": "testpack.screens:main", "kind": "engine:checkbox", "text": "Pause",
            "turnedOff": { "truth": true } },
          { "type": "engine:widget", "id": "testpack.screens:name",
            "screen": "testpack.screens:main", "kind": "engine:text-field",
            "turnedOff": { "truth": true } },
          { "type": "engine:widget", "id": "testpack.screens:count",
            "screen": "testpack.screens:main", "kind": "engine:number-field",
            "wholeRange": { "lowest": 0, "highest": 100 }, "turnedOff": { "truth": true } }
        ]
        """;

    [Test]
    public void Build_APackTurningOffEveryKindThatHoldsWhetherItIsOn_TurnsEachOfThemOffAndNoOther()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), new ViewModelTypes());
        var load = ScreenPacks.Written(screens, folder, EveryKindThatCanBeTurnedOff);
        Assert.That(load.Errors, Is.Empty, Faults(load));
        var tree = new WidgetTree();

        screens.Open(tree, new NamespacedId(Screen), new FixedAdvanceFontFace(), PixelSize);

        Assert.Multiple(() =>
        {
            Assert.That(tree.IsEnabled(tree.WidgetOf("testpack.screens:save")), Is.False, "the button");
            Assert.That(tree.IsEnabled(tree.WidgetOf("testpack.screens:pause")), Is.False, "the check box");
            Assert.That(tree.IsEnabled(tree.WidgetOf("testpack.screens:name")), Is.False, "the text field");
            Assert.That(tree.IsEnabled(tree.WidgetOf("testpack.screens:count")), Is.False, "the number field");
            Assert.That(
                tree.IsEnabled(tree.WidgetOf("testpack.screens:load")),
                Is.True,
                "the button the file said nothing about, which is on");
        });
    }

    [Test]
    public void Click_AButtonTheFileTurnedOff_IsRefusedAsDisabled()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), new ViewModelTypes());
        var load = ScreenPacks.Written(screens, folder, EveryKindThatCanBeTurnedOff);
        Assert.That(load.Errors, Is.Empty, Faults(load));
        var tree = new WidgetTree();
        screens.Open(tree, new NamespacedId(Screen), new FixedAdvanceFontFace(), PixelSize);
        tree.LayOut(640, 480);

        Assert.That(
            tree.Click("testpack.screens:save", atMilliseconds: 1_000),
            Is.EqualTo(InputRefusal.Disabled));
    }

    /// <summary>
    /// A label is on whenever the screen shows it, so a file that turned one off asked for something the
    /// kind cannot do and hears about it where it wrote the field.
    /// </summary>
    [Test]
    public void Load_AKindThatIsAlwaysOnTurnedOff_ReportsThePackTheFileAndTheLine()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), new ViewModelTypes());

        var load = ScreenPacks.Written(screens, folder, """
            [
              { "type": "engine:screen", "id": "testpack.screens:main" },
              { "type": "engine:widget", "id": "testpack.screens:title",
                "screen": "testpack.screens:main", "kind": "engine:text", "text": "Saves",
                "turnedOff": { "truth": true } }
            ]
            """);

        Assert.Multiple(() =>
        {
            Assert.That(load.Errors, Has.Length.EqualTo(1), Faults(load));
            Assert.That(load.Errors[0].Kind, Is.EqualTo(ContentErrorKind.FieldTheWidgetKindHasNot));
            Assert.That(load.Errors[0].Message, Does.Contain(TurnedOffField).And.Contain("engine:text"));
            Assert.That(load.Errors[0].Where.Line, Is.EqualTo(5), "the line the field is on");
        });
    }

    private static string Faults(ContentLoad load) =>
        string.Join("; ", load.Errors.Select(fault => fault.Message));
}
