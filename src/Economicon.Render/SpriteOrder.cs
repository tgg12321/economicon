// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Render;

/// <summary>
/// The order a frame draws its sprites in: its passes in the order <see cref="RenderPass"/> declares them,
/// and within a pass the sprites from the lowest sort key to the highest, equal keys in the order they were
/// given. Its buffers are made once, at the size whoever created the renderer asked for, so ordering a
/// frame's sprites allocates nothing (work/m4-render-core/progress.md, T6).
/// </summary>
internal sealed class SpriteOrder
{
    // A sort key is sorted one byte at a time, so a counting pass has 256 digits.
    private const int BitsPerDigit = 8;
    private const int Digits = 1 << BitsPerDigit;

    // A key carries the pass above the sort key (SpriteQueue.KeyOf), so one sort puts the passes in order and
    // the sprites in order within each pass: four bytes of sort key and one of pass.
    private const int KeyBytes = sizeof(int) + 1;

    // The sprites' indices in the order they are drawn, and the buffer each counting pass moves them through.
    // A moving pass swaps the two rather than copying one onto the other, so which array holds the order is
    // whatever the last moving pass left (progress.md, T16).
    private int[] _order;
    private int[] _ordering;

    // Where each pass's own run of them begins, with the end of the last pass's run at the end.
    private readonly int[] _passStarts = new int[SpriteQueue.PassCount + 1];

    private int _count;

    internal SpriteOrder(int spritesPerFrame)
    {
        _order = new int[spritesPerFrame];
        _ordering = new int[spritesPerFrame];
    }

    /// <summary>The frame's sprites, by their index, in the order the frame draws them.</summary>
    internal ReadOnlySpan<int> Drawn => _order.AsSpan(0, _count);

    /// <summary>
    /// Orders the frame's sprites by their keys. Every step is a stable counting pass, so the order a step
    /// was given survives into the next one and sprites of equal keys keep the order they were given.
    /// </summary>
    /// <param name="keys">One key per sprite, in the order the frame was given them.</param>
    /// <param name="spritesPerPass">
    /// How many of them each pass holds, counted as they were given. A key's pass is its highest byte, so the
    /// sort leaves each pass's sprites in one run and these counts are where those runs begin.
    /// </param>
    internal void Take(ReadOnlySpan<ulong> keys, ReadOnlySpan<int> spritesPerPass)
    {
        _count = keys.Length;
        BySortKey(keys);

        _passStarts[0] = 0;
        for (var pass = 0; pass < SpriteQueue.PassCount; pass++)
        {
            _passStarts[pass + 1] = _passStarts[pass] + spritesPerPass[pass];
        }
    }

    /// <summary>Where one pass's own run of <see cref="Drawn"/> begins and ends.</summary>
    internal (int First, int End) Of(RenderPass pass) => (_passStarts[(int)pass], _passStarts[(int)pass + 1]);

    private static int DigitOf(ulong key, int shift) => (int)((key >> shift) & (Digits - 1));

    // A least-significant-byte radix sort of the sprites by their keys: five counting passes, no comparison,
    // and nothing allocated. Measured against a comparison sort at 100,000 sprites: 0.76 ms against 8.2 ms
    // (progress.md, T6). The keys are read from an array of their own rather than from the sprites, so a
    // counting pass walks 8 bytes a sprite instead of chasing one field of a 56-byte record (progress.md, T8).
    //
    // Every byte's digits are counted in the one walk that numbers the sprites, because a histogram does not
    // depend on the order its items are in: a byte the keys have in common then costs nothing instead of its
    // own walk over them. Measured over a frame-load frame's 130,130 keys, which move in two of the five
    // bytes: 0.89 ms against 0.74 ms (progress.md, T16).
    private void BySortKey(ReadOnlySpan<ulong> keys)
    {
        Span<int> starts = stackalloc int[KeyBytes * Digits];
        starts.Clear();
        for (var index = 0; index < _count; index++)
        {
            var key = keys[index];
            _order[index] = index;
            for (var pass = 0; pass < KeyBytes; pass++)
            {
                starts[(pass * Digits) + DigitOf(key, pass * BitsPerDigit)]++;
            }
        }

        for (var pass = 0; pass < KeyBytes; pass++)
        {
            var digits = starts.Slice(pass * Digits, Digits);
            var running = 0;
            var busiest = 0;
            for (var digit = 0; digit < Digits; digit++)
            {
                var here = digits[digit];
                busiest = Math.Max(busiest, here);
                digits[digit] = running;
                running += here;
            }

            // Every key has this byte in common, so the pass would move nothing. A frame's keys are usually
            // a narrow range, and skipping the passes above it cut the sort from 0.68 ms to 0.38 ms at
            // 100,000 sprites over 8 keys (progress.md, T6).
            if (busiest == _count)
            {
                continue;
            }

            var shift = pass * BitsPerDigit;
            for (var index = 0; index < _count; index++)
            {
                var sprite = _order[index];
                _ordering[digits[DigitOf(keys[sprite], shift)]++] = sprite;
            }

            (_order, _ordering) = (_ordering, _order);
        }
    }
}
