// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Render;
using Economicon.UI;
using Economicon.UI.Tests;
using NUnit.Framework;

namespace TestMod.Presentation.Tests;

/// <summary>
/// The widget kind the stand-in presentation mod registers of its own (goal.md *Moddability*): a bar that
/// fills with one floor cell's warmth and writes the number beside it. The mod reaches the tree, the
/// registry, the text layout and the draw list through the engine's public API alone, so the quads and glyph
/// runs here are a mod's own, written by the mod's own code. Its pixels come with the ledger's screen; this
/// fixture needs no window at all.
/// </summary>
[TestFixture]
public class WarmthBarTests
{
    private const int ScreenWidth = 100;
    private const int ScreenHeight = 40;
    private const int PixelSize = 2;

    /// <summary>The warmth the bar is full at, which the mod hands the bar rather than the widget holding it.</summary>
    private const long Warmest = 10;

    /// <summary>A warmth under the bar's highest, three tenths of it, so the fill is a share and not all of it.</summary>
    private const long SomeWarmth = 3;

    private WidgetTree _tree = null!;
    private UiDrawList _list = null!;
    private WarmthBar _bar = null!;
    private int _widget;

    [SetUp]
    public void SetUp()
    {
        _tree = new WidgetTree(WarmthBarType.RegisteredBesideTheEngineKinds());
        _bar = new WarmthBar(new FixedAdvanceFontFace(), PixelSize, Warmest) { Warmth = SomeWarmth };
        _widget = _tree.Add(
            WidgetTree.Root, _tree.KindFor(WarmthBarType.Kind), new WidgetLayout { Grow = 1 }, _bar);
        _list = new UiDrawList(new DrawQuad[8], new DrawGlyphRun[8], new LaidOutGlyph[64]);
    }

    [Test]
    public void KindFor_TheModsOwnKind_AnswersItBesideTheEnginesOwnKinds()
    {
        var table = _tree.KindFor(WidgetTree.Table);
        var bar = _tree.KindFor(WarmthBarType.Kind);

        Assert.Multiple(() =>
        {
            Assert.That(bar, Is.Not.EqualTo(table));
            Assert.That(_tree.IdOfKind(bar), Is.EqualTo(WarmthBarType.Kind));
            Assert.That(_tree.KindOf(_widget), Is.EqualTo(bar));
        });
    }

    [Test]
    public void Take_TheModsOwnWidget_ReportsTheStateFieldsTheModDeclaredForIt()
    {
        _tree.LayOut(ScreenWidth, ScreenHeight);
        var copy = new ScreenCopy();
        copy.Take(_tree, frame: 1);

        Assert.Multiple(() =>
        {
            Assert.That(copy.KindOf(_widget).ToString(), Is.EqualTo(WarmthBarType.Kind.ToString()));
            Assert.That(copy.FieldCountOf(_widget), Is.EqualTo(2));
            Assert.That(copy.FieldOf(_widget, 0).Name.ToString(), Is.EqualTo("warmth"));
            Assert.That(copy.FieldOf(_widget, 0).Whole, Is.EqualTo(SomeWarmth));
            Assert.That(copy.FieldOf(_widget, 1).Name.ToString(), Is.EqualTo("warmest"));
            Assert.That(copy.FieldOf(_widget, 1).Whole, Is.EqualTo(Warmest));
        });
    }

    [Test]
    public void Take_TheModsOwnWidgetAfterItWasWarmed_ReportsTheWarmthItHoldsNow()
    {
        _tree.LayOut(ScreenWidth, ScreenHeight);
        var copy = new ScreenCopy();
        _bar.Warmth = Warmest;
        copy.Take(_tree, frame: 2);

        Assert.That(copy.FieldOf(_widget, 0).Whole, Is.EqualTo(Warmest));
    }

    [Test]
    public void WriteDrawList_ABarPartlyWarm_PaintsItsTrackAndAFillAsWideAsItsShareOfIt()
    {
        Draw();

        var box = _tree.RectangleOf(_widget);
        Assert.Multiple(() =>
        {
            Assert.That(_list.Quads.Length, Is.EqualTo(2));
            Assert.That(_list.Quads[0].Rectangle, Is.EqualTo(box));
            Assert.That(_list.Quads[0].Tint, Is.EqualTo(WarmthBar.Track));
            Assert.That(
                _list.Quads[1].Rectangle,
                Is.EqualTo(new LaidOutRect(box.X, box.Y, (int)(box.Width * SomeWarmth / Warmest), box.Height)));
            Assert.That(_list.Quads[1].Tint, Is.EqualTo(WarmthBar.Fill));
        });
    }

    [Test]
    public void WriteDrawList_ABarAThemeStylesByItsTypeId_PaintsItInThatStylesColours()
    {
        _tree.Restyle(Themes.Resolved(Themes.Style(
            WarmthBarType.Kind,
            """
            "surface": "#010101",
            "accent": "#020202",
            "foreground": "#030303"
            """)));
        Draw();

        Assert.Multiple(() =>
        {
            Assert.That(_list.Quads[0].Tint, Is.EqualTo(new Rgba(1, 1, 1, 255)), "the track");
            Assert.That(_list.Quads[1].Tint, Is.EqualTo(new Rgba(2, 2, 2, 255)), "the fill");
            Assert.That(_list.GlyphRuns[0].Tint, Is.EqualTo(new Rgba(3, 3, 3, 255)), "the number");
        });
    }

