// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Runtime.CompilerServices;
using Economicon.Audio;
using Economicon.Platform;

namespace Economicon.Host;

/// <summary>
/// The frame's sound: the mixer a game plays through and the device it goes out of, pumped once a frame.
/// </summary>
/// <remarks>
/// The simulation knows nothing of any of this. A game plays a sound from presentation code, in answer to
/// the events a tick published and the frame read back out of an <see cref="OutboundEvents{T}"/> buffer, and
/// nothing here is ever read back into a tick: a run with sound and the same run without reach the same
/// state hash (goal.md of engine-audio, *The simulation never knows*).
/// </remarks>
public sealed partial class GameHost
{
    // Whether a mixer was opened, as a value of no type of the audio assembly's: a host that makes no sound
    // never runs a line that names one, so a headless run loads no audio at all
    // (Economicon.Cli.WithoutAudio.Tests).
    private bool _sounding;

    // Whether this host was built with the platform's sound side started, which is what a device of its own
    // can be opened through.
    private readonly bool _playsSound;

    private Mixer? _mixer;
    private SoundDevice? _sound;
    private long _soundPumped;

    // The device this host opened itself, which it closes with the rest of what it owns. Null on a host a
    // game handed a device of its own: a caller's device stays the caller's.
    private SoundDevice? _ownDevice;

    /// <summary>
    /// Plays <paramref name="mixer"/> through <paramref name="device"/> from now on: every frame hands the
    /// device the next samples and reports what the sound did (<see cref="HostFrameReport.Sound"/>). False
    /// when the machine has no device to open, which is not a failure - the game goes on, the mixer runs at
    /// the same pace and the log says so once.
    /// </summary>
    /// <remarks>
    /// The device and the mixer stay the caller's to dispose, and the device goes before the mixer: a host
    /// plays what a game loaded and never owns a game's content.
    /// </remarks>
    /// <exception cref="InvalidOperationException">A mixer is already open on this host.</exception>
    public bool OpenSound(Mixer mixer, SoundDevice device)
    {
        RequireOwner();
        ArgumentNullException.ThrowIfNull(mixer);
        ArgumentNullException.ThrowIfNull(device);
        if (_sounding)
        {
            throw new InvalidOperationException(
                "A mixer is already open on this host: one host plays one mixer for its whole life.");
        }

        _mixer = mixer;
        _sound = device;
        _sounding = true;
        _soundPumped = Stopwatch.GetTimestamp();
        return device.Play(mixer);
    }

    /// <summary>
    /// The same, through the machine's own default playback device, which this host opens and closes. False
    /// when the machine has none to open, which is not a failure. This is what a game calls; the overload
    /// above is for a caller with a device of its own, such as a test or a bench.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// This host was not built to play sound, or a mixer is already open on it.
    /// </exception>
    public bool OpenSound(Mixer mixer)
    {
        RequireOwner();
        if (!_playsSound)
        {
            throw new InvalidOperationException(
                "This host was not built to play sound, so it has no device to open. Build it with "
                    + "playsSound set, or hand it a device of your own.");
        }

        return this.OpenTheMachinesOwnDevice(mixer);
    }

    // Its own method, never inlined, for the reason PumpTheSound is: the only line of the host that names
    // SDL's sound device sits behind a call a host making no sound never reaches.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private bool OpenTheMachinesOwnDevice(Mixer mixer)
    {
        var device = new SystemSoundDevice(_app, _logger);
        try
        {
            var playing = this.OpenSound(mixer, device);
            _ownDevice = device;
            return playing;
        }
        catch
        {
            device.Dispose();
            throw;
        }
    }

    // Closes the device this host opened itself, before the App whose SDL it was opened through goes
    // (GameHost.Release). A host a game handed a device to closes nothing: that device is the game's.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private void CloseWhateverDeviceItOpened() => _ownDevice?.Dispose();

    // Kept out of NextFrame's own body so that the frame of a host making no sound names no type of the
    // audio assembly, the way econ keeps the device out of a verb that plays nothing (AudioCommand).
    [MethodImpl(MethodImplOptions.NoInlining)]
    private void PumpTheSound()
    {
        // How long the last frame was, which is what a run with no device drops in place of a device taking
        // it. Measured here and not from the render report, because a host draws nothing on a frame it only
        // pumps and the sound must still run on at the pace it would on a device.
        var now = Stopwatch.GetTimestamp();
        var frame = Stopwatch.GetElapsedTime(_soundPumped, now);
        _soundPumped = now;
        _sound!.Pump((float)frame.TotalSeconds);
        Report.Sound = new SoundFrame(
            _mixer!.Playing,
            _mixer.Refusals,
            _sound.BlocksMixed,
            _sound.Played,
            _sound.Ahead,
            _sound.Underruns);
    }
}
