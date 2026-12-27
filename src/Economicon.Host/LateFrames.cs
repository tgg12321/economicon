// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace Economicon.Host;

/// <summary>
/// Why the frames of a run went over a budget: the cause of the latest late frame, and how many frames each
/// cause took over the budget since the run started, so a late frame says why instead of leaving a reader to
/// guess (work/even-frames/goal.md, <i>A late frame says why</i>). A game arms it with
/// <see cref="GameHost.CountLateFramesOver"/>, and the frame report carries it, so a tool or an agent reads
/// the causes wherever it reads the frame.
/// </summary>
/// <remarks>
/// A frame costs this the one judgement <see cref="FrameNumbers.WhyItWasLate"/> makes over the numbers the
/// frame already read, and one increment where it was late: nothing here grows with the run and no frame
/// allocates, whether it was late or not. The counts are of the whole run, unlike the frame's own numbers
/// beside them, and the latest late frame stays named until another frame goes over - a reader asking
/// between two hitches is asking what the last one was, not what the newest frame was.
/// </remarks>
public sealed class LateFrames
{
    // One place per cause, indexed by the cause's own value, so counting a frame is one increment and no
    // frame searches. NotLate keeps the place its value asks for and is never counted into.
    private const int Causes = (int)LateFrameCause.NotExplained + 1;

    private readonly int[] _counts = new int[Causes];

    internal LateFrames(TimeSpan budget) => this.Budget = budget;

    /// <summary>What a frame has to stay inside not to be late, as the game that armed the counting set it.</summary>
    public TimeSpan Budget { get; }

    /// <summary>Frames of this run that went over the budget, whatever they were put down to.</summary>
    public int Total { get; private set; }

    /// <summary>
    /// What the latest late frame was put down to, <see cref="LateFrameCause.NotLate"/> until a frame goes
    /// over the budget. It stays as it is while later frames meet the budget.
    /// </summary>
    public LateFrameCause LatestCause { get; private set; }

    /// <summary>
    /// The submission the latest late frame became, null until a frame goes over the budget, so a reader
    /// tells a run with no late frame yet from one whose latest is frame zero.
    /// </summary>
    public long? LatestFrame { get; private set; }

    /// <summary>
    /// The view that took the longest of the latest late frame's drawing, null until a frame goes over the
    /// budget and null again for a late frame that drew no view. It is which view drew longest in that
    /// frame, not why the frame was late: only a frame put down to
    /// <see cref="LateFrameCause.TheEnginesOwnWork"/> is one the view it names is to blame for
    /// (docs/formats/late-frames.md).
    /// </summary>
    public SlowestView? LatestSlowestView { get; private set; }

    /// <summary>
    /// How many frames of this run <paramref name="cause"/> took over the budget. Always zero for
    /// <see cref="LateFrameCause.NotLate"/>, which is no cause of a late frame.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">There is no such cause.</exception>
    public int CountOf(LateFrameCause cause)
    {
        ArgumentOutOfRangeException.ThrowIfNegative((int)cause, nameof(cause));
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((int)cause, Causes, nameof(cause));

        return _counts[(int)cause];
    }

    /// <summary>
    /// The name this cause is written under wherever a run reports it, which is the one text
    /// <c>docs/formats/late-frames.md</c> defines for readers of the frame's JSON.
    /// </summary>
    internal static string NameOf(LateFrameCause cause) => cause switch
    {
        LateFrameCause.NotLate => "not-late",
        LateFrameCause.TheEnginesOwnWork => "the-engines-own-work",
        LateFrameCause.WaitingForTheScreen => "waiting-for-the-screen",
        LateFrameCause.ACollectionByTheRuntime => "a-collection-by-the-runtime",
        LateFrameCause.NoProcessorForTheThread => "no-processor-for-the-thread",
        LateFrameCause.NotExplained => "not-explained",
        _ => "unknown",
    };

    /// <summary>
    /// Takes the frame the host has just finished: a frame over the budget is counted under the cause its
    /// own numbers put it down to and becomes the latest late frame. Every frame is handed in, because only
    /// the judgement says which were late.
    /// </summary>
    /// <param name="frame">The submission the frame became.</param>
    /// <param name="numbers">Where that frame's wall clock went.</param>
    /// <param name="slowest">The view that took the longest of that frame's drawing, or null where none drew.</param>
    internal void FrameClosed(long frame, FrameNumbers numbers, SlowestView? slowest)
    {
        var cause = numbers.WhyItWasLate(this.Budget);
        if (cause == LateFrameCause.NotLate)
        {
            return;
        }

        _counts[(int)cause]++;
        this.Total++;
        this.LatestCause = cause;
        this.LatestFrame = frame;
        this.LatestSlowestView = slowest;
    }

    /// <summary>
    /// Writes the counting onto <paramref name="json"/>: the budget, the latest late frame with its cause,
    /// and how many frames each cause took over. Serialized outside the frame loop, as the frame report is.
    /// </summary>
    internal void WriteTo(Utf8JsonWriter json)
    {
        json.WriteStartObject();
        json.WriteNumber("budgetMilliseconds", this.Budget.TotalMilliseconds);
        json.WriteNumber("total", this.Total);
        json.WriteString("latestCause", NameOf(this.LatestCause));
        if (this.LatestFrame is { } frame)
        {
            json.WriteNumber("latestFrame", frame);
        }
        else
        {
            json.WriteNull("latestFrame");
        }

        SlowestView.WriteTo(json, "latestSlowestView", this.LatestSlowestView);

        // From the cause after NotLate: a frame that met the budget is no cause of a late one, and a count
        // for it would read as if some late frame had not been late.
        json.WriteStartObject("causes");
        for (var cause = (int)LateFrameCause.NotLate + 1; cause < Causes; cause++)
        {
            json.WriteNumber(NameOf((LateFrameCause)cause), _counts[cause]);
        }

        json.WriteEndObject();
        json.WriteEndObject();
    }
}
