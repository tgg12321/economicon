// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The press-to-response correlation a host benchmark pass keeps: frames are pipelined, so a press is
/// answered some frames later and only the submission that carried it may claim the answer.
/// </summary>
public class PressResponsesTests
{
    [Test]
    public void Answered_WithASubmissionOtherThanTheOutstandingOne_Faults()
    {
        var responses = new PressResponses();
        responses.Pressed(41, measured: true);

        Assert.That(
            () => responses.Answered(42, TimeSpan.FromMilliseconds(3)),
            Throws.InvalidOperationException.With.Message.EqualTo(
                "A response latency was attributed to another submission."));
    }

    [Test]
    public void Pressed_WhileTheFrameBeforeIsStillUnanswered_Faults()
    {
        var responses = new PressResponses();
        responses.Pressed(41, measured: true);

        Assert.That(
            () => responses.Pressed(57, measured: true),
            Throws.InvalidOperationException.With.Message.EqualTo(
                "A response was still unattributed when the next arrived."));
    }

    [Test]
    public void Answered_AfterEveryMeasuredPress_CountsOneResponsePerPressAndKeepsTheLongest()
    {
        var responses = new PressResponses();
        responses.Pressed(10, measured: false);
        responses.Answered(10, TimeSpan.FromMilliseconds(9));
        responses.Pressed(26, measured: true);
        responses.Answered(26, TimeSpan.FromMilliseconds(4));
        responses.Pressed(42, measured: true);
        responses.Answered(42, TimeSpan.FromMilliseconds(6));
        responses.Pressed(58, measured: true);
        responses.Answered(58, TimeSpan.FromMilliseconds(5));

        Assert.Multiple(() =>
        {
            // The warm-up press is answered and not counted; every measured press is counted, and the
            // warm-up's longer latency never reaches the measured maximum.
            Assert.That(responses.Presses, Is.EqualTo(3));
            Assert.That(responses.Responses, Is.EqualTo(3));
            Assert.That(responses.Maximum, Is.EqualTo(TimeSpan.FromMilliseconds(6)));
            Assert.That(responses.MaximumFrame, Is.EqualTo(42));
            Assert.That(responses.IsWaiting, Is.False);
        });
    }
}
