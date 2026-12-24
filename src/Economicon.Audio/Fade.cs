// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Audio;

/// <summary>
/// How far through a fade a voice is, and what that leaves it playing at. A fade out ends the voice when it
/// runs out; a fade in leaves it playing at its own volume. Both follow the quarter cosine
/// (work/engine-audio/progress.md, T2), so a fade out and a fade in of the same length started together hold
/// their power steady between them: that is what a cross-fade is made of.
/// </summary>
[StructLayout(LayoutKind.Auto)]
internal struct Fade
{
    private int _frames;
    private int _left;
    private bool _rising;

    /// <summary>Whether the voice is partway through a fade that ends it when it runs out.</summary>
    public readonly bool FadingOut => _frames > 0 && !_rising;

    /// <summary>
    /// What the voice plays at right now against its own volume: one outside a fade, and between one and
    /// nothing inside it.
    /// </summary>
    public readonly float Gain => _frames == 0 ? 1f : MathF.Sin(MathF.PI / 2f * Place);

    // Where the voice stands on the quarter turn, from nothing at zero to its own volume at one. A fade out
    // counts down to nothing and a fade in counts up from it, so both are read the same way here: that is
    // what lets a fade starting over another carry its gain on (Start).
    private readonly float Place => _rising ? 1f - ((float)_left / _frames) : (float)_left / _frames;

    /// <summary>Fades the voice out over <paramref name="frames"/> frames, after which it ends.</summary>
    public void Out(int frames) => Start(frames, rising: false);

    /// <summary>
    /// Fades the voice in over <paramref name="frames"/> frames, after which it plays at its own volume.
    /// </summary>
    public void In(int frames) => Start(frames, rising: true);

    /// <summary>
    /// Turns a fade out around, so the voice rises back to its own volume with no step in its samples: what
    /// a track a caller comes back to does. The climb is shorter than the fall, because the length handed to
    /// <see cref="In"/> is already cut to the part of the fade that has run and <see cref="Start"/> cuts it
    /// again by the part of the climb that is left (progress.md, adversary round 2). Only of a voice that
    /// <see cref="FadingOut"/> (work/engine-audio/progress.md, T11).
    /// </summary>
    public void BackUp() => In((int)MathF.Round(_frames * (1f - Place)));

    /// <summary>
    /// Steps the fade on by one frame and answers whether the voice plays on. The last frame of a fade out
    /// is silent, so a voice that fades out never ends on a step down from whatever it was still sounding
    /// at; the frame after that is where it ends.
    /// </summary>
    public bool Stepped()
    {
        if (_frames == 0)
        {
            return true;
        }

        if (_left == 0)
        {
            if (!_rising)
            {
                return false;
            }

            // A fade in that has run out is over: the voice plays at its own volume from here, and nothing
            // of the fade is weighed again.
            _frames = 0;
            return true;
        }

        _left--;
        return true;
    }

    // A fade that starts over one already running starts at the gain the voice has reached, so a track a
    // caller comes back to, and one it turns away from part way up, have no step in their samples. A voice
    // with no fade running is at its own volume, which is where a fade out starts and what a fade in has the
    // whole way to climb to.
    private void Start(int frames, bool rising)
    {
        var place = _frames == 0 ? (rising ? 0f : 1f) : Place;
        _frames = frames;
        _left = (int)MathF.Round(frames * (rising ? 1f - place : place));
        _rising = rising;
    }
}
