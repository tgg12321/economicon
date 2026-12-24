// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Microsoft.Extensions.Logging;

namespace Economicon.Audio;

/// <summary>
/// Where a <see cref="Mixer"/>'s samples are played. The machine's own device sits behind this, so the audio
/// assembly names no sound library of any kind (design sections 10 and 11) and a whole run can be played with
/// no device at all. A host creates one, hands it the mixer with <see cref="Play"/> and asks it
/// <see cref="Pump"/> once a frame; nothing reaches it through a static.
/// </summary>
/// <remarks>
/// The handover between the frame thread and the device's own is a ring of samples already mixed: the frame
/// thread fills it in <see cref="Pump"/> and the device's thread empties it in <see cref="Take"/>, each
/// through one index the other only reads. So the mixer stays the one thread's that made it, the device's
/// callback does nothing but copy, and neither thread ever waits on the other or takes a lock the other holds
/// (work/engine-audio/progress.md, T7).
/// </remarks>
public abstract partial class SoundDevice : IDisposable
{
    /// <summary>
    /// Sample frames the frame thread mixes in one go. 512 frames is 10.7 ms of sound at
    /// <see cref="Mixer.SampleRate"/>, so a frame of a game running at 144 fps mixes one block or none and
    /// never pays for a long one.
    /// </summary>
    public const int BlockFrames = 512;

    /// <summary>
    /// How many blocks the handover holds at most: 8 of them is 4,096 frames, 85 ms of sound. That is how far
    /// ahead of the device the frame thread mixes, so it is both how long a sound asked for now waits to be
    /// heard and how long a frame may stall before the device runs dry (work/engine-audio/progress.md, T7).
    /// </summary>
    public const int BlocksAhead = 8;

    private const int RingSamples = BlockFrames * BlocksAhead * Mixer.Channels;

    private readonly JsonLinesLogger? _log;

    // Already mixed and waiting for the device. Written only where the frame thread fills it and read only
    // where the device's thread empties it, a whole block at a time, so a block never wraps round the end.
    private readonly float[] _ahead = new float[RingSamples];

    private Mixer? _mixer;
    private bool _closed;

    // Samples the frame thread has mixed into the ring, and samples the device has taken out of it. Only the
    // frame thread writes the first and only the device's thread writes the second, so neither needs a lock;
    // each is read by the other through Volatile, which is what makes the handover safe.
    private long _mixed;
    private long _taken;

    private long _underruns;
    private long _underrunFrames;
    private bool _runningDry;

    // Only the frame thread writes and reads this, inside Pump, so it needs no Volatile of its own.
    private long _blocksMixed;

    /// <summary>A device that says what becomes of it to <paramref name="log"/>, or to nothing at all.</summary>
    protected SoundDevice(JsonLinesLogger? log = null) => _log = log;

    /// <summary>Whether a device is open and taking the mixer's samples.</summary>
    public bool Playing { get; private set; }

    /// <summary>
    /// How many stretches the device asked for samples the frame thread had not mixed yet, which is silence a
    /// player heard. One is counted however long the stretch lasted, as a starved music decoder is
    /// (<see cref="Mixer.Starvations"/>); zero over a run is what the engine is held to.
    /// </summary>
    public long Underruns => Volatile.Read(ref _underruns);

    /// <summary>How many sample frames those stretches came to in all.</summary>
    public long UnderrunFrames => Volatile.Read(ref _underrunFrames);

    /// <summary>
    /// Sample frames the device has taken and played, which is how a host or an agent sees that a device is
    /// really asking for sound rather than sitting there open.
    /// </summary>
    public long Played => Volatile.Read(ref _taken) / Mixer.Channels;

    /// <summary>
    /// Sample frames mixed and waiting for the device, which says how long a frame may stall before the
    /// device runs dry.
    /// </summary>
    public int Ahead => (int)((Volatile.Read(ref _mixed) - Volatile.Read(ref _taken)) / Mixer.Channels);

