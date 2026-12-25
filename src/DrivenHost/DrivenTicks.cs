// SPDX-License-Identifier: AGPL-3.0-only

// A composition root's own control wiring, compiled into every program that serves a game host: the smoke
// program and the sample both include this folder (their .csproj files link it), so there is one copy of the
// logic and no assembly between them. An engine library cannot hold it - a presentation project reaches no
// project that writes sim state (PresentationArchitectureTests), and the serve needs Economicon.Session -
// so the programs that compose both are where it lives (work/m4-control-screenshots/progress.md, T9).

using System.Diagnostics;
using Economicon.Core;
using Economicon.Host;
using Economicon.Render;

namespace Economicon.DrivenHost;

/// <summary>
/// A hosted run as its control client sees it: the frames it draws, and pause, step, run-to and state
/// queries carried out by asking the host's own simulation owner and drawing on until it answers. Every
/// method here runs on the thread that draws, between frames, so nothing reads live simulation state and no
/// second loop advances the world.
/// </summary>
internal sealed class DrivenTicks
{
    // What a resumed run goes back to, which is the speed the host starts at.
    private const int NormalRate = 20;

    // How long a waiting control is given without the simulation reaching a new tick before it gives up. A
    // frame thread that waited forever would stop drawing and answering, so a run that cannot advance
    // refuses its client instead. A number of seconds and not a TimeSpan: a presentation assembly holds no
    // static field of its own (PresentationArchitectureTests), and the sample compiles this.
    private const int PatienceSeconds = 5;

    // How many passes of the simulation's own loop a waiting control is given before it decides the run is
    // not answering. Every control is answered on the first pass that reads it and a step on the pass that
    // runs its last tick, so this is a wide margin over the one or two a healthy run needs; a pass that
    // began before the request was queued may miss it, which is why one pass is never enough to refuse on.
    private const int PassesWithoutAnAnswer = 64;

    // How long a waiting control is given while the simulation's loop makes no pass at all before it decides
    // the thread is not going to run. Only a backstop against a hang: a thread the PC never schedules, or one
    // inside a tick that will not end. Long enough that no load on this machine reaches it.
    private const int StarvedSeconds = 30;

    private readonly GameHost _host;
    private readonly FrameIntervals _frames;
    private readonly Rgba _clear;
    private readonly Action? _drewAFrame;
    private readonly Action? _letTimeRunOn;
    private readonly Func<FrameReport>? _drawsTheFrame;

    // The boundary the run is held at, or -1 while it runs on its schedule. A step counts from a boundary,
    // so stepping is refused until a pause has named one.
    private long _pausedAt = -1;

    /// <summary>Drives the frames of one host, clearing each it draws on its own to one colour.</summary>
    /// <param name="host">The host whose frames this drives.</param>
    /// <param name="clear">What every frame it draws on its own is cleared to.</param>
    /// <param name="drewAFrame">
    /// Run after each of those frames, for a program whose scene is loaded alongside its frames: a run the
    /// client steps reaches ticks whose text has glyphs nobody has rasterized yet, and the loading those
    /// need is asked for here, exactly as the program's own loop asks for it.
    /// </param>
    /// <param name="letTimeRunOn">
    /// Run when a client resumes, for a program whose run is held at one tick by a clock of its own rather
    /// than by its speed: without it a resumed run would keep its speed and still never reach a tick. It
    /// hands that run back to real time, so the speed queued below is the speed it goes on at.
    /// </param>
    /// <param name="drawsTheFrame">
    /// The program's own frame, for a program whose frame does more than ask the host for the next one: the
    /// idle game asks for a save, carries a catch-up on, wakes its loading thread and counts what it drew,
    /// and every frame of a driven run has to be one of those (work/m7-idle-game/progress.md, T9). The host's
    /// own next frame, cleared to <paramref name="clear"/>, where a program hands in none; a program that
    /// hands one in clears its frames itself.
    /// </param>
    public DrivenTicks(
        GameHost host,
        Rgba clear,
        Action? drewAFrame = null,
        Action? letTimeRunOn = null,
        Func<FrameReport>? drawsTheFrame = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        _host = host;
        _clear = clear;
        _drewAFrame = drewAFrame;
        _letTimeRunOn = letTimeRunOn;
        _drawsTheFrame = drawsTheFrame;
        _frames = new FrameIntervals(host);
    }

    /// <summary>How many frames this run has drawn, counted by the frame thread alone.</summary>
    public long FramesDrawn { get; private set; }

    /// <summary>The tick the run's simulation has reached.</summary>
    public long Tick => _host.Tick;

    /// <summary>
    /// What the frames since this was last read cost: the longest GPU completion interval among them, how
    /// many of them that is, and how many went untimed. Reading starts a fresh stretch, so two readings never
    /// cover one frame twice and a client can hold what a capture cost against what the run costs anyway.
    /// </summary>
    public (TimeSpan Longest, int Timed, int Untimed) FramesSinceTheLastReading()
    {
        var reading = (_frames.Longest, _frames.Timed, _frames.Untimed);
        _frames.Forget();
        return reading;
    }

