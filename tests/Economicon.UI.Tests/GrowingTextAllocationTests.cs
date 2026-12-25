// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// A counter on a screen gains a digit in the middle of play, so a text growing by a character may not take
/// memory each time it does: what the widget keeps for it doubles instead, and is there for the next one.
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
internal sealed class GrowingTextAllocationTests
{
    private const string Digits = "1234567890123456789012345678901234567890";
    private const int FirstLength = 16;
    private const int LengthsWarmedUp = 1;
    private const int LengthsMeasured = 15;

    [Test]
    public void LayOut_OfATextFilledInOnceAndThenGainingADigit_AllocatesNothing()
    {
        var text = new TextWidget(string.Empty, new FixedAdvanceFontFace(), pixelSize: 6);
        text.Say("Coins: 9");
        text.LayOut(wrapWidth: 1_000);
        text.Say("Coins: 8");
        text.LayOut(wrapWidth: 1_000);

        var bytes = Allocation.Measure(
            warmUpRuns: 0,
            measuredRuns: 1,
            _ =>
            {
                text.Say("Coins: 10");
                text.LayOut(wrapWidth: 1_000);
            });

        Assert.That(bytes, Is.Zero);
    }

    [Test]
    public void LayOut_OfATextGainingACharacterEachFrame_AllocatesNothingWhileItsBufferHasRoom()
    {
        var text = new TextWidget(Digits[..FirstLength], new FixedAdvanceFontFace(), pixelSize: 6);
        text.LayOut(wrapWidth: 1_000);

        var bytes = Allocation.Measure(
            LengthsWarmedUp,
            LengthsMeasured,
            run =>
            {
                text.Say(Digits.AsSpan(0, FirstLength + 1 + run));
                text.LayOut(wrapWidth: 1_000);
            });

        Assert.Multiple(() =>
        {
            Assert.That(bytes, Is.Zero);
            Assert.That(
                text.LaidOut.GlyphCount,
                Is.EqualTo(FirstLength + LengthsWarmedUp + LengthsMeasured),
                "the text did not grow as far as it was to be measured");
        });
    }
}
