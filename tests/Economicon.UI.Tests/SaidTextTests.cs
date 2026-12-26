// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content.Tests;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// Widgets that name their text by ID: what a widget says in the language in use, what fills its
/// placeholders from a view model, which widgets a published value sends through the filling again, and what
/// a widget does with a wording wider than the box it was given.
/// </summary>
[TestFixture]
internal sealed class SaidTextTests
{
    // Every glyph of the test face advances exactly one pixel size, so a box of n units holds n characters.
    private const int PixelSize = 2;
    private const int BoxWidth = 40;
    private const int BoxHeight = 20;
    private const int ScreenHeight = 200;

    private static readonly NamespacedId Title = new("testpack.themes:title");
    private static readonly NamespacedId Place = new("testpack.themes:place");
    private static readonly NamespacedId Warmth = new("testpack.themes:warmth");
    private static readonly NamespacedId Mean = new("testpack.themes:mean");

    private TestFolder _folder = null!;
    private JsonLinesLog _log = null!;
    private TextLibrary _texts = null!;
    private WarmthView _view = null!;
    private BoundValues<WarmthView> _bound = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = TestFolder.Create();
        _log = TextPacks.Log();
        _texts = TextPacks.Library(_log);
        var load = TextPacks.Written(_texts, _folder, Wordings.Defs);
        Assert.That(load.Errors, Is.Empty, "the wordings a test writes load as a pack's own do");
        _view = new WarmthView();
        _bound = new BoundValues<WarmthView>(_view);
    }

    [TearDown]
    public void TearDown()
    {
        _log.Dispose();
        _folder.Dispose();
    }

    [Test]
    public void Says_AWidgetNamingATextByItsId_SaysTheWordingOfTheLanguageInUse()
    {
        var label = Label();

        _bound.Says(label, _texts, Title);

        Assert.That(label.Text, Is.EqualTo("Readings"));
    }

    [Test]
    public void Says_AWidgetNamingATextNoPackWords_SaysTheIdItself()
    {
        var label = Label();

        _bound.Says(label, _texts, new NamespacedId("testpack.themes:nothing-words-this"));

        Assert.That(label.Text, Is.EqualTo("testpack.themes:nothing-words-this"));
    }

    [Test]
    public void Says_AWordingWithAPlaceholderNothingFills_SaysItWithItsBraces()
    {
        var label = Label();

        _bound.Says(label, _texts, Place);

        Assert.That(label.Text, Is.EqualTo("At {Place}."));
    }

    [Test]
    public void Says_AWordingLongerThanTheBufferAWidgetIsFilledInto_CutsItAndCountsIt()
    {
        var label = Label();

        _bound.Says(label, _texts, new NamespacedId("testpack.themes:longer-than-the-buffer"));

        Assert.Multiple(() =>
        {
            Assert.That(label.Text, Has.Length.EqualTo(BoundValues<WarmthView>.CharactersPerSaidText));
            Assert.That(_texts.CutTexts, Is.EqualTo(1));
        });
    }

    [Test]
    public void Fills_APlaceholderNamingATextProperty_FillsItWithWhatThatPropertyHolds()
    {
        _view.Place = "Rimehold";
        var label = Label();
        _bound.Says(label, _texts, Place);

        _bound.Fills(label, "Place", _view.Text);

        Assert.That(label.Text, Is.EqualTo("At Rimehold."));
    }

    /// <summary>
    /// A screen whose reading is an ID - the action a key answers to is the one this engine has - shows what
    /// content calls that ID, so no ID of a pack's is written where a player reads it.
    /// </summary>
    [Test]
    public void FillsWithTheWordingOf_APropertyHoldingATextsId_FillsItWithWhatThePackWordsThatIdAs()
    {
        _view.Place = "testpack.themes:dig";
        var label = Label();
        _bound.Says(label, _texts, Place);

        _bound.FillsWithTheWordingOf(label, "Place", _view.Text);

        Assert.That(label.Text, Is.EqualTo("At Dig a hole."));
    }

    /// <summary>
    /// A mod binding a key to an action of its own and wording none of it is read as the ID itself, which is
    /// something a player can look up, rather than as a gap in the line.
    /// </summary>
    [Test]
    public void FillsWithTheWordingOf_APropertyHoldingAnIdNoPackWords_FillsItWithThatIdItself()
    {
        _view.Place = "amod.keys:dig";
        var label = Label();
        _bound.Says(label, _texts, Place);

        _bound.FillsWithTheWordingOf(label, "Place", _view.Text);

        Assert.That(label.Text, Is.EqualTo("At amod.keys:dig."));
    }

    /// <summary>
    /// A reading holding no ID at all - which is what a screen shows before anything is bound to a key - is
    /// written as it stands instead of being refused on the frame thread.
    /// </summary>
    [Test]
    public void FillsWithTheWordingOf_APropertyHoldingNoIdAtAll_FillsItWithWhatItHolds()
    {
        _view.Place = "";
        var label = Label();
        _bound.Says(label, _texts, Place);

        _bound.FillsWithTheWordingOf(label, "Place", _view.Text);

        Assert.That(label.Text, Is.EqualTo("At ."));
    }

    [Test]
    public void Refresh_AfterThePropertyNamedAnotherText_SaysTheWordingOfTheNewOne()
    {
        _view.Place = "testpack.themes:title";
        var label = Label();
        _bound.Says(label, _texts, Place);
        _bound.FillsWithTheWordingOf(label, "Place", _view.Text);

        _view.Place = "testpack.themes:dig";
        _bound.Refresh(tick: 1);

        Assert.That(label.Text, Is.EqualTo("At Dig a hole."));
    }

    [Test]
    public void Fills_APlaceholderNamingAWholeNumberProperty_FillsItWithThatNumber()
    {
        _view.Warmth = 7;
        var label = Label();
        _bound.Says(label, _texts, Warmth);

        _bound.Fills(label, "Warmth", _view.Whole);

        Assert.That(label.Text, Is.EqualTo("Warmth 7."));
    }

    [Test]
    public void Fills_APlaceholderNamingAFixedPointProperty_FillsItWithThatNumber()
    {
        _view.Mean = Fixed64.One / 4;
        var label = Label();
        _bound.Says(label, _texts, Mean);

        _bound.Fills(label, "average", _view.FixedPoint);

        Assert.That(label.Text, Is.EqualTo("Mean 0.25."));
    }

    [Test]
    public void Fills_APlaceholderNamingAPropertyOfAnotherKind_IsRefusedNamingTheViewModel()
    {
        var label = Label();
        _bound.Says(label, _texts, Place);

        var refused = Assert.Throws<ArgumentException>(() => _bound.Fills(label, "Place", _view.Whole));

        Assert.That(refused.Message, Does.Contain("WarmthView").And.Contains("Place"));
    }

    [Test]
    public void Fills_AWidgetThatNamesNoText_IsRefused()
    {
        var label = Label();

        var refused = Assert.Throws<ArgumentException>(() => _bound.Fills(label, "Place", _view.Text));

        Assert.That(refused.Message, Does.Contain("says no text"));
    }

    [Test]
    public void Refresh_AFrameInWhichNoFilledValueMoved_WritesIntoNoWidget()
    {
        _view.Place = "Rimehold";
        var label = Label();
        _bound.Says(label, _texts, Place);
        _bound.Fills(label, "Place", _view.Text);

        Assert.That(_bound.Refresh(tick: 0), Is.Zero);
    }

    // Acceptance of T8: a published value fills the texts that use it again and leaves the others alone.
    [Test]
    public void Refresh_OneOfTwoSaidTextsWhoseFilledValueMoved_WritesIntoThatWidgetAlone()
    {
        _view.Place = "Rimehold";
        var place = Label();
        var warmth = Label();
        _bound.Says(place, _texts, Place);
        _bound.Fills(place, "Place", _view.Text);
        _bound.Says(warmth, _texts, Warmth);
        _bound.Fills(warmth, "Warmth", _view.Whole);

        _view.Warmth = 7;

        Assert.Multiple(() =>
        {
            Assert.That(_bound.Refresh(tick: 0), Is.EqualTo(1));
            Assert.That(warmth.Text, Is.EqualTo("Warmth 7."), "the text the value that moved fills");
            Assert.That(place.Text, Is.EqualTo("At Rimehold."), "the text it does not fill");
        });
    }

    // The count above cannot see a frame that fills every text again, because a text filled to the same
    // characters is not written into; what proves the filling was skipped is that its values were not read.
    [Test]
    public void Refresh_AValueOneOfTwoSaidTextsFills_ReadsNothingForTheOtherText()
    {
        _view.Place = "Rimehold";
        var place = Label();
        var warmth = Label();
        var reads = 0;
        _bound.Says(place, _texts, Place);
        _bound.Fills(place, "Place", property =>
        {
            reads++;
            return _view.Text(property);
        });
        _bound.Says(warmth, _texts, Warmth);
        _bound.Fills(warmth, "Warmth", _view.Whole);
        reads = 0;

        _view.Warmth = 7;
        _bound.Refresh(tick: 0);

        Assert.That(reads, Is.Zero);
    }

    [Test]
    public void Refresh_AValueTwoSaidTextsFill_WritesIntoBothOfThem()
    {
        var one = Label();
        var two = Label();
        _bound.Says(one, _texts, Place);
        _bound.Fills(one, "Place", _view.Text);
        _bound.Says(two, _texts, Place);
        _bound.Fills(two, "Place", _view.Text);

        _view.Place = "Rimehold";

        Assert.That(_bound.Refresh(tick: 0), Is.EqualTo(2));
    }

    [Test]
    public void Reword_AfterTheLanguageInUseChanged_SaysTheNewLanguagesWording()
    {
        var label = Label();
        _bound.Says(label, _texts, Title);
        _texts.Choose(Wordings.LongLanguage);

        var reworded = _bound.Reword();

        Assert.Multiple(() =>
        {
            Assert.That(reworded, Is.EqualTo(1));
            Assert.That(label.Text, Is.EqualTo(Wordings.LongTitle));
        });
    }

    [Test]
    public void Reword_AfterTheLanguageInUseChanged_KeepsWhatFillsThePlaceholders()
    {
        _view.Place = "Rimehold";
        var label = Label();
        _bound.Says(label, _texts, Place);
        _bound.Fills(label, "Place", _view.Text);
        _texts.Choose(Wordings.LongLanguage);

        _bound.Reword();

        Assert.That(label.Text, Is.EqualTo(Wordings.LongPlace.Replace("{Place}", "Rimehold", StringComparison.Ordinal)));
    }

    /// <summary>
    /// Acceptance of T8: the widgets a screen holds, reread in a language whose wordings are far longer than
    /// the boxes they were given. Every box stays the size the layout gave it, every wording wraps inside the
    /// width of its box, and the long language takes more lines than the short one for the same widget.
    /// </summary>
    [Test]
    public void LayOut_EveryWidgetSayingItsTextInALongLanguage_KeepsItsBoxAndWrapsInsideIt()
    {
        var tree = new WidgetTree();
        var label = Label();
        var button = new ButtonWidget("", new FixedAdvanceFontFace(), PixelSize);
        var checkbox = new CheckboxWidget("", new FixedAdvanceFontFace(), PixelSize);
        var widgets = AScreenOf(tree, label, button, checkbox);
        _bound.Says(label, _texts, Title);
        _bound.Says(button.Label, _texts, Place);
        _bound.Says(checkbox.Label, _texts, Warmth);
        tree.LayOut(BoxWidth, ScreenHeight);
        var boxes = widgets.Select(tree.RectangleOf).ToArray();
        var lines = new[] { label.LaidOut.Lines, button.Label.LaidOut.Lines, checkbox.Label.LaidOut.Lines };

        _texts.Choose(Wordings.LongLanguage);
        _bound.Reword();
        tree.LayOut(BoxWidth, ScreenHeight);

        Assert.Multiple(() =>
        {
            Assert.That(widgets.Select(tree.RectangleOf), Is.EqualTo(boxes), "the boxes the widgets were given");
            Assert.That(label.LaidOut.Lines, Is.GreaterThan(lines[0]), "the label's lines");
            Assert.That(button.Label.LaidOut.Lines, Is.GreaterThan(lines[1]), "the button label's lines");
            Assert.That(checkbox.Label.LaidOut.Lines, Is.GreaterThan(lines[2]), "the check box label's lines");
            Assert.That(label.LaidOut.Width, Is.LessThanOrEqualTo(BoxWidth), "the label's width");
            Assert.That(
                button.Label.LaidOut.Width,
                Is.LessThanOrEqualTo(tree.ContentBoxOf(widgets[1]).Width),
                "the button label's width");
        });
    }

    private static int[] AScreenOf(
        WidgetTree tree, TextWidget label, ButtonWidget button, CheckboxWidget checkbox) =>
        [
            tree.Add(WidgetTree.Root, tree.KindFor(WidgetTree.Text), Box, label),
            tree.Add(WidgetTree.Root, tree.KindFor(WidgetTree.Button), Box, button),
            tree.Add(WidgetTree.Root, tree.KindFor(WidgetTree.Checkbox), Box, checkbox),
        ];

    private static WidgetLayout Box => new() { Width = BoxWidth, Height = BoxHeight };

    private static TextWidget Label() => new("", new FixedAdvanceFontFace(), PixelSize);
}