    /// <summary>
    /// Draw one frame, pump the window's events and answer what that frame drew. Every frame of a run the
    /// client drives goes through here, its own loop's as much as the ones drawn while a request waits, so
    /// what a client is told about a run covers all of them.
    /// </summary>
    public FrameReport Draw(Rgba colour)
    {
        var drawn = _drawsTheFrame is null ? _host.NextFrame(colour) : _drawsTheFrame();
        FramesDrawn++;
        _frames.ReadWhatHasCompleted();
        _drewAFrame?.Invoke();
        return drawn;
    }

    /// <summary>Hold the run at the next completed tick boundary and answer which boundary that is.</summary>
    public long Pause()
    {
        _host.QueueSpeed(0);
        _pausedAt = SpeedAcknowledged("paused");
        return _pausedAt;
    }

    /// <summary>Let the run go on at its normal speed, answering the boundary it was released from.</summary>
    public long Resume()
    {
        _letTimeRunOn?.Invoke();
        _host.QueueSpeed(NormalRate);
        var released = SpeedAcknowledged("resumed");
        _pausedAt = -1;
        return released;
    }

    /// <summary>Run exactly this many ticks from the pause and answer the boundary reached.</summary>
    public long Step(long ticks)
    {
        HeldAtABoundary("stepping it");
        _host.QueueStep(ticks);
        long reached = 0;
        PumpUntil(() => _host.TryReadStep(out reached), "finished the step");
        _pausedAt = reached;
        return reached;
    }

    /// <summary>Run on to exactly this tick. The tick the run is already at runs nothing; a past one is refused.</summary>
    public long RunTo(long tick)
    {
        HeldAtABoundary("running it to a tick");
        if (tick < _pausedAt)
        {
            throw new InvalidOperationException(
                $"tick {tick} is behind the run, which is at tick {_pausedAt}; a world only runs forward.");
        }

        return tick == _pausedAt ? _pausedAt : Step(tick - _pausedAt);
    }

    /// <summary>Hash the run's state as it stands at the next boundary, running no tick for it.</summary>
    public (long Tick, ulong Hash) StateHash()
    {
        _host.QueueStateHash();
        long tick = 0;
        ulong hash = 0;
        PumpUntil(() => _host.TryReadStateHash(out tick, out hash), "hashed its state");
        return (tick, hash);
    }

    /// <summary>
    /// Press the key a loaded pack binds to <paramref name="action"/> and draw the one frame that answers
    /// it, so what the press marked and submitted is in the frame the run is showing. The key is let go
    /// again at once: an action is pressed by a key arriving, so a key left down would press nothing more.
    /// </summary>
    /// <exception cref="InvalidOperationException">No loaded pack binds a key to that action.</exception>
    public void Press(NamespacedId action)
    {
        if (!_host.Bindings.TryKey(action, out var key))
        {
            throw new InvalidOperationException(
                $"no loaded pack binds a key to {action}, so there is none to press.");
        }

        _host.Injection.PressKey(key);
        Draw(_clear);
        _host.Injection.ReleaseKey(key);
    }

    /// <summary>
    /// Write the frame the run is showing to <paramref name="path"/> and answer that picture with the
    /// identity of the frame it holds. No frame is drawn for it, and frames go on while it is written.
    /// </summary>
    public Screenshotted Screenshot(string path)
    {
        var capture = new Capture();
        var frames = new FrameIntervals(_host);
        var accepted = Stopwatch.GetTimestamp();
        if (!_host.TryCaptureFrame(path, capture.Took, out var frame))
        {
            throw StillBeingWritten();
        }

        // Read before another frame is drawn: the host keeps one report and writes each frame into it, so the
        // tick the captured frame showed is only there until the next frame submits.
        var shownTick = _host.Report.PublicationTick;
        return WaitForTheFile(capture, path, accepted, frames, frame, shownTick);
    }

    /// <summary>
    /// Writes a picture of one open view, drawn on its own at the size asked for, into
    /// <paramref name="path"/>, and answers it with the frame it submitted and the tick that view drew.
    /// The run's frames go on while the file is written; the window's views are left as they were.
    /// </summary>
    public Screenshotted Screenshot(string path, NamespacedId view, int width, int height)
    {
        var capture = new Capture();
        var frames = new FrameIntervals(_host);
        var accepted = Stopwatch.GetTimestamp();
        return !_host.TryCaptureView(view, width, height, _clear, path, capture.Took, out var frame, out var shownTick)
            ? throw StillBeingWritten()
            : WaitForTheFile(capture, path, accepted, frames, frame, shownTick);
    }