    /// <summary>
    /// Blocks of <see cref="BlockFrames"/> the frame thread has mixed for this device. A frame of a game at
    /// 144 fps mixes one or none, so this counting up over a run is how a host or an agent sees that the
    /// mixer is really being asked for sound rather than standing still (.claude/rules/visibility.md).
    /// </summary>
    public long BlocksMixed => _blocksMixed;

    /// <summary>
    /// Opens the machine's default playback device and starts it taking <paramref name="mixer"/>'s samples on
    /// a thread of its own. False when there is no device to open, which is not a failure: the game goes on,
    /// every call it makes to the mixer is accepted and refused the same way, and the log says once that
    /// there is no device.
    /// </summary>
    /// <exception cref="InvalidOperationException">This device is already playing a mixer.</exception>
    public bool Play(Mixer mixer)
    {
        ArgumentNullException.ThrowIfNull(mixer);
        ObjectDisposedException.ThrowIf(_closed, this);
        if (_mixer is not null)
        {
            throw new InvalidOperationException(
                "This sound device is already playing a mixer: one device plays one mixer for its whole life.");
        }

        _mixer = mixer;

        // Mixed before the device's thread can ask for anything, so the first thing it hears is the game's
        // sound rather than the silence of a ring nobody has filled yet.
        FillTheRing();

        Playing = OpenTheDevice();
        if (!Playing)
        {
            Said(NoDevice);
        }

        return Playing;
    }

    /// <summary>
    /// What a host calls once a frame, with how long the frame was in seconds: it picks up a device that has
    /// gone, moved or appeared and says so once, and mixes the next samples for the device to take. With no
    /// device at all it drops what a device would have taken over that time, so a sound plays out, ends and
    /// gives its voice back exactly as it would on one. Allocates nothing.
    /// </summary>
    /// <exception cref="InvalidOperationException">No mixer has been handed to this device.</exception>
    public void Pump(float seconds)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(seconds);
        ObjectDisposedException.ThrowIf(_closed, this);
        if (_mixer is null)
        {
            throw new InvalidOperationException(
                "This sound device has no mixer to play: hand it one with Play before pumping it.");
        }

        Follow(TheChange());

        if (!Playing)
        {
            TakeIntoNowhere((int)MathF.Round(seconds * Mixer.SampleRate));
        }

