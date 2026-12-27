// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.UI;

namespace Economicon.Cli;

/// <content>
/// The agent of the scene: a thread of its own that asks the running screen for its whole widget tree, and
/// for an input by widget ID every so many asks, and times every answer. It is a thread and not a task
/// because the frames and the asking must really run beside each other: work waited on as a task can be run
/// on the waiting thread, and a frame that wrote an answer itself would measure something else. Letting the
/// thread go again is here too, since what it takes is read off the asking.
/// </content>
public sealed partial class TreeReadLoad
{
    // Where the JSON of an answer goes, reused answer after answer: the stream grows its buffer once and the
    // answers after that cost the agent's thread nothing. The whole JSON is written, not counted and dropped,
    // because writing it out is what an answer costs and a client really takes the bytes.
    private readonly MemoryStream _answer = new();

    // Written by the agent's thread alone.
    private int _nextButton;
    private long _inputsRefused;

    // How many asks the agent has made, which the frame thread reads to know whether the next one is an
    // input (TreeReadLoad.cs, TheNextAskIsAnInput).
    private int _asks;

    // Shared: written by the agent, read by whoever reports the pass.
    private long _bytesTheAgentAllocated;
    private long _longestAnswerTicks;
    private long _framesAnInputWaitedAtMost;
    private long _lastInputFrame = -1;
    private int _widgetsInTheLastAnswer;
    private int _mostWidgetsInAnAnswer;
    private string? _whatTheAgentThrew;

    /// <summary>How many reads of the whole tree the pass has had written out.</summary>
    public int AnswersWritten => _reads.AnswersWritten - _answersWhenTheRunBegan;

    /// <summary>How many inputs the pass asked for have been applied at a frame.</summary>
    public int InputsApplied => _reads.InputsApplied - _inputsWhenTheRunBegan;

    /// <summary>How many of those inputs reached no widget, which a screen of this shape has none of.</summary>
    public long InputsRefused => Interlocked.Read(ref _inputsRefused);

    /// <summary>The widgets the largest answer so far held, which a default answer holds to its own limit.</summary>
    public int MostWidgetsInAnAnswer => Volatile.Read(ref _mostWidgetsInAnAnswer);

    /// <summary>The widgets the last answer held.</summary>
    public int WidgetsInTheLastAnswer => Volatile.Read(ref _widgetsInTheLastAnswer);

    /// <summary>
    /// The longest an answer took, from the agent asking to the JSON being written, which the goal holds to
    /// <see cref="LongestAnswer"/>.
    /// </summary>
    public TimeSpan LongestAnswerTaken => new(Interlocked.Read(ref _longestAnswerTicks));

    /// <summary>
    /// The most frames an input waited between the agent asking and the frame it was applied at, which
    /// <see cref="ScreenReads.Drive"/> promises is the frame after the one that was running.
    /// </summary>
    public long GreatestFramesAnInputWaited => Interlocked.Read(ref _framesAnInputWaitedAtMost);

    /// <summary>The frame the last input was applied at, or -1 before the first one.</summary>
    public long LastInputFrame => Interlocked.Read(ref _lastInputFrame);

    // The agent's whole life: wait to be let go by a frame, ask once, and give the slot back. A failure of
    // its own ends the asking and is reported as a fault of the pass; left unhandled on a thread of its own
    // it would take the process down over one ask (ScreenReads.Serve says the same of the frame thread).
    private void ReadTheTreeOverAndOver()
    {
        while (true)
        {
            _mayAsk.Wait();
            if (Volatile.Read(ref _stopping))
            {
                return;
            }

            var bytesBefore = GC.GetAllocatedBytesForCurrentThread();
            try
            {
                AskOnce();
            }
            catch (Exception problem)
            {
                Volatile.Write(ref _whatTheAgentThrew, problem.Message);
                return;
            }
            finally
            {
                Interlocked.Add(
                    ref _bytesTheAgentAllocated, GC.GetAllocatedBytesForCurrentThread() - bytesBefore);
                Volatile.Write(ref _askInFlight, 0);
            }
        }
    }

    // Lets the agent go: it is stopped, woken in case it is parked on an ask a frame lodged, and then served
    // frames until its thread has ended.
    private void ReleaseTheAgent()
    {
        Volatile.Write(ref _stopping, true);

        // Woken before the frames are served, not after: an agent still parked on the ask in flight gives no
        // answer back once it is stopped, so a release that served frames for that answer first would be
        // waiting for one nobody is going to write (ReadTheTreeOverAndOver above).
        _mayAsk.Release();
        ServeUntilTheAgentHasStopped();

        // Given up only once the thread that waits on it has ended. An agent still running comes back round to
        // this semaphore between asks, and the wait it comes back to is outside its own catch, so a disposed
        // one would throw where nothing on that thread catches it and take the process down.
        _mayAsk.Dispose();
    }

