// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

public class FieldRampTests
{
    // The middle stop of the nine, which the halfway value lands on.
    private static readonly FieldColour Middle = new(33, 145, 140);

    [Test]
    public void Stops_AreTheNineStopsOfTheDecisionRecord() =>
        Assert.That(
            FieldRamp.Stops.ToArray(),
            Is.EqualTo(new FieldColour[]
            {
                new(68, 1, 84),
                new(71, 45, 123),
                new(59, 82, 139),
                new(44, 114, 142),
                new(33, 145, 140),
                new(40, 174, 128),
                new(94, 201, 98),
                new(173, 220, 48),
                new(253, 231, 37),
            }));

    [Test]
    public void ColourOf_TheMinimum_IsTheFirstStop() =>
        Assert.That(FieldRamp.ColourOf(-7, -7, 93), Is.EqualTo(FieldRamp.Stops[0]));

    [Test]
    public void ColourOf_TheMaximum_IsTheLastStop() =>
        Assert.That(FieldRamp.ColourOf(93, -7, 93), Is.EqualTo(FieldRamp.Stops[^1]));

    [Test]
    public void ColourOf_EveryValueEqual_IsTheFirstStop() =>
        Assert.That(FieldRamp.ColourOf(42, 42, 42), Is.EqualTo(FieldRamp.Stops[0]));

    [Test]
    public void ColourOf_EveryValueEqualAtTheEndsOfTheLongRange_IsTheFirstStop()
    {
        Assert.That(FieldRamp.ColourOf(long.MinValue, long.MinValue, long.MinValue), Is.EqualTo(FieldRamp.Stops[0]));
        Assert.That(FieldRamp.ColourOf(long.MaxValue, long.MaxValue, long.MaxValue), Is.EqualTo(FieldRamp.Stops[0]));
    }

    [TestCase(0, TestName = "ColourOf_TheLowestOfNineValues_IsTheFirstStop")]
    [TestCase(1, TestName = "ColourOf_TheSecondOfNineValues_IsTheSecondStop")]
    [TestCase(2, TestName = "ColourOf_TheThirdOfNineValues_IsTheThirdStop")]
    [TestCase(3, TestName = "ColourOf_TheFourthOfNineValues_IsTheFourthStop")]
    [TestCase(4, TestName = "ColourOf_TheFifthOfNineValues_IsTheMiddleStop")]
    [TestCase(5, TestName = "ColourOf_TheSixthOfNineValues_IsTheSixthStop")]
    [TestCase(6, TestName = "ColourOf_TheSeventhOfNineValues_IsTheSeventhStop")]
    [TestCase(7, TestName = "ColourOf_TheEighthOfNineValues_IsTheEighthStop")]
    [TestCase(8, TestName = "ColourOf_TheHighestOfNineValues_IsTheLastStop")]
    public void ColourOf_AValueOnAStopOfANineValueRange_IsThatStop(int value) =>
        // Over 0..8 each value falls on a stop exactly, so this pins all nine and the ends of every segment.
        Assert.That(FieldRamp.ColourOf(value, 0, 8), Is.EqualTo(FieldRamp.Stops[value]));

    [TestCase(long.MinValue, long.MaxValue, -1L, TestName = "ColourOf_HalfwayOverTheWholeLongRange_IsTheMiddleStop")]
    [TestCase(0L, 8L, 4L, TestName = "ColourOf_HalfwayOverNineValues_IsTheMiddleStop")]
    [TestCase(0L, 2L, 1L, TestName = "ColourOf_HalfwayOverThreeValues_IsTheMiddleStop")]
    [TestCase(0L, 1000L, 500L, TestName = "ColourOf_HalfwayOverAThousand_IsTheMiddleStop")]
    [TestCase(0L, long.MaxValue, 4611686018427387903L, TestName = "ColourOf_HalfwayOverThePositiveLongs_IsTheMiddleStop")]
    [TestCase(long.MinValue, 0L, -4611686018427387904L, TestName = "ColourOf_HalfwayOverTheNegativeLongs_IsTheMiddleStop")]
    public void ColourOf_TheValueHalfwayBetweenTheEnds_IsTheMiddleStop(long minimum, long maximum, long halfway) =>
        Assert.That(FieldRamp.ColourOf(halfway, minimum, maximum), Is.EqualTo(Middle));

