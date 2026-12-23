// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What reading a text costs on a frame (goal work/m5-themes-text, <i>Performance</i>): a frame fills the
/// text of every widget it draws, so neither the lookup by ID nor the filling may touch the heap.
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
internal sealed class TextAllocationTests
{
    private const int WarmUpReads = 20;
    private const int MeasuredReads = 10_000;

    private readonly char[] _into = new char[64];
    private readonly TextValue[] _values = [new("name", "a value")];

    private JsonLinesLog _log = null!;
    private TextLibrary _texts = null!;

    [SetUp]
    public void SetUp()
    {
        _log = TextPacks.Log();
        _texts = TextPacks.Library(_log);
        var load = TextPacks.Loaded(_texts, TextPacks.CommittedPack);
        Assert.That(load.Errors, Is.Empty);
    }

    [TearDown]
    public void TearDown() => _log.Dispose();

    [Test]
    public void NumberOf_AskedForEveryTextOfAScreen_AllocatesNothing()
    {
        // Read once: a namespaced ID is built from text, which no caller does per frame either.
        var id = new NamespacedId("testpack.themes:with-a-name");
        var number = -1;

        var allocated = Allocation.Measure(WarmUpReads, MeasuredReads, _ => number = _texts.NumberOf(id));

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(number, Is.Not.Negative, "a text the packs do word");
        });
    }

    [Test]
    public void NumberOf_ATextNoPackWords_AllocatesNothingAfterTheFirstAsk()
    {
        var id = new NamespacedId("testpack.themes:nothing-words-this");
        var number = 0;

        var allocated = Allocation.Measure(WarmUpReads, MeasuredReads, _ => number = _texts.NumberOf(id));

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(number, Is.Negative, "the number a text with no wording anywhere is read by");
        });
    }

    [Test]
    public void Fill_FilledOverAndOver_AllocatesNothing()
    {
        var number = _texts.NumberOf(new NamespacedId("testpack.themes:with-a-name"));
        var written = 0;

        var allocated = Allocation.Measure(
            WarmUpReads, MeasuredReads, _ => written = _texts.Fill(number, _into, _values));

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(written, Is.EqualTo("Test text for a value.".Length));
        });
    }

    [Test]
    public void Fill_ANumberFilledOverAndOver_AllocatesNothing()
    {
        var number = _texts.NumberOf(new NamespacedId("testpack.themes:with-a-name"));
        var price = Fixed64.One / 3;
        var written = 0;

        var allocated = Allocation.Measure(
            WarmUpReads,
            MeasuredReads,
            _ => written = _texts.Fill(number, _into, TextValue.Of("name", price)));

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(written, Is.EqualTo("Test text for 0.3333333333.".Length));
        });
    }

    [Test]
    public void Fill_ATextWithNoWording_AllocatesNothingWhileItShowsItsId()
    {
        var number = _texts.NumberOf(new NamespacedId("testpack.themes:nothing-words-this"));
        var written = 0;

        var allocated = Allocation.Measure(WarmUpReads, MeasuredReads, _ => written = _texts.Fill(number, _into));

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(written, Is.EqualTo("testpack.themes:nothing-words-this".Length));
        });
    }
}
