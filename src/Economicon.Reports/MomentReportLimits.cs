// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Reports;

/// <summary>
/// What a run will spend on moment reports: how many requests it collects at once, how many pictures it
/// keeps capture storage for, how much of its own log it holds in memory for one to copy, and how long a
/// request waits for the evidence it asked for. A game sets these where it sets the rest of its host
/// configuration, and the defaults below are what a game that sets none runs with (goal.md,
/// <i>Moddability</i>).
/// </summary>
public sealed record MomentReportLimits
{
    /// <summary>A quarter of a megabyte of log, and the lines that fit in it, as a report's own share.</summary>
    private const int AQuarterOfAMegabyte = 256 * 1024;

    private readonly int _outstanding = 1;
    private readonly TimeSpan _evidenceWait = TimeSpan.FromSeconds(10);

    /// <summary>
    /// How many requests may be collecting at once; a press beyond it is refused and the frame goes on. One
    /// by default: a player presses the key for the moment in front of him, and a second press while the
    /// first is still collecting would report the same moment again. Every outstanding request holds its own
    /// copy of the world until its save is written, so this is also what bounds the memory a run's reports
    /// can hold.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// It is not positive, which would refuse every press ever made.
    /// </exception>
    public int Outstanding
    {
        get => _outstanding;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            _outstanding = value;
        }
    }

    /// <summary>
    /// How many pictures the host keeps capture storage for. A slot owns the buffer its picture is
    /// downloaded through - a window's worth of pixels, some 14 MiB at 2560x1440 - so one slot is what a run
    /// that takes one picture at a time pays for, and a capture asked for when every slot is busy is refused
    /// without a frame waiting (<c>Economicon.Render.FrameCaptures</c>).
    /// </summary>
    public int PicturesHeldAtOnce { get; init; } = 1;

    /// <summary>
    /// How many bytes of the run's own log are kept in memory for a report to copy. A quarter of a megabyte
    /// holds the last few thousand lines of an ordinary run, which is what explains a moment, and is the
    /// share a report was sized at among the folders a reports folder keeps
    /// (<see cref="ReportsInTheFolder.HowManyAreKept"/>).
    /// </summary>
    public int RecentLogBytes { get; init; } = AQuarterOfAMegabyte;

    /// <summary>
    /// How many whole lines that memory holds at most, however short they are. Both bounds are taken when
    /// the ring is made and neither grows, so a run that logs more only drops its oldest lines
    /// (<see cref="RecentLines"/>).
    /// </summary>
    public int RecentLogLines { get; init; } = 2_048;

    /// <summary>
    /// How long a request waits for the picture, the copy of the world and the hold on the log ring
    /// together. Ten seconds is far past a capture's own one-second bound and a simulation's next boundary;
    /// past it the request is given up as failed rather than holding the report thread for a stage that has
    /// stopped answering.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// It is not positive, which would fail every request before a stage could answer.
    /// </exception>
    public TimeSpan EvidenceWait
    {
        get => _evidenceWait;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(value, TimeSpan.Zero);
            _evidenceWait = value;
        }
    }

    /// <summary>
    /// The ring the run's log appends to and a report copies, sized by <see cref="RecentLogBytes"/> and
    /// <see cref="RecentLogLines"/>. Made once, where the run's log is made, and handed to both that log and
    /// <see cref="MomentRequests"/>, so the bound is set in one place.
    /// </summary>
    public RecentLines NewRecentLog() => new(RecentLogBytes, RecentLogLines);
}
