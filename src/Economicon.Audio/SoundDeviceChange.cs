// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Audio;

/// <summary>
/// What has become of the playback device a <see cref="SoundDevice"/> was playing on, as the system that
/// owns the device reports it once a frame (work/engine-audio/progress.md, T7).
/// </summary>
public enum SoundDeviceChange
{
    /// <summary>Nothing: the same device is still taking the samples.</summary>
    None,

    /// <summary>
    /// The system moved the samples to another device of its own accord - the machine's default changed, or
    /// the one being played on went and another took its place - and they are still being played. Nothing
    /// has to be opened.
    /// </summary>
    Moved,

    /// <summary>
    /// The device has gone and nothing is playing the samples. The machine's new default is opened at once;
    /// where there is none, the game goes on in silence until a device appears.
    /// </summary>
    Gone,

    /// <summary>A device has appeared where there was none, so the samples can be played again.</summary>
    Appeared,
}
