// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Core;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Mercator.Host.Tests;

public class RecordingPlanTests
{
    private const long BytesUnencoded = 1280 * 720 * 3 / 2;

    [Test]
    public void MostThatMayFollow_WithPicturesTheEncoderHasNotReported_CountsThemUnencoded() =>
        Assert.That(
            PlanOf(1280, 720, 75).MostThatMayFollow(given: 6, reported: 0, written: 0),
            Is.GreaterThanOrEqualTo(6 * BytesUnencoded));

    [Test]
    public void MostThatMayFollow_WithOnlyTheHeldPictureLeft_GoesByTheSizeOfThoseBefore() =>
        Assert.That(
            PlanOf(1280, 720, 75).MostThatMayFollow(given: 11, reported: 10, written: 1_000_000),
            Is.InRange(100_000, 400_000));

    [TestCase(1920, 1080, 100)]
    [TestCase(1920, 1080, 90)]
    [TestCase(64, 64, 75)]
    public void Open_AtTheBestQualityOrTheSmallestSize_FindsTheEncoderAnyOtherVideoGets(int width, int height, int quality)
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        var logger = log.CreateLogger("test");

        Assert.That(NameOfTheEncoder(PlanOf(width, height, quality)), Is.EqualTo(NameOfTheEncoder(PlanOf(1280, 720, 75))));

        string NameOfTheEncoder(RecordingPlan plan)
        {
            using var encoder = VideoEncoders.Open(plan, logger);
            encoder.Abandon();
            return encoder.Name;
        }
    }

    private static RecordingPlan PlanOf(int width, int height, int quality) => RecordingPlan.For(
        Path.Combine(Path.GetTempPath(), $"econ-plan-{Guid.NewGuid():N}.mp4"),
        new RecordingSettings { Quality = quality, Encoder = RecordingEncoder.Software }, (width, height), 0);
}
