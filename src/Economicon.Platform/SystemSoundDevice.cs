// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Economicon.Audio;
using Economicon.Core;
using SDL;
using static SDL.SDL3;

namespace Economicon.Platform;

/// <summary>
/// The machine's own playback device, through SDL3 (design sections 10 and 11). It opens the system's default
/// device, so the system moves the sound to whatever the player makes default without the game being asked,
/// and it asks the mixer's handover for samples on SDL's own audio thread: the callback copies and does
/// nothing else (work/engine-audio/progress.md, T7).
/// </summary>
/// <remarks>
/// The App it is created through must have been created with <c>playSound</c>, which starts SDL's audio
/// subsystem. Audio device events reach it through an SDL event watch rather than through the frame's event
/// pump, so it picks a device up whether or not a host pumps events and whichever order it pumps them in.
/// </remarks>
public sealed unsafe class SystemSoundDevice : SoundDevice
{
    // SDL asks for a number of bytes at a time; samples are taken from the handover into this and put into
    // the stream, a block at a time, so the callback allocates nothing however much SDL asks for.
    private readonly float[] _block = new float[BlockFrames * Mixer.Channels];

    private readonly App _app;

    // How this instance is found again from SDL's own callbacks, which carry a pointer and not an object.
    private GCHandle _self;

    private SDL_AudioStream* _stream;

    // Set by the event watch, which SDL may call on a thread of its own, and read and cleared by the frame.
    private int _removed;
    private int _added;

    /// <summary>
    /// A device on the machine's default playback endpoint, through <paramref name="app"/>'s SDL. Nothing is
    /// opened until the mixer is handed over with <see cref="SoundDevice.Play"/>.
    /// </summary>
    /// <param name="app">The App whose SDL takes the sound. It must have been created with <c>playSound</c>.</param>
    /// <param name="log">Where it says what becomes of the device, or null for one that says nothing.</param>
    /// <exception cref="PlatformException"><paramref name="app"/> started no audio subsystem.</exception>
    public SystemSoundDevice(App app, JsonLinesLogger? log = null)
        : base(log)
    {
        ArgumentNullException.ThrowIfNull(app);
        app.RequireOwningThread(nameof(SystemSoundDevice));
        if (SDL_GetCurrentAudioDriver() is null)
        {
            throw new PlatformException(
                "This App started no audio subsystem, so it can play no sound: create it with playSound.");
        }

        _app = app;
        _self = GCHandle.Alloc(this);
        SDL_AddEventWatch(&Watched, GCHandle.ToIntPtr(_self));
    }

    /// <summary>SDL's name for the backend the sound goes out through: wasapi, coreaudio, dummy and so on.</summary>
    public static string? Backend => SDL_GetCurrentAudioDriver();

    /// <inheritdoc/>
    protected override bool OpenTheDevice()
    {
        _app.RequireOwningThread(nameof(SystemSoundDevice));

        var wanted = new SDL_AudioSpec
        {
            format = SDL_AUDIO_F32,
            channels = Mixer.Channels,
            freq = Mixer.SampleRate,
        };

        // The default endpoint rather than a named device, which is what lets SDL move the sound to the one
        // the player makes default. SDL converts the mixer's format to whatever the hardware takes.
        _stream = SDL_OpenAudioDeviceStream(
            SDL_AUDIO_DEVICE_DEFAULT_PLAYBACK, &wanted, &Asked, GCHandle.ToIntPtr(_self));
        if (_stream is null)
        {
            return false;
        }

        // SDL opens a device paused, so nothing is heard until this.
        if (SDL_ResumeAudioStreamDevice(_stream))
        {
            return true;
        }

        SDL_DestroyAudioStream(_stream);
        _stream = null;
        return false;
    }

    /// <inheritdoc/>
    protected override void CloseTheDevice()
    {
        // Destroying the stream unbinds it from its device and does not return while the callback is still
        // in, so nothing of SDL's asks for a sample after this (SDL_DestroyAudioStream).
        if (_stream is not null)
        {
            SDL_DestroyAudioStream(_stream);
            _stream = null;
        }
    }

    /// <inheritdoc/>
    protected override SoundDeviceChange TheChange()
    {
        _app.RequireOwningThread(nameof(SystemSoundDevice));

        // A device pulled out is answered by opening the machine's current default again, whether or not SDL
        // would have moved the sound by itself: that lands on the right device in either case, and the
        // handover still holds what was mixed, so what the player misses is only what SDL had already taken.
        if (Interlocked.Exchange(ref _removed, 0) != 0)
        {
            _ = Interlocked.Exchange(ref _added, 0);
            return SoundDeviceChange.Gone;
        }

        return Interlocked.Exchange(ref _added, 0) != 0 && !Playing
            ? SoundDeviceChange.Appeared
            : SoundDeviceChange.None;
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && _self.IsAllocated)
        {
            SDL_RemoveEventWatch(&Watched, GCHandle.ToIntPtr(_self));
            _self.Free();
        }
    }

    // SDL's get-more-data callback, on SDL's own audio thread. It copies samples the frame thread has already
    // mixed and does nothing else: no lock, no allocation and no wait on the game.
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void Asked(IntPtr userdata, SDL_AudioStream* stream, int additional, int total)
    {
        if (GCHandle.FromIntPtr(userdata).Target is SystemSoundDevice device)
        {
            device.Feed(stream, additional);
        }
    }

    // Called as an audio device event is put on SDL's queue, before anything polls it, so the device is
    // noticed whether or not the host pumps events. A watch's answer is ignored (SDL_AddEventWatch).
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static SDLBool Watched(IntPtr userdata, SDL_Event* waiting)
    {
        var what = (SDL_EventType)waiting->type;
        if (what is SDL_EventType.SDL_EVENT_AUDIO_DEVICE_ADDED or SDL_EventType.SDL_EVENT_AUDIO_DEVICE_REMOVED
            && !waiting->adevice.recording
            && GCHandle.FromIntPtr(userdata).Target is SystemSoundDevice device)
        {
            device.Noted(what);
        }

        return true;
    }

    private void Noted(SDL_EventType what) =>
        Interlocked.Exchange(
            ref what == SDL_EventType.SDL_EVENT_AUDIO_DEVICE_REMOVED ? ref _removed : ref _added, 1);

    private void Feed(SDL_AudioStream* stream, int bytes)
    {
        while (bytes >= sizeof(float) * Mixer.Channels)
        {
            // Whole sample frames only: half a frame put now and half at the next ask would swap the channels
            // over for the rest of the run.
            var frames = Math.Min(bytes / (sizeof(float) * Mixer.Channels), BlockFrames);
            var samples = frames * Mixer.Channels;
            Take(_block.AsSpan(0, samples));
            fixed (float* at = _block)
            {
                SDL_PutAudioStreamData(stream, (IntPtr)at, samples * sizeof(float));
            }

            bytes -= samples * sizeof(float);
        }
    }
}
