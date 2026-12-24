// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What reading a resolved style costs on a frame (goal work/m5-themes-text, *Performance*): a frame reads
/// the style of every widget it draws, so neither the read nor the lookup that precedes a theme change may
/// touch the heap.
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
internal sealed class ThemeResolveAllocationTests
{
    private const int WarmUpReads = 20;
    private const int MeasuredReads = 10_000;

    private ResolvedTheme _theme = null!;

    [SetUp]
    public void SetUp()
    {
        var themes = new ThemeLibrary();
        var load = ThemePacks.Loaded(themes, ThemePacks.CommittedPack);
        Assert.That(load.Errors, Is.Empty);
        _theme = themes.Resolve(new NamespacedId("testpack.themes:dark"));
    }

    [Test]
    public void Style_ReadOverAndOver_AllocatesNothing()
    {
        var header = _theme.StyleOf(WidgetTree.Table, "header");
        var read = 0;

        var allocated = Allocation.Measure(
            WarmUpReads, MeasuredReads, _ => read = _theme.Style(header).FontSize ?? 0);

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(read, Is.EqualTo(16), "the style the measured reads returned");
        });
    }

    [Test]
    public void StyleOf_AskedForEveryWidgetOfAScreen_AllocatesNothing()
    {
        // Read once: WidgetTree.Table builds its ID from text, which no caller does per frame either.
        var table = WidgetTree.Table;
        var found = ResolvedTheme.NothingStyled;

        var allocated = Allocation.Measure(
            WarmUpReads, MeasuredReads, _ => found = _theme.StyleOf(table, "header"));

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(found, Is.Not.EqualTo(ResolvedTheme.NothingStyled), "a style the theme does hold");
        });
    }
}
