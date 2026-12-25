// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Audio;

// The mixer's half that remembers what it would not play: a bounded ring of the latest refusals and the
// total over the run, so an agent with no window and nobody listening reads why a sound it asked for is
// silent (.claude/rules/visibility.md; work/engine-audio/progress.md, T4). Its own file because Mixer.cs
// holds what a caller does to the mixer. The type's summary is in Mixer.cs.
public sealed partial class Mixer
{
    /// <summary>
    /// How many of the sounds it refused the mixer still holds the detail of. The total is counted for ever
    /// (<see cref="Refusals"/>); these are the latest, so a run that refuses thousands still says what the
    /// last ones were without growing (.claude/rules/visibility.md: output is bounded).
    /// </summary>
    public const int RefusalsRemembered = 64;

    // A ring of the latest refusals, written at (Refusals - 1) % its length: a refusal on the frame thread
    // writes one struct over the oldest and allocates nothing.
    private readonly SoundRefusal[] _refused = new SoundRefusal[RefusalsRemembered];

    // Said of the voice the limit turns away, so the sentence is written once here and never per refusal:
    // building one on the frame thread would allocate.
    private readonly string _voiceLimitReached;

    private long _refusals;

    /// <summary>How many sounds this mixer has refused over its whole life.</summary>
    public long Refusals => _refusals;

    /// <summary>How many of those it still holds the detail of, the latest first put last.</summary>
    public int RefusalsHeld => (int)Math.Min(_refusals, RefusalsRemembered);

    /// <summary>
    /// Which refusal, counted over the mixer's whole life, <see cref="RefusalAt"/> answers from 0: what a
    /// reader has to skip to page through them (<c>StateListing</c> says the same of a world's state).
    /// </summary>
    public long OldestRefusalHeld => _refusals - RefusalsHeld;

    /// <summary>
    /// The <paramref name="at"/>th refusal the mixer still holds, from 0 to <see cref="RefusalsHeld"/> less
    /// one, oldest first. The one at 0 is the <see cref="OldestRefusalHeld"/>th of the run.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">No refusal is held in that place.</exception>
    public SoundRefusal RefusalAt(int at)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(at);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(at, RefusalsHeld);

        return _refused[(int)((OldestRefusalHeld + at) % RefusalsRemembered)];
    }

    /// <summary>
    /// Remembers a sound somebody asked for and is not getting. <paramref name="reason"/> is a sentence that
    /// was already written, never one built here: a refusal on the frame thread allocates nothing.
    /// </summary>
    internal void Refuse(SoundRefused cause, NamespacedId sound, string reason) =>
        _refused[(int)(_refusals++ % RefusalsRemembered)] = new SoundRefusal(cause, sound, reason);
}