    [Test]
    public void ColourOf_HalfwayOverASmallOddSpan_IsWithinOneStepOfTheMiddleStop() =>
        // A span of 201 has no midpoint value: 0 is half a step below it (decision record, T1).
        Assert.That(FieldRamp.ColourOf(0, -100, 101), Is.EqualTo(new FieldColour(33, 144, 140)));

    [TestCase(long.MinValue, 0, TestName = "ColourOf_TheLowestLong_IsTheFirstStop")]
    [TestCase(-1L, 4, TestName = "ColourOf_MinusOneOverTheWholeLongRange_IsTheMiddleStop")]
    [TestCase(0L, 4, TestName = "ColourOf_ZeroOverTheWholeLongRange_IsTheMiddleStop")]
    [TestCase(long.MaxValue, 8, TestName = "ColourOf_TheHighestLong_IsTheLastStop")]
    public void ColourOf_AValueOverTheWholeLongRange_DoesNotOverflow(long value, int stop) =>
        Assert.That(FieldRamp.ColourOf(value, long.MinValue, long.MaxValue), Is.EqualTo(FieldRamp.Stops[stop]));

    [Test]
    public void ColourOf_AValuePartWayAlongASegment_MixesItsTwoStops() =>
        // Over 0..16 the value 1 lands halfway along the first segment: each channel is the weighted average
        // of stops 0 and 1 with weights 127 and 128 of 255, rounded half up.
        Assert.That(FieldRamp.ColourOf(1, 0, 16), Is.EqualTo(new FieldColour(70, 23, 104)));

    [Test]
    public void ColourOf_AValueBelowTheMinimum_IsTheFirstStop() =>
        Assert.That(FieldRamp.ColourOf(-5, 0, 8), Is.EqualTo(FieldRamp.Stops[0]));

    [Test]
    public void ColourOf_AValueAboveTheMaximum_IsTheLastStop() =>
        Assert.That(FieldRamp.ColourOf(9, 0, 8), Is.EqualTo(FieldRamp.Stops[^1]));

    [Test]
    public void OffScale_IsBrighterInEveryChannelThanEveryColourTheRampCanGive()
    {
        // A mix of two stops is never brighter in a channel than the brighter of the two, so the nine stops
        // bound every colour the ramp gives. A cell the ramp has no place for must be outside that bound in
        // every channel, or it reads as part of the scale in greyscale and to a colour-blind reader.
        var stops = FieldRamp.Stops.ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(FieldRamp.OffScale.Red, Is.GreaterThan(stops.Max(stop => stop.Red)));
            Assert.That(FieldRamp.OffScale.Green, Is.GreaterThan(stops.Max(stop => stop.Green)));
            Assert.That(FieldRamp.OffScale.Blue, Is.GreaterThan(stops.Max(stop => stop.Blue)));
        });
    }

    [Test]
    public void DescriptionOf_AField_NamesTheRampAndItsStopsAndLeavesTheRangeToTheDrawer()
    {
        var description = FieldRamp.DescriptionOf(width: 3, height: 2, FieldElementType.Binary64);

        Assert.Multiple(() =>
        {
            Assert.That(description.Width, Is.EqualTo(3));
            Assert.That(description.Height, Is.EqualTo(2));
            Assert.That(description.ElementType, Is.EqualTo(FieldElementType.Binary64));
            Assert.That(description.Mapping, Is.EqualTo(FieldRamp.Name));
            Assert.That(description.Stops.ToArray(), Is.EqualTo(FieldRamp.Stops.ToArray()));
            Assert.That(description.Minimum, Is.Zero);
            Assert.That(description.Maximum, Is.Zero);
            Assert.That(description.MinimumText, Is.Null);
            Assert.That(description.MaximumText, Is.Null);
        });
    }

    [Test]
    public void ColourOf_AMaximumBelowTheMinimum_ThrowsNamingBothEnds() =>
        Assert.That(
            () => FieldRamp.ColourOf(0, 8, 0),
            Throws.InstanceOf<ArgumentOutOfRangeException>().With.Message
                .Contains("maximum 0 is below the minimum 8"));
}
