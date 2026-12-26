// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Runtime.ExceptionServices;
using System.Text.Json;

namespace Economicon.UI;

/// <summary>
/// Serves an agent's reads of a running screen, and its input, without the frame paying for either. The
/// frame thread calls <see cref="ServeTheFrame"/> at one point of its frame, where the screen is laid out and
/// stands still; a thread that asked for the tree has a copy of the screen taken there and writes the JSON
/// out of that copy itself, so the frame's whole share of an answer is the copy and a frame nobody is reading
/// costs it a single read of one flag.
/// </summary>
/// <remarks>
/// One read or input is in flight at a time and the copy behind it is reused, so a warmed host grows nothing
/// per answer. A read lodged while a frame is already running is answered at the frame after it, which is the
/// frame its answer names.
/// </remarks>
public sealed class ScreenReads : IDisposable
{
    // Far longer than a frame loop takes to reach its next point on the busiest machine, and only ever
    // reached by a loop that has stopped serving or by an agent that never gave the slot back: a read a
    // running loop answers never waits on it.
    private const int GiveUpAfterMilliseconds = 30_000;

    private readonly ScreenCopy _copy = new();

    // The one writer every answer is written with, bound to the stream of the answer in flight. A writer made
    // per answer rents a buffer the size of the screen each time (114 KiB an answer on a screenful of
    // buttons); reset, it keeps the buffer it grew, so an answer costs the thread that asks a bounded amount
    // whatever the screen holds. Used by the agent holding the slot and by nobody else.
    private readonly Utf8JsonWriter _writer = new(Stream.Null);

    // What the two threads share: what one agent asked for, how far the frame thread has got with it, and the
    // counts. Held for the handover and the copy alone, never while an answer is written out.
    private readonly object _gate = new();

    // Whether an agent holds the one slot, and whether the frame has served what it lodged. The frame thread
    // reads both of these without the gate (see ServeTheFrame).
    private bool _asked;
    private bool _served;

    // What was lodged: the page of the screen to copy, or the input to apply at the frame instead of copying.
    private DrivenInput? _input;
    private int _from;
    private int _limit;
    private int _fromRow;
    private int _rowLimit;

    private InputAnswer _answer;

    // What the frame thread's own work threw, thrown again on the thread that asked for it: an exception left
    // on the frame thread would take the process down over what one agent asked for.
    private ExceptionDispatchInfo? _failure;

    private long _framesServed;
    private long _widgetsAnswered;
    private int _answersWritten;
    private int _inputsApplied;
    private int _threadThatWrote;

    /// <summary>How many frames have been served since this was created, one per <see cref="ServeTheFrame"/>.</summary>
    public long FramesServed => Volatile.Read(ref _framesServed);

    /// <summary>
    /// Whether an agent has lodged an ask that no frame has served yet, so the next frame is the one that
    /// serves it. Read without the gate, which is the same pair of flags the frame thread reads
    /// (<see cref="ServeTheFrame"/>), for a frame loop that has to know the screen owes an answer before it
    /// runs the frame that will give it.
    /// </summary>
    public bool AnAskIsWaitingForAFrame => Volatile.Read(ref _asked) && !Volatile.Read(ref _served);

    /// <summary>How many widgets the answers written so far hold between them.</summary>
    public long WidgetsAnswered => Volatile.Read(ref _widgetsAnswered);

    /// <summary>How many reads of the screen have been written out in full.</summary>
    public int AnswersWritten => Volatile.Read(ref _answersWritten);

    /// <summary>How many inputs an agent asked for have been applied at a frame.</summary>
    public int InputsApplied => Volatile.Read(ref _inputsApplied);

    /// <summary>
    /// The managed id of the thread that wrote the last answer, which a test compares with the frame
    /// thread's to say the writing was none of the frame's work.
    /// </summary>
    public int ThreadThatWroteTheLastAnswer => Volatile.Read(ref _threadThatWrote);

    /// <summary>Gives up the writer every answer is written with, once no frame or agent is in flight.</summary>
    public void Dispose() => _writer.Dispose();

