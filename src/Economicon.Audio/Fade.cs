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

    /// <summary>Whether the voice is partway through a fade at all.</summary>
    public readonly bool Fading => _frames > 0;

    /// <summary>
    /// What the voice plays at right now against its own volume: one outside a fade, and between one and
    /// nothing inside it.
    /// </summary>
    public readonly float Gain => _frames == 0
        ? 1f
        : (_rising ? MathF.Cos(MathF.PI / 2f * _left / _frames) : MathF.Sin(MathF.PI / 2f * _left / _frames));

    /// <summary>Fades the voice out over <paramref name="frames"/> frames, after which it ends.</summary>
    public void Out(int frames)
    {
        _frames = frames;
        _left = frames;
        _rising = false;
    }

    /// <summary>
    /// Fades the voice in over <paramref name="frames"/> frames, after which it plays at its own volume.
    /// </summary>
    public void In(int frames)
    {
        _frames = frames;
        _left = frames;
        _rising = true;
    }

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
}
