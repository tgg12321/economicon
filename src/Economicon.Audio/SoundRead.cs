// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Audio;

/// <summary>
/// What reading a sound file gave: its sound, or the reason the engine will not read it, never both. The
/// reason is a sentence about the file alone; the caller that found the file puts the pack and the path on
/// it (work/engine-audio/progress.md, T2).
/// </summary>
[StructLayout(LayoutKind.Auto)]
internal readonly record struct SoundRead(Sound Sound, string? Refusal)
{
    public static SoundRead Ok(Sound sound) => new(sound, null);

    public static SoundRead Refused(string reason) => new(default, reason);
}