    /// <summary>
    /// The point of the frame where the screen stands still: an agent waiting for the tree has its copy taken
    /// here, and an input it asked for is applied here, before this returns and the frame carries on. Called
    /// by the frame thread once a frame, after the screen is laid out.
    /// </summary>
    /// <param name="screen">The screen as this frame laid it out.</param>
    /// <param name="frame">The number of this frame, which is what an answer taken here carries.</param>
    /// <exception cref="ArgumentNullException"><paramref name="screen"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="frame"/> is below zero.</exception>
    public void ServeTheFrame(WidgetTree screen, long frame)
    {
        ArgumentNullException.ThrowIfNull(screen);
        ArgumentOutOfRangeException.ThrowIfNegative(frame);

        // The whole of a frame nobody is waiting on: two reads of a flag, no lock taken and nothing allocated.
        // An agent that lodges its ask just after these reads is served by the next frame, which is what makes
        // the frame an answer names the frame after the one that was in flight when it asked. The agent still
        // holds the slot while it writes its answer out, and the frame thread must not reach for the gate
        // meanwhile: a loop spinning on a lock the agent needs back would starve the answer it is waiting for.
        if (Volatile.Read(ref _asked) && !Volatile.Read(ref _served))
        {
            Serve(screen, frame);
        }

        Volatile.Write(ref _framesServed, _framesServed + 1);
    }

    /// <summary>
    /// Reads the screen a frame shows, as the JSON of <see cref="ScreenCopyJson"/>, and answers the frame it
    /// was taken at. Called by a thread that is not the frame's: it waits for the next frame to take the copy
    /// and then writes the JSON itself, while that frame and the ones after it carry on.
    /// </summary>
    /// <param name="output">
    /// The stream to write to, which the caller owns: this neither closes it nor rewinds it.
    /// </param>
    /// <param name="from">The widget of the screen to start at, as <see cref="ScreenCopy.Take"/> takes it.</param>
    /// <param name="limit">How many widgets the answer may hold.</param>
    /// <param name="fromRow">The row of each widget whose content is rows to start at.</param>
    /// <param name="rowLimit">How many rows of any one widget the answer may hold.</param>
    /// <exception cref="ArgumentNullException"><paramref name="output"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="from"/> is below zero, <paramref name="fromRow"/> is below
    /// <see cref="ScreenCopy.TheRowsOnShow"/>, or a limit is outside what one copy of a screen holds.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// The frame's screen had not been laid out, or a widget's kind reported more state than one widget
    /// carries. The frame loop is left running either way.
    /// </exception>
    /// <exception cref="TimeoutException">No frame served this read.</exception>
    public long Read(
        Stream output,
        int from = 0,
        int limit = ScreenCopy.DefaultLimit,
        int fromRow = ScreenCopy.TheRowsOnShow,
        int rowLimit = ScreenCopy.DefaultRowLimit)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentOutOfRangeException.ThrowIfNegative(from);
        ArgumentOutOfRangeException.ThrowIfLessThan(fromRow, ScreenCopy.TheRowsOnShow);
        ScreenCopy.ThrowIfNotALimit(limit);
        ScreenCopy.ThrowIfNotARowLimit(rowLimit);

        lock (_gate)
        {
            WaitForTheSlot();
            _input = null;
            _from = from;
            _limit = limit;
            _fromRow = fromRow;
            _rowLimit = rowLimit;
            Lodge();
        }