    [Test]
    public void Restyle_InAnotherFace_LaysTheModsOwnBarAndSlipOutInIt()
    {
        var slip = new OrderSlip(new FixedAdvanceFontFace(), PixelSize, mostCharacters: 8);
        slip.Editable.Show("wool");
        _tree.Add(WidgetTree.Root, _tree.KindFor(OrderSlipType.Kind), new WidgetLayout { Grow = 1 }, slip);
        Draw();
        var drawnBefore = _list.Glyphs.ToArray();
        var face = TrueTypeFonts.Read(TestFonts.Syncopate());

        _tree.Restyle(ResolvedTheme.Nothing, face);
        Draw();

        var expected = new LaidOutGlyph[5];
        _ = TextLayout.Of("3", face, PixelSize, ScreenWidth, expected);
        _ = TextLayout.Of("wool", face, PixelSize, ScreenWidth, expected.AsSpan(1));
        Assert.Multiple(() =>
        {
            Assert.That(_list.Glyphs.ToArray(), Is.EqualTo(expected));
            Assert.That(expected, Is.Not.EqualTo(drawnBefore), "the two fonts lay the text out differently");
        });
    }

    [Test]
    public void Begin_ASwitchOfTheLookOverTheModsOwnBarAndSlip_WarmsTheTextTheyShow()
    {
        using var scene = new SwitchScene(SwitchDefs.Themes, SwitchDefs.Texts, SwitchDefs.Fonts());
        var slip = new OrderSlip(new FixedAdvanceFontFace(), PixelSize, mostCharacters: 8);
        slip.Editable.Show("wool");
        _tree.Add(WidgetTree.Root, _tree.KindFor(OrderSlipType.Kind), new WidgetLayout { Grow = 1 }, slip);

        scene.Switching.Begin(
            scene.Content.Switching(new NamespacedId(SwitchScene.Plain), "en"), UiScale.One, _tree);
        scene.WaitForTheLoad();

        // The wording's three letters at the theme's own size and again at the mod's, where the bar adds
        // every character of a number and the slip its three letters.
        Assert.That(
            scene.Switching.GlyphsToWarm, Is.EqualTo(3 + 3 + ShownText.NumberCharacters.Length + 3));
    }

    [Test]
    public void WriteDrawList_ABarWithNoWarmthAtAll_PaintsItsTrackAlone()
    {
        _bar.Warmth = 0;

        Draw();

        Assert.That(_list.Quads.Length, Is.EqualTo(1), "a fill of no width is nothing to draw");
    }

    [Test]
    public void WriteDrawList_AWarmthOverTheBarsHighest_FillsItNoFurtherThanItsTrack()
    {
        _bar.Warmth = (3 * Warmest) + 1;

        Draw();

        Assert.That(_list.Quads[1].Rectangle, Is.EqualTo(_tree.RectangleOf(_widget)));
    }

    [Test]
    public void WriteDrawList_ABarsWarmth_WritesItsNumberAsAGlyphRunOfItsOwn()
    {
        Draw();

        var box = _tree.ContentBoxOf(_widget);
        Assert.Multiple(() =>
        {
            Assert.That(_list.GlyphRuns.Length, Is.EqualTo(1));
            Assert.That(_list.GlyphRuns[0].GlyphCount, Is.EqualTo(1), "a warmth of 3 is one digit");
            Assert.That(_list.GlyphRuns[0].PixelSize, Is.EqualTo(PixelSize));
            Assert.That(_list.GlyphRuns[0].X, Is.EqualTo(box.X));
            Assert.That(_list.GlyphRuns[0].Y, Is.EqualTo(box.Y));
        });
    }

    [Test]
    public void LayOut_AfterTheWarmthChanged_LaysItsNumberOutAgain()
    {
        _tree.LayOut(ScreenWidth, ScreenHeight);

        _bar.Warmth = 12;
        _tree.LayOut(ScreenWidth, ScreenHeight);

        Assert.That(_bar.LaidOut.GlyphCount, Is.EqualTo(2), "a warmth of 12 is two digits");
    }

    [Test]
    public void TakesPointer_ABarTheModRegistered_IsTrueSoTheModsKindAnswersForItself()
    {
        Assert.That(_tree.TakesPointer(_widget), Is.True);
    }

    [Test]
    public void WriteDrawList_ADrawListWithRoomForOneQuad_ThrowsNamingWhatTheBarNeeds()
    {
        _list = new UiDrawList(new DrawQuad[1], new DrawGlyphRun[8], new LaidOutGlyph[64]);

        Assert.That(
            Draw,
            Throws.InvalidOperationException.With.Message.Contains("needs 2 quads, 1 glyph run and 1 glyph"));
    }

    private void Draw()
    {
        _tree.LayOut(ScreenWidth, ScreenHeight);
        _list.StartFrame(_tree.RectangleOf(WidgetTree.Root));
        _tree.WriteDrawList(_list);
    }
    [Test]
    public void Click_TheModsOwnWidgetByItsId_WarmsItToTheMiddleOfItsTrack()
    {
        var bar = new WarmthBar(new FixedAdvanceFontFace(), PixelSize, Warmest);
        _tree.Add(
            WidgetTree.Root, _tree.KindFor(WarmthBarType.Kind), new WidgetLayout { Grow = 1 }, bar, id: "warmth");
        _tree.LayOut(ScreenWidth, ScreenHeight);

        // The click lands at the middle of the bar, which is the warmth the mod's own kind reads off the
        // pointer: a kind the engine knows nothing about is driven by ID through the same path as its own.
        Assert.Multiple(() =>
        {
            Assert.That(_tree.Click("warmth", 0), Is.EqualTo(InputRefusal.None));
            Assert.That(bar.Warmth, Is.EqualTo(Warmest / 2));
        });
    }

}
