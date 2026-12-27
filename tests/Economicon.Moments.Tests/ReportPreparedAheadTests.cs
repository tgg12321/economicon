// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Moments.Tests;

/// <summary>
/// What a press would otherwise make in its own frame, made over the frames before it instead: the thread a
/// picture is written on and the buffer a whole window of pixels comes back through. The first press of a run
/// used to make both where the player was watching, which is the hitch this goal removes
/// (work/moment-report-frame/goal.md, <c>Done when</c>).
/// </summary>
/// <remarks>
/// Judged by what a frame made and never by a clock: a count is the same on a quiet PC and on one the owner
/// is playing a game on, where a time is not (.claude/rules/performance.md).
/// </remarks>
public class ReportPreparedAheadTests
{
    // Many more than the pieces there are to make, so the preparation is finished well before the press and
    // the count the press is judged by is about the press and not about frames it ran out of.
    private const int FramesBeforeThePress = 16;

    private string _reports = string.Empty;

    [SetUp]
    public void MakeAReportsFolder() =>
        _reports = Directory.CreateTempSubdirectory("economicon-moment-prepared-").FullName;

    [TearDown]
    public void RemoveTheReportsFolder() => Directory.Delete(_reports, recursive: true);

    /// <summary>
    /// A press that follows those frames makes nothing for the first time: everything its picture needs is
    /// already there. A preparation taken out of the frame step fails this - the press makes the capture's
    /// thread and its download buffer itself - which is the whole point of counting the pieces rather than
    /// timing the frame.
    /// </summary>
    [Test]
    public void AskForAReport_AfterTheFramesBeforeIt_MakesNoPieceOfItsOwnWorkForTheFirstTime()
    {
        using var game = new GameThatReportsAMoment(_reports);
        game.Frames(FramesBeforeThePress);
        var prepared = game.Reporting.OneTimePiecesMade;

        game.Press(game.TheReportKey);
        var madeByThePress = game.Reporting.OneTimePiecesMade - prepared;

        Assert.Multiple(() =>
        {
            Assert.That(prepared, Is.EqualTo(2), "the picture's thread and its download buffer");
            Assert.That(madeByThePress, Is.Zero, "pieces the press frame made for the first time");
            Assert.That(game.Reporting.Collecting, Is.Not.Null, "the press began a report");
        });

        // Given up rather than submitted: this test is about the press frame, and a request left open
        // would have the fixture delete the folder it is still being collected into.
        game.Reporting.Cancel();
        game.FramesUntilTheReportEnds();
    }

    /// <summary>
    /// A piece a frame, not all of them in one: the frame step makes at most one, so no frame of the
    /// preparation costs what the press used to. The harness draws one frame as it is built, so that frame
    /// made the first piece and the next frame makes the second.
    /// </summary>
    [Test]
    public void WhatTheReportTook_OverTheFramesBeforeAPress_MakesOnePieceAFrame()
    {
        using var game = new GameThatReportsAMoment(_reports);
        var afterTheFrameItWasBuiltWith = game.Reporting.OneTimePiecesMade;

        game.Frame();
        var afterOneMore = game.Reporting.OneTimePiecesMade;
        game.Frame();

        Assert.Multiple(() =>
        {
            Assert.That(afterTheFrameItWasBuiltWith, Is.EqualTo(1), "the first frame made one piece");
            Assert.That(afterOneMore, Is.EqualTo(2), "and the next frame the other");
            Assert.That(game.Reporting.OneTimePiecesMade, Is.EqualTo(2), "with nothing left to make");
        });
    }
}
