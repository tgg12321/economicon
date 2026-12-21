// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Platform;

/// <summary>
/// Which keys are in one set - held, pressed this frame or released this frame - as one bit each. A frame
/// clears a set and takes keys into it without allocating, and the whole set is 32 bytes, so the three sets
/// a frame keeps stay in cache.
/// </summary>
internal sealed class KeySet
{
    private const int BitsPerWord = 64;

    // Enough words for every key Key names; the highest is Key.RightGui at 231.
    private const int WordCount = ((int)Key.RightGui / BitsPerWord) + 1;

    private readonly ulong[] _words = new ulong[WordCount];

    public void Add(Key key)
    {
        if (IsAKey(key))
        {
            _words[(int)key / BitsPerWord] |= Bit(key);
        }
    }

    public void Remove(Key key)
    {
        if (IsAKey(key))
        {
            _words[(int)key / BitsPerWord] &= ~Bit(key);
        }
    }

    public bool Contains(Key key) => IsAKey(key) && (_words[(int)key / BitsPerWord] & Bit(key)) != 0;

    public bool Any => _words.AsSpan().ContainsAnyExcept(0UL);

    public void Clear() => Array.Clear(_words);

    /// <summary>Takes in every key of another set, leaving that set as it is.</summary>
    public void AddAllOf(KeySet other)
    {
        for (var word = 0; word < WordCount; word++)
        {
            _words[word] |= other._words[word];
        }
    }

    // A keyboard sends more than the keys Key names - its play/pause and browser buttons - and a game binds
    // none of those, so they are in no set: held, pressed and released all read false for them.
    private static bool IsAKey(Key key) => key > Key.Unknown && key <= Key.RightGui;

    private static ulong Bit(Key key) => 1UL << ((int)key % BitsPerWord);
}
