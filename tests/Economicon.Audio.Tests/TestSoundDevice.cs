// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Audio.Tests;

/// <summary>
/// A playback device a test owns: it opens when the test says there is one to open, reports the change the
/// test gives it, and takes samples only when the test asks it to. Everything about a device a game or an
/// agent would notice - the log lines, the handover of samples, the underruns, the game going on with no
/// device - is the engine's own and runs here exactly as it does on the machine's device
/// (work/engine-audio/progress.md, T7).
/// </summary>
internal sealed class TestSoundDevice(JsonLinesLogger? log = null, bool aDeviceToOpen = true)
    : SoundDevice(log)
{
    private SoundDeviceChange _change;

    /// <summary>Whether there is a device for the next open to find.</summary>
    public bool ADeviceToOpen { get; set; } = aDeviceToOpen;

    /// <summary>How many times a device has been opened through this one.</summary>
    public int Opens { get; private set; }

    /// <summary>How many times one has been closed.</summary>
    public int Closes { get; private set; }

    /// <summary>Held by the device's thread while it is inside the callback, so a test can keep it there.</summary>
    public ManualResetEventSlim LetTheCallbackGo { get; } = new(initialState: true);

    /// <summary>Signalled by the device's thread as it enters the callback.</summary>
    public ManualResetEventSlim TheCallbackIsIn { get; } = new(initialState: false);

    /// <summary>What the next <see cref="SoundDevice.Pump"/> is told has become of the device.</summary>
    public void Report(SoundDeviceChange change) => _change = change;

    /// <summary>
    /// What the device's own thread does: takes <paramref name="samples"/>.Length samples of the mix, and
    /// waits inside the callback while a test holds it there.
    /// </summary>
    public void TheCallback(Span<float> samples)
    {
        Take(samples);
        TheCallbackIsIn.Set();
        LetTheCallbackGo.Wait();
    }

    protected override bool OpenTheDevice()
    {
        if (!ADeviceToOpen)
        {
            return false;
        }

        Opens++;
        return true;
    }

    protected override void CloseTheDevice() => Closes++;

    protected override SoundDeviceChange TheChange()
    {
        var change = _change;
        _change = SoundDeviceChange.None;
        return change;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            LetTheCallbackGo.Dispose();
            TheCallbackIsIn.Dispose();
        }
    }
}