    // Frames of serving alone until the agent's thread has ended, which is the one condition that holds
    // whatever the agent was doing when it was stopped: an agent part way through an answer needs frames to
    // finish it, and an agent that was only waiting to be let go needs none.
    private void ServeUntilTheAgentHasStopped()
    {
        if (_agent is null)
        {
            return;
        }

        var began = _time.GetTimestamp();
        while (!_agent.Join(TimeSpan.Zero))
        {
            _reads.ServeTheFrame(_tree, _frame);
            if (_time.GetElapsedTime(began) > GiveUpOnTheAgent)
            {
                throw new TimeoutException(
                    FormattableString.Invariant(
                        $"The agent was still reading the tree after {GiveUpOnTheAgent} of frames, with {_reads.AnswersWritten} answers in."));
            }

            Thread.Yield();
        }
    }

    /// <summary>
    /// Frames of serving alone, with nothing drawn, until the answer in flight is written: a frame's serve is
    /// all an agent waiting for the tree needs, and these frames are no caller's measurement. The scene's own
    /// warm-up waits with it, and so do its fast tests, which have to read what the agent wrote rather than
    /// assume it arrived inside the frames they ran (work/tool-speed-scenes/questions.md, A9). It gives up
    /// after the patience the scene waits for its agent with, so an agent that has stopped asking fails the
    /// wait rather than hanging it.
    /// </summary>
    /// <exception cref="TimeoutException">The answer never came.</exception>
    internal void ServeUntilTheAgentIsIdle()
    {
        var began = _time.GetTimestamp();
        while (Volatile.Read(ref _askInFlight) != 0)
        {
            _reads.ServeTheFrame(_tree, _frame);
            if (_time.GetElapsedTime(began) > GiveUpOnTheAgent)
            {
                throw new TimeoutException(
                    FormattableString.Invariant(
                        $"The agent was still waiting for an answer after {GiveUpOnTheAgent} of frames, with {_reads.AnswersWritten} answers in."));
            }

            Thread.Yield();
        }
    }

    // One ask: the whole tree, or an input in its place every so many, so the run holds both and the counts
    // say which frame each input reached.
    private void AskOnce()
    {
        if (TheNextAskIsAnInput())
        {
            DriveOneInput();
        }
        else
        {
            ReadTheWholeTree();
        }

        Volatile.Write(ref _asks, _asks + 1);
    }

    private void ReadTheWholeTree()
    {
        var widgetsBefore = _reads.WidgetsAnswered;
        _answer.SetLength(0);
        var began = _time.GetTimestamp();
        _ = _reads.Read(_answer);
        TookThisLong(began);

        var widgets = (int)(_reads.WidgetsAnswered - widgetsBefore);
        Volatile.Write(ref _widgetsInTheLastAnswer, widgets);
        if (widgets > Volatile.Read(ref _mostWidgetsInAnAnswer))
        {
            Volatile.Write(ref _mostWidgetsInAnAnswer, widgets);
        }
    }

    private void DriveOneInput()
    {
        // The frame about to run when the ask is lodged: no frame can run between this reading and the
        // lodge, because the frame thread waits for the lodge before it starts one
        // (TreeReadLoad.cs, WaitForTheInputToReachTheScreen), so the answer's own frame is read against the
        // frame the input really arrived before.
        var askedAtFrame = Volatile.Read(ref _frame);
        var began = _time.GetTimestamp();
        var answer = _reads.Drive(_focusTheNextButton);
        TookThisLong(began);

        Interlocked.Exchange(ref _lastInputFrame, answer.Frame);
        var waited = answer.Frame - askedAtFrame;
        if (waited > Interlocked.Read(ref _framesAnInputWaitedAtMost))
        {
            Interlocked.Exchange(ref _framesAnInputWaitedAtMost, waited);
        }

        if (answer.Refusal != InputRefusal.None)
        {
            Interlocked.Increment(ref _inputsRefused);
        }

        // A button of its own each time, so an input really moves the keyboard rather than leaving it where
        // the last one put it.
        _nextButton = _nextButton + 1 < _buttonIds.Length ? _nextButton + 1 : 0;
    }

    private void TookThisLong(long began)
    {
        var took = _time.GetElapsedTime(began).Ticks;
        if (took > Interlocked.Read(ref _longestAnswerTicks))
        {
            Interlocked.Exchange(ref _longestAnswerTicks, took);
        }
    }
}
