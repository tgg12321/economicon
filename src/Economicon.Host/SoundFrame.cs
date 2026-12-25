// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Host;

/// <summary>
/// What the frame's sound did, as the frame report carries it: numbers alone, so a reader of a frame sees
/// whether a game is making sound without opening the mixer (.claude/rules/visibility.md). Absent from a
/// report of a host no mixer was opened on.
/// </summary>
/// <param name="VoicesPlaying">Voices the mixer is playing, music among them.</param>
/// <param name="VoicesRefused">Sounds the run has turned away in all, a voice limit or a bad file alike.</param>
/// <param name="BlocksMixed">Blocks of samples the frame thread has mixed for the device, over the run.</param>
/// <param name="FramesPlayed">Sample frames the device has taken and played.</param>
/// <param name="FramesAhead">Sample frames mixed and waiting, which is how long a frame may stall.</param>
/// <param name="Underruns">Stretches the device asked for samples that were not mixed yet: silence heard.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct SoundFrame(
    int VoicesPlaying,
    long VoicesRefused,
    long BlocksMixed,
    long FramesPlayed,
    int FramesAhead,
    long Underruns);
