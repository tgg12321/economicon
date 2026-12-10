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
    // A sort key is sorted one byte at a time, so a counting pass has 256 digits and there are four of them.
    private const int BitsPerDigit = 8;
    private const int Digits = 1 << BitsPerDigit;
    private const int KeyBytes = sizeof(int);

    // The submissions' indices in the order they are drawn, and the buffer each counting pass moves them
    // through.
    private readonly int[] _order;
    private readonly int[] _ordering;

    // Where each pass's own run of them begins, with the end of the last pass's run at the end.
    private readonly int[] _passStarts = new int[SpriteQueue.PassCount + 1];

    private int _count;

    internal SpriteOrder(int spritesPerFrame)
    {
        _order = new int[spritesPerFrame];
        _ordering = new int[spritesPerFrame];
    }

    /// <summary>The frame's submissions, by their index, in the order the frame draws them.</summary>
    internal ReadOnlySpan<int> Drawn => _order.AsSpan(0, _count);

    /// <summary>
    /// Orders the frame's submissions. Every step is a stable counting pass, so the order a step was given
    /// survives into the next one.
    /// </summary>
    internal void Take(ReadOnlySpan<Submission> submissions)
    {
        _count = submissions.Length;
        for (var index = 0; index < _count; index++)
        {
            _order[index] = index;
        }

        BySortKey(submissions);
        ByPass(submissions);
    }

    /// <summary>Where one pass's own run of <see cref="Drawn"/> begins and ends.</summary>
    internal (int First, int End) Of(RenderPass pass) => (_passStarts[(int)pass], _passStarts[(int)pass + 1]);

    // One byte of a sort key, the highest one with its sign bit flipped so that negative keys are drawn
    // before positive ones rather than after them.
    private static int DigitOf(int sortKey, int shift, bool top)
    {
        var digit = (int)(((uint)sortKey >> shift) & (Digits - 1));
        return top ? digit ^ (Digits / 2) : digit;
    }

    // A least-significant-byte radix sort of the submissions by their sort key: four counting passes, no
    // comparison, and nothing allocated. Measured against a comparison sort at 100,000 sprites: 0.76 ms
    // against 8.2 ms (progress.md, T6).
    private void BySortKey(ReadOnlySpan<Submission> submissions)
    {
        Span<int> starts = stackalloc int[Digits];
        for (var pass = 0; pass < KeyBytes; pass++)
        {
            var shift = pass * BitsPerDigit;
            var top = pass == KeyBytes - 1;
            starts.Clear();
            for (var index = 0; index < _count; index++)
            {
                starts[DigitOf(submissions[_order[index]].Sprite.SortKey, shift, top)]++;
            }

            var running = 0;
            var busiest = 0;
            for (var digit = 0; digit < Digits; digit++)
            {
                var here = starts[digit];
                busiest = Math.Max(busiest, here);
                starts[digit] = running;
                running += here;
            }

            // Every key has this byte in common, so the pass would move nothing. A frame's keys are usually
            // a narrow range, and skipping the passes above it cut the sort from 0.68 ms to 0.38 ms at
            // 100,000 sprites over 8 keys (progress.md, T6).
            if (busiest == _count)
            {
                continue;
            }

            for (var index = 0; index < _count; index++)
            {
                var submission = _order[index];
                _ordering[starts[DigitOf(submissions[submission].Sprite.SortKey, shift, top)]++] = submission;
            }

            _ordering.AsSpan(0, _count).CopyTo(_order);
        }
    }

    // Each pass's own run of the frame's sprites, keeping the sort-key order within it.
    private void ByPass(ReadOnlySpan<Submission> submissions)
    {
        _passStarts.AsSpan().Clear();
        for (var index = 0; index < _count; index++)
        {
            _passStarts[(int)submissions[index].Pass + 1]++;
        }

        for (var pass = 1; pass <= SpriteQueue.PassCount; pass++)
        {
            _passStarts[pass] += _passStarts[pass - 1];
        }

        Span<int> next = stackalloc int[SpriteQueue.PassCount];
        for (var pass = 0; pass < SpriteQueue.PassCount; pass++)
        {
            next[pass] = _passStarts[pass];
        }

        for (var index = 0; index < _count; index++)
        {
            var submission = _order[index];
            _ordering[next[(int)submissions[submission].Pass]++] = submission;
        }

        _ordering.AsSpan(0, _count).CopyTo(_order);
    }
}
