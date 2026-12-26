// SPDX-License-Identifier: AGPL-3.0-only

namespace SampleScene.Run;

/// <summary>
/// What the playback of a scrubbing run is doing, as the run reports it with no window open: an agent reads
/// the recording that is open and where its playback stands without watching the scrubber panel
/// (.claude/rules/visibility.md). Nothing at all for a run that scrubs no recording.
/// </summary>
/// <param name="Recording">The run folder the recording open was read from, empty where none is.</param>
/// <param name="Tick">The last tick of it the playback has played, whose state its world holds.</param>
/// <param name="LastTick">The last tick the recording holds, which is the furthest a jump may ask for.</param>
/// <param name="GoingTo">The tick a jump is heading for, which a jump that has landed stands at.</param>
/// <param name="Jumping">Whether the playback has still to carry the order it was given.</param>
/// <param name="Stopped">Why it stopped short of the tick it was asked for, or null while nothing did.</param>
/// <param name="StoppedAt">The tick that stop is at.</param>
/// <param name="Refusal">What the last opening of a recording was refused with, or null where none was.</param>
/// <param name="Failure">
/// What the playback's own thread failed a jump with, or null while nothing failed it. A jump fails where it
/// plays, so a run whose playback stands stuck says why here and nowhere else.
/// </param>
internal readonly record struct ScrubbedRecording(
    string Recording,
    long Tick,
    long LastTick,
    long GoingTo,
    bool Jumping,
    string? Stopped,
    long StoppedAt,
    string? Refusal,
    string? Failure);
