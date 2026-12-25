// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The line a drawn scene says it was measured under (<see cref="DrawnUnder"/>): it goes into the committed
/// baseline file as part of an entry's identity, so it is the same text on every machine and in every
/// culture, and two shapes that differ in one fact read differently.
/// </summary>
public class DrawnUnderTests
{
    [TestCase("direct3d12", 2_560, 1_440, 2, ExpectedResult = "direct3d12, 2560x1440, 2 frames in flight")]
    [TestCase("vulkan", 1_280, 720, 1, ExpectedResult = "vulkan, 1280x720, 1 frame in flight")]
    [TestCase(null, 2_560, 1_440, 3, ExpectedResult = "no gpu, 2560x1440, 3 frames in flight")]
    public string Line_ASceneDrawnOnABackendAtASizeAndADepth_SaysAllThreeInOneLine(
        string? backend, int width, int height, int framesInFlight) =>
        DrawnUnder.Line(backend, width, height, framesInFlight);

    // Never through the running culture: a machine whose numbers group with a separator would write a shape
    // no other machine's run could match, and the file is committed and read by all of them.
    [Test]
    public void Line_InACultureThatGroupsItsNumbers_WritesThePlainDigits()
    {
        using var german = new WhileTheCultureIs(new CultureInfo("de-DE"));

        Assert.That(
            DrawnUnder.Line("direct3d12", 2_560, 1_440, 2),
            Is.EqualTo("direct3d12, 2560x1440, 2 frames in flight"));
    }
}