        try
        {
            lock (_gate)
            {
                WaitToBeServed();
            }

            // Outside the gate, on the thread that asked: the frame thread is already away taking the frames
            // after the one that took this copy, and nothing here reads the screen - the copy answers from
            // itself. No other agent can lodge an ask meanwhile, so nothing writes over the copy as it is read.
            _writer.Reset(output);
            ScreenCopyJson.WriteTo(_writer, _copy);
            _writer.Flush();
            Count(_copy.Count);
            return _copy.Frame;
        }
        finally
        {
            GiveUpTheSlot();
        }
    }

    /// <summary>
    /// Asks the running screen for one input by widget ID - a click, a focus move, typed text, a scroll or a
    /// sort - and answers whether it reached the widget and the frame it was applied at. Called by a thread
    /// that is not the frame's: the input runs on the frame thread, at the point of the frame after the one
    /// in flight, so hit testing and focus run exactly as a real mouse or keyboard would leave them.
    /// </summary>
    /// <param name="input">The call to make on the screen that frame serves.</param>
    /// <exception cref="ArgumentNullException"><paramref name="input"/> is null.</exception>
    /// <exception cref="TimeoutException">No frame applied this input.</exception>
    /// <remarks>
    /// Whatever the call itself throws - a column no table of that widget has, a screen no frame has laid out
    /// - is thrown again here, on the thread that asked, and the frame loop is left running.
    /// </remarks>
    public InputAnswer Drive(DrivenInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        lock (_gate)
        {
            WaitForTheSlot();
            _input = input;
            Lodge();
        }

        try
        {
            lock (_gate)
            {
                WaitToBeServed();
                return _answer;
            }
        }
        finally
        {
            GiveUpTheSlot();
        }
    }

    // The frame thread's own share: one copy of the screen, or one input applied to it, and then away. Called
    // only where an ask is lodged.
    private void Serve(WidgetTree screen, long frame)
    {
        lock (_gate)
        {
            if (_served)
            {
                return;
            }

            try
            {
                ApplyWhatWasAsked(screen, frame);
            }
            catch (Exception problem)
            {
                // The frame thread is the boundary where an agent's own call runs: a widget ID that is no
                // column of its table, a screen no frame has laid out, a mod's kind that reports more than a
                // widget carries. Each belongs to the agent that asked and is thrown on its thread, so one
                // bad ask cannot end the game's process.
                _failure = ExceptionDispatchInfo.Capture(problem);
            }

            Volatile.Write(ref _served, true);
            Monitor.PulseAll(_gate);
        }
    }

    private void ApplyWhatWasAsked(WidgetTree screen, long frame)
    {
        if (_input is { } input)
        {
            _answer = new InputAnswer(input(screen), frame);
            _inputsApplied++;
            return;
        }

        _copy.Take(screen, frame, _from, _limit, _fromRow, _rowLimit);
    }

    // Waits for the one slot an ask is lodged in. Called under the gate, before anything the frame thread
    // reads is written.
    private void WaitForTheSlot()
    {
        while (_asked)
        {
            WaitOrGiveUp("another agent to give the screen back");
        }
    }

    // Hands the frame thread what was asked for. Called under the gate, with every field it reads written.
    private void Lodge()
    {
        _failure = null;

        // Written before the ask is lodged, so a frame thread that sees the ask sees this frame's state of it
        // and never the last answer's.
        Volatile.Write(ref _served, false);
        Volatile.Write(ref _asked, true);
        Monitor.PulseAll(_gate);
    }

    // Waits for the frame that serves the lodged ask, and throws what that frame's work threw. Called under
    // the gate by the agent holding the slot.
    private void WaitToBeServed()
    {
        while (!_served)
        {
            WaitOrGiveUp("a frame to serve the screen");
        }

        _failure?.Throw();
    }

    private void GiveUpTheSlot()
    {
        lock (_gate)
        {
            _input = null;
            Volatile.Write(ref _asked, false);
            Monitor.PulseAll(_gate);
        }
    }

    private void WaitOrGiveUp(string waitingFor)
    {
        if (!Monitor.Wait(_gate, GiveUpAfterMilliseconds))
        {
            throw new TimeoutException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "Waited {0} seconds for {1}, over {2} frames served. A frame loop that has stopped "
                    + "calling {3} cannot answer a read of its screen.",
                    GiveUpAfterMilliseconds / 1000,
                    waitingFor,
                    FramesServed,
                    nameof(ServeTheFrame)));
        }
    }

    private void Count(int widgets)
    {
        lock (_gate)
        {
            _widgetsAnswered += widgets;
            _answersWritten++;
            _threadThatWrote = Environment.CurrentManagedThreadId;
        }
    }
}
