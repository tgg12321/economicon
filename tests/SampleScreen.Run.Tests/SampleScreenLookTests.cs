// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Render;
using Economicon.UI;
using NUnit.Framework;

namespace SampleScreen.Run.Tests;

/// <summary>
/// The look the screen is drawn in is its pack's, not its program's (goal.md, <i>Moddability</i>): the pack
/// declares a theme and a style per widget kind, the run resolves it and every widget of the screen reads
/// its colours from it. The values the pack wrote are the engine's own neutral look, so the screen looks
/// exactly as it did before the theme existed and the committed reference pictures still hold; a colour
/// changed here without new references would be a red comparison on all three systems, so each is held to
/// <see cref="NeutralLook"/> by name.
/// </summary>
public sealed class SampleScreenLookTests
{
    private OpenedScreen _screen = null!;

    [SetUp]
    public void SetUp() =>
        _screen = new OpenedScreen(() => Assert.Fail("The screen ordered a step from a test that wired none."));

    [TearDown]
    public void TearDown() => _screen.Dispose();

    [Test]
    public void Open_TheSampleScreen_IsDrawnInTheThemeItsPackDeclares()
    {
        Assert.That(_screen.View.Tree.Theme, Is.Not.SameAs(ResolvedTheme.Nothing));
    }

    [TestCase("samplescreen:step", "Surface", 58, 58, 58)]
    [TestCase("samplescreen:step", "Foreground", 222, 222, 222)]
    [TestCase("samplescreen:heading", "Foreground", 222, 222, 222)]
    [TestCase("samplescreen:lines", "Background", 26, 26, 26)]
    [TestCase("samplescreen:lines", "Surface", 32, 32, 32)]
    [TestCase("samplescreen:entries", "Background", 32, 32, 32)]
    [TestCase("samplescreen:entries", "Surface", 58, 58, 58)]
    [TestCase("samplescreen:sheets", "Surface", 44, 44, 44)]
    [TestCase("samplescreen:sheets", "Accent", 58, 58, 58)]
    [TestCase("samplescreen:spread", "Grid", 70, 70, 70)]
    [TestCase("samplescreen:note", "Background", 26, 26, 26)]
    public void Open_AWidgetOfTheSampleScreen_ReadsThatFieldFromThePacksStyleForItsKind(
        string widget, string field, byte red, byte green, byte blue)
    {
        ref readonly var style = ref _screen.View.Tree.StyleOf(_screen.View.Tree.WidgetOf(widget));

        Assert.That(FieldOf(style, field), Is.EqualTo(new Rgba(red, green, blue, 255)));
    }

    // The one field of a resolved style this test is about, by the name the style reads it under. A switch
    // and not reflection: the fields are the engine's own and a name that is not one of them is a mistake in
    // the test case.
    private static Rgba? FieldOf(in ResolvedStyle style, string field) => field switch
    {
        "Background" => style.Background,
        "Surface" => style.Surface,
        "Foreground" => style.Foreground,
        "Accent" => style.Accent,
        "Grid" => style.Grid,
        _ => throw new ArgumentOutOfRangeException(nameof(field), field, "No style field of that name."),
    };
}
