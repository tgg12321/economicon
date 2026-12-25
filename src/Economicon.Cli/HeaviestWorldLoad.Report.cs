// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Text;
using System.Text.Json;
using Economicon.Persistence;
using Economicon.Platform;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// What the heaviest-world scene reports about the pass it has just run, and what it found wrong with it.
/// Read once, after the measured frames, so nothing here is measured: the session is paused and the saves
/// already asked for are waited out first, which is why the last save's bytes can be read back.
/// </summary>
internal sealed partial class HeaviestWorldLoad
{
    /// <summary>The heavy ticks the measured window held, which the frame thread counted its own start from.</summary>
    internal int HeavyTicksInTheWindow => HeavyTicksFinished - _heavyTicksBeforeTheWindow;

    /// <summary>The snapshots asked for inside the measured window that the writer took a copy for.</summary>
    internal int SavesTakenInTheWindow => Volatile.Read(ref _savesTaken) - _savesBeforeTheWindow;

    /// <summary>The measured frames the pass drew, which is the window after any extension of it.</summary>
    internal int MeasuredFrames => _measuredFrames;

    /// <summary>
    /// What the pass found wrong with itself, one line each, every one of which fails the scenario: a
    /// simulation that never reached the events the window has to hold, a frame that waited, a publication
    /// read that waited, a save refused, lost or unreadable, or a world that is not the one the goal names.
    /// </summary>
    internal IReadOnlyList<string> Faults()
    {
        StopTicking();
        var faults = new List<string>();
        AddWhatTheWindowMissed(faults);
        AddWhatTheSavesMissed(faults);
        if (FrameWaits != 0 || FramesWithNoPublicationTick != 0 || PublicationWaits != 0)
        {
            faults.Add(FormattableString.Invariant(
                $"{FrameWaits} of {_measuredFrames} measured frames waited for their own submission, {FramesWithNoPublicationTick} drew no published tick, and the publication waited {PublicationWaits} times."));
        }

        if (_appliedRate != Rate)
        {
            faults.Add(FormattableString.Invariant(
                $"the host applied {_appliedRate} ticks a second where the scene asked for {Rate}."));
        }

        if (LiveEntityCount != CoreLoadModule.ScenarioEntities)
        {
            faults.Add(FormattableString.Invariant(
                $"the world ended with {LiveEntityCount} entities alive where full-size core-load holds {CoreLoadModule.ScenarioEntities}."));
        }

        return faults;
    }

    /// <summary>What the pass ran and what it saw, as one JSON object nested under the scenario's row.</summary>
    /// <summary>
    /// What the pass was measured under beyond the machine, which its baseline is stored under: the backend
    /// the frames were really drawn on, the size of the frame and the frames it left in flight. Read after
    /// the pass, because the backend is the device's answer and not the scene's wish (T8).
    /// </summary>
    internal string MeasuredUnder() => DrawnUnder.Line(_host.GpuBackend, Width, Height, framesInFlight);