        FillTheRing();
    }

    /// <summary>Closes the device and leaves the mixer to whoever made it.</summary>
    public void Dispose()
    {
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Opens the machine's default playback device and starts it asking <see cref="Take"/> for samples on a
    /// thread of its own, in <see cref="Mixer.Channels"/> channels of 32-bit float at
    /// <see cref="Mixer.SampleRate"/>. False when the machine has no device to open.
    /// </summary>
    protected abstract bool OpenTheDevice();

    /// <summary>
    /// Stops the open device asking for samples and frees it, and does not return while its thread is still
    /// inside <see cref="Take"/>. Never called without an open device.
    /// </summary>
    protected abstract void CloseTheDevice();

    /// <summary>
    /// What has become of the device since the last ask, on the host's own thread. Asked once a frame,
    /// whether or not a device is open.
    /// </summary>
    protected abstract SoundDeviceChange TheChange();

    /// <summary>
    /// Fills <paramref name="samples"/> with the next samples waiting for the device, and with silence for
    /// any the frame thread has not mixed yet, which is an underrun. What the device's own thread calls, and
    /// all it may call: it allocates nothing, takes no lock and waits on nothing.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// <paramref name="samples"/> is not a whole number of sample frames. Half a frame taken now and half at
    /// the next ask would swap the channels over for the rest of the run.
    /// </exception>
    protected void Take(Span<float> samples)
    {
        if (samples.Length % Mixer.Channels != 0)
        {
            throw new ArgumentException(
                $"A device takes whole sample frames of {Mixer.Channels} samples, not {samples.Length} samples.",
                nameof(samples));
        }

        var mixed = Volatile.Read(ref _mixed);
        var taken = _taken;
        var ready = (int)Math.Min(samples.Length, mixed - taken);

        for (var at = 0; at < ready;)
        {
            var from = (int)((taken + at) % RingSamples);
            var run = Math.Min(ready - at, RingSamples - from);
            _ahead.AsSpan(from, run).CopyTo(samples[at..]);
            at += run;
        }

        Volatile.Write(ref _taken, taken + ready);
        if (ready == samples.Length)
        {
            _runningDry = false;
            return;
        }

        samples[ready..].Clear();
        Volatile.Write(ref _underrunFrames, _underrunFrames + ((samples.Length - ready) / Mixer.Channels));
        if (!_runningDry)
        {
            _runningDry = true;
            Volatile.Write(ref _underruns, _underruns + 1);
        }
    }

    /// <summary>Closes the device; override to free what a subclass of it holds.</summary>
    /// <param name="disposing">False when a finalizer is running, where nothing managed may be touched.</param>
    protected virtual void Dispose(bool disposing)
    {
        if (!disposing || _closed)
        {
            return;
        }

        _closed = true;
        if (Playing)
        {
            Playing = false;
            CloseTheDevice();
        }

        _mixer = null;
    }

    [LogMessage(LogLevel.Information, "No sound device to play on: the game goes on in silence")]
    private static partial void NoDevice(JsonLinesLogger log);

    [LogMessage(LogLevel.Information, "The sound device has gone; sound is playing on the machine's new default")]
    private static partial void PlayingOnTheNewDefault(JsonLinesLogger log);

    [LogMessage(LogLevel.Information, "A sound device has appeared; sound is playing on it again")]
    private static partial void PlayingOnTheOneThatAppeared(JsonLinesLogger log);

    // One line per change, which is what a host reading the log sees: the device went and the machine's
    // current default took over, or one turned up where there had been none. A change that leaves the machine
    // with no device at all says so with the line Play says it with, so a run with no sound reads the same
    // however it came to have none.
    private void Follow(SoundDeviceChange change)
    {
        switch (change)
        {
            case SoundDeviceChange.None:
                return;

            case SoundDeviceChange.Gone:
                if (Playing)
                {
                    Playing = false;
                    CloseTheDevice();
                }

                Playing = OpenTheDevice();
                Said(Playing ? PlayingOnTheNewDefault : NoDevice);
                return;

            case SoundDeviceChange.Appeared:
                if (Playing)
                {
                    return;
                }

                Playing = OpenTheDevice();
                if (Playing)
                {
                    Said(PlayingOnTheOneThatAppeared);
                }

                return;

            default:
                throw new ArgumentOutOfRangeException(
                    nameof(change), change, "No such change can have become of a sound device.");
        }
    }

    // A static method group becomes a delegate the compiler holds in a field of its own, so saying a line
    // this way allocates nothing (InputState.Say does the same).
    private void Said(Action<JsonLinesLogger> line)
    {
        if (_log is not null)
        {
            line(_log);
        }
    }

    // Mixes whole blocks until the ring is full. Only the frame thread runs this, and it is the only thing
    // that moves the mixer on, so the mixer belongs to the frame thread from first to last.
    private void FillTheRing()
    {
        while (Volatile.Read(ref _taken) + RingSamples - _mixed >= BlockFrames * Mixer.Channels)
        {
            var at = (int)(_mixed % RingSamples);
            _mixer!.Render(_ahead.AsSpan(at, BlockFrames * Mixer.Channels));
            Volatile.Write(ref _mixed, _mixed + (BlockFrames * Mixer.Channels));
            _blocksMixed++;
        }
    }

    // With no device, what a device would have taken over the frame is dropped, so the game's sound runs on
    // at the pace it would on one: a sound plays out and ends, a track is read, and nothing counts as an
    // underrun because nobody was listening.
    private void TakeIntoNowhere(int frames)
    {
        var samples = (long)frames * Mixer.Channels;
        _taken = Math.Min(_taken + samples, _mixed);
    }
}