    // The frames that carry a capture's download along are drawn here, so the one wait serves either kind,
    // and the frames it draws are the ones the capture is charged with.
    private Screenshotted WaitForTheFile(
        Capture capture, string path, long accepted, FrameIntervals frames, long frame, long? shownTick)
    {
        var waited = Stopwatch.StartNew();

        // A capture of a view submitted a frame of its own: read before the first of this wait's frames is
        // drawn, so no completion falls between two reads with a submission of its own.
        frames.ReadWhatHasCompleted();
        while (!capture.Written)
        {
            if (waited.Elapsed > TimeSpan.FromSeconds(PatienceSeconds))
            {
                throw new InvalidOperationException(
                    $"the screenshot at {path} was not written within five seconds.");
            }

            Draw(_clear);
            frames.ReadWhatHasCompleted();
        }

        // The capture tells of its file just before it frees its place, so an answer sooner than this could have
        // the next screenshot refused; and it is this wait that throws a picture that could not be written.
        _host.WaitForEveryPicture();

        return new Screenshotted(
            capture.Picture,
            frame,
            shownTick,
            Stopwatch.GetElapsedTime(accepted),
            frames.Longest,
            frames.Timed,
            frames.Untimed);
    }

    private static InvalidOperationException StillBeingWritten() =>
        new("a screenshot of this run is still being written.");

    // The GPU completion intervals of the frames the host finished over some stretch of a run: while one
    // capture was in progress, or since a client last asked what frames cost. The renderer keeps only its
    // last FramesInFlight intervals and at most that many retire per submission, so reading after each of
    // them is enough for all of them. A completion that got past one anyway is counted and not read, so a
    // record with a hole in it says so rather than passing for a whole one.
    private sealed class FrameIntervals(GameHost host)
    {
        private long _read = host.CompletedFrame;

        internal TimeSpan Longest { get; private set; }

        internal int Timed { get; private set; }

        internal int Untimed { get; private set; }

        internal void ReadWhatHasCompleted()
        {
            var completed = host.CompletedFrame;
            var oldest = completed - host.FramesInFlight;
            if (_read < oldest)
            {
                Untimed += (int)(oldest - _read);
                _read = oldest;
            }

            while (_read < completed)
            {
                _read++;
                var elapsed = host.CompletedFrameTime(_read);
                Longest = elapsed > Longest ? elapsed : Longest;
                Timed++;
            }
        }

        /// <summary>Starts a fresh stretch at the frames read so far, so the next answer covers only what follows.</summary>
        internal void Forget()
        {
            Longest = TimeSpan.Zero;
            Timed = 0;
            Untimed = 0;
        }
    }

    // The capture thread hands the picture over here; a field of its own rather than a local, so both kinds
    // of screenshot wait the same way.
    private sealed class Capture
    {
        private CapturedFrame _picture;
        private volatile bool _written;

        internal void Took(CapturedFrame picture)
        {
            _picture = picture;
            _written = true;
        }

        internal bool Written => _written;

        internal CapturedFrame Picture => _picture;
    }

    private void HeldAtABoundary(string what)
    {
        if (_pausedAt < 0)
        {
            throw new InvalidOperationException($"the run is not paused; pause it before {what}.");
        }
    }

    private long SpeedAcknowledged(string what)
    {
        long boundary = 0;
        PumpUntil(() => _host.TryReadSpeed(out _, out boundary), what);
        return boundary;
    }

    // Neither message is built unless it is thrown: this runs on the frame thread, once per frame a control
    // waits through, and a frame allocates nothing.
    private static void RefuseARunThatIsNotAnswering(string what, long passesWithoutAnAnswer, TimeSpan sinceAPass)
    {
        if (passesWithoutAnAnswer > PassesWithoutAnAnswer)
        {
            throw new InvalidOperationException(
                $"the run never {what}: its simulation went round its loop {passesWithoutAnAnswer} times "
                + "without answering, and reached no new tick while it did.");
        }

        if (sinceAPass > TimeSpan.FromSeconds(StarvedSeconds))
        {
            throw new InvalidOperationException(
                $"the run never {what}: its simulation made no pass of its loop for {StarvedSeconds} seconds, "
                + "so the thread it runs on is not running.");
        }
    }

    // Frames and event pumping go on while a control waits: the request runs on the frame thread between
    // frames, so drawing here is what keeps a window alive and responsive through a pause or a long run-to.
    private void PumpUntil(Func<bool> answered, string what)
    {
        var sinceAPass = Stopwatch.StartNew();
        var seen = _host.Tick;
        var passes = _host.SimulationPasses;
        var answeredNothingSince = passes;
        while (!answered())
        {
            if (_host.StopRequested)
            {
                throw new InvalidOperationException($"the run is stopping, so it never {what}.");
            }

            Draw(_clear);
            if (_host.SimulationPasses != passes)
            {
                passes = _host.SimulationPasses;
                sinceAPass.Restart();
            }

            // A tick is the other thing a step waits on: reaching one is progress, and the passes it took
            // to get there are not held against the next one.
            if (_host.Tick != seen)
            {
                seen = _host.Tick;
                answeredNothingSince = passes;
            }

            RefuseARunThatIsNotAnswering(what, passes - answeredNothingSince, sinceAPass.Elapsed);
        }
    }
}