    internal string Report()
    {
        StopTicking();
        var bytes = new ArrayBufferWriter<byte>();
        using (var json = new Utf8JsonWriter(bytes))
        {
            json.WriteStartObject();
            json.WriteString("backend", _host.GpuBackend);
            json.WriteString("device", _host.GpuDevice);
            json.WriteString("sdlVersion", App.SdlVersion);
            json.WriteString("presentMode", "offscreen");
            json.WriteNumber("framesInFlight", framesInFlight);
            WriteTheSimulation(json);
            WriteTheMeasuredFrames(json);
            WriteTheHeavyTicks(json);
            WriteTheSaves(json);
            json.WritePropertyName("frame");
            json.WriteRawValue(_host.Report.ToJson());
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(bytes.WrittenSpan);
    }

    // Who ran the simulation and how far it got: the workers the host was asked for, the participants the
    // scheduler itself counts - the frame thread is none of them, because it never enters the scheduler -
    // the host's speed, and the ticks the session completed inside the measured window.
    private void WriteTheSimulation(Utf8JsonWriter json)
    {
        json.WriteNumber("workers", Workers);
        json.WriteNumber("schedulerParticipants", _schedulerParticipants);
        json.WriteBoolean("frameThreadIsASimulationWorker", false);
        json.WriteNumber("requestedRate", Rate);
        json.WriteNumber("appliedRate", _appliedRate);
        json.WriteNumber("scheduledTick", _scheduledTick);
        json.WriteNumber("firstPlayedTick", _firstPlayedTick);
        json.WriteNumber("sessionTick", SessionTick);
        json.WriteNumber("completedTicksInTheWindow", SessionTick - _tickAtTheStartOfTheWindow);
        json.WriteNumber("liveEntityCount", LiveEntityCount);
    }

    // What the measured frames showed and whether any of them waited: the publication tick the first and the
    // last of them drew, how many drew none at all, and the slowest completed frame as it was submitted.
    private void WriteTheMeasuredFrames(Utf8JsonWriter json)
    {
        json.WriteNumber("warmUpFrames", Warmup);
        json.WriteNumber("measuredFrames", _measuredFrames);
        json.WriteNumber("measuredFramesAsked", Measured);
        json.WriteNumber("firstShownTick", _firstShownTick);
        json.WriteNumber("lastShownTick", LastShownTick);
        json.WriteNumber("framesWithNoPublicationTick", FramesWithNoPublicationTick);
        json.WriteNumber("frameWaits", FrameWaits);
        json.WriteNumber("publicationWaits", _buffer.ReaderWaits);
        json.WriteNumber("simWaits", _buffer.SimWaits);
        json.WriteNumber("measuredCompletions", _pass?.Completions ?? 0);

        // What the judged statistics took out of those frames: the nightly judges the CPU frame less the wait
        // a frame in flight put in it, so a reader can see how much of the window was that wait (goal.md,
        // nightly CPU statistics, and *Visibility*).
        json.WriteNumber(
            "waitedForFramesInFlightMilliseconds",
            (_pass?.WaitedForFramesInFlight ?? TimeSpan.Zero).TotalMilliseconds);
        var slowest = _pass?.Slowest ?? default;
        json.WriteStartObject("slowestCompletedFrame");
        json.WriteNumber("submittedFrame", slowest.SubmittedFrame);
        if (slowest.ShownTick is { } tick)
        {
            json.WriteNumber("shownTick", tick);
        }
        else
        {
            json.WriteNull("shownTick");
        }

        json.WriteNumber("frameTimeMilliseconds", (_pass?.SlowestFrameTime ?? TimeSpan.Zero).TotalMilliseconds);
        json.WriteNumber("cpuFrameTimeMilliseconds", slowest.CpuFrameTime.TotalMilliseconds);
        json.WriteNumber("cpuTimeToSubmitMilliseconds", slowest.CpuTimeToSubmit.TotalMilliseconds);
        json.WriteNumber("drawCalls", slowest.DrawCalls);
        json.WriteNumber("spritesDrawn", slowest.SpritesDrawn);
        json.WriteEndObject();
    }

    // Every heavy tick the fixture still remembers, with the tick it fell on and how long that tick really
    // took, and which of them fell inside the measured window (goal.md, Visibility).
    private void WriteTheHeavyTicks(Utf8JsonWriter json)
    {
        json.WriteNumber("heavyEveryTicks", heavyEveryTicks);
        json.WriteNumber("heavyTickLengthMilliseconds", heavyTickLength.TotalMilliseconds);
        json.WriteNumber("heavyTicksInTheWindow", HeavyTicksInTheWindow);
        json.WriteStartArray("heavyTicks");
        foreach (var heavy in _heavy.Observed(_heavyTicksBeforeTheWindow))
        {
            json.WriteStartObject();
            json.WriteNumber("tick", heavy.Tick);
            json.WriteNumber("durationMilliseconds", heavy.Duration.TotalMilliseconds);
            json.WriteEndObject();
        }

        json.WriteEndArray();
    }

    // The saves the run asked for and the writer wrote, and the one whose bytes were kept, read back through
    // the reader every other snapshot is read with (goal.md, Heaviest tick).
    private void WriteTheSaves(Utf8JsonWriter json)
    {
        json.WriteNumber("saveEveryTicks", heavyEveryTicks);
        json.WriteNumber("savesRequested", Volatile.Read(ref _savesRequested));
        json.WriteNumber("savesTaken", Volatile.Read(ref _savesTaken));
        json.WriteNumber("savesTakenInTheWindow", SavesTakenInTheWindow);
        json.WriteNumber("savesWritten", _saves.Writer.SavesWritten);
        json.WriteNumber("savesRefused", _saves.Writer.SavesRefused);
        json.WriteNumber("slowestSaveNanoseconds", SlowestSaveNanoseconds());
        json.WriteNumber("keptSaveBytes", _keptSave.Length);
        json.WriteNumber("bytesWrittenToNowhere", _otherSaves.BytesWritten);
        json.WriteStartObject("keptSaveReadBack");
        if (ReadTheKeptSaveBack() is { } saved)
        {
            json.WriteNumber("tick", saved.Tick);
            json.WriteNumber("storeCount", saved.StoreCount);
        }
        else
        {
            json.WriteNull("tick");
            json.WriteNull("storeCount");
        }

        json.WriteEndObject();
    }

    private void AddWhatTheWindowMissed(List<string> faults)
    {
        if (HeavyTicksInTheWindow == 0)
        {
            faults.Add(FormattableString.Invariant(
                $"the {_measuredFrames} measured frames held no heavy tick, so nothing proves a frame kept going through one."));
        }

        if (SavesTakenInTheWindow == 0)
        {
            faults.Add(FormattableString.Invariant(
                $"the {_measuredFrames} measured frames held no snapshot, so nothing proves a frame kept going beside one."));
        }
    }

    private void AddWhatTheSavesMissed(List<string> faults)
    {
        if (_saves.Writer.SavesRefused > 0)
        {
            faults.Add(FormattableString.Invariant(
                $"{_saves.Writer.SavesRefused} snapshots were refused because every pooled copy was still being written, so the run saved less than it says."));
        }

        var taken = Volatile.Read(ref _savesTaken);
        if (_saves.Writer.SavesWritten != taken)
        {
            faults.Add(FormattableString.Invariant(
                $"{_saves.Writer.SavesWritten} of the {taken} snapshots the run took were written."));
        }

        if (_saves.Failure is { } threw)
        {
            faults.Add($"a snapshot threw {threw.GetType().Name} on the thread it was written on: '{threw.Message}'.");
        }

        if (ReadTheKeptSaveBack() is null)
        {
            faults.Add("the snapshot whose bytes the pass kept could not be read back through the reader.");
        }
    }

    // Read once and kept: the reader is handed the same bytes by Faults and by the report, and reading a
    // snapshot of this world twice would cost the pass its own megabytes again.
    private SavedWorld? ReadTheKeptSaveBack()
    {
        if (_readBack is not null || _keptSave.Length == 0)
        {
            return _readBack;
        }

        _keptSave.Position = 0;
        _readBack = SavedWorld.ReadFrom(_keptSave, ChunkSizeBytes, MostUncompressedBytes);
        return _readBack;
    }

    // The longest a save took on the thread it was written on, in nanoseconds by the one rule every time in a
    // report comes from (ScenarioMeasurement.Nanoseconds). It is evidence that the compressing and the writing
    // were off the simulation thread: a save of this world is milliseconds, and no tick of the pass paid them.
    private long SlowestSaveNanoseconds()
    {
        var slowest = 0L;
        for (var save = 0; save < _saves.SavesRecorded; save++)
        {
            slowest = Math.Max(slowest, _saves.GetSave(save).Timestamps);
        }

        return ScenarioMeasurement.Nanoseconds(slowest, _time.TimestampFrequency);
    }

    // The session stops before anything here is read: the writing thread is then waited out without a later
    // tick asking for a save it would have to refuse, and the kept save's bytes are all there to read back.
    private void StopTicking()
    {
        if (_stopped)
        {
            return;
        }

        _stopped = true;
        _host.QueueSpeed(0);
        HostStart.Until(() => _host.TryReadSpeed(out _, out _));
        _saves.WaitForTheSavesAskedFor();
    }
}
