// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Platform;

/// <summary>
/// Which keys are in one set - held, pressed this frame, released this frame, or taken by the interface -
/// as one bit each. A frame clears a set and takes keys into it without allocating, and the whole set is
/// 32 bytes, so the sets a frame keeps stay in cache.
/// </summary>
/// <remarks>
/// An interface fills one of these to say which keys it is using over a frame
/// (<see cref="TakenInput.KeysTaken"/>). It keeps the set itself and clears it each frame: nothing it hands
/// the set to holds on to it past the call.
/// </remarks>
public sealed class KeySet
{
    private const int BitsPerWord = 64;

    // Enough words for every key Key names; the highest is Key.RightGui at 231.
    private const int WordCount = ((int)Key.RightGui / BitsPerWord) + 1;

    private readonly ulong[] _words = new ulong[WordCount];

    /// <summary>Whether any key at all is in the set.</summary>
    public bool Any => _words.AsSpan().ContainsAnyExcept(0UL);

    /// <summary>Takes a key into the set. A key no binding can name is taken into no set.</summary>
    public void Add(Key key)
    {
        if (IsAKey(key))
        {
            _words[(int)key / BitsPerWord] |= Bit(key);
        }
    }

    /// <summary>Takes a key back out of the set.</summary>
    public void Remove(Key key)
    {
        if (IsAKey(key))
        {
            _words[(int)key / BitsPerWord] &= ~Bit(key);
        }
    }

    /// <summary>Whether a key is in the set.</summary>
    public bool Contains(Key key) => IsAKey(key) && (_words[(int)key / BitsPerWord] & Bit(key)) != 0;

    /// <summary>Empties the set, which is what an interface does before saying what it took this frame.</summary>
    public void Clear() => Array.Clear(_words);

    /// <summary>
    /// Takes in every key a binding can name, which is how an interface says the whole keyboard is its own
    /// while a field is being typed in.
    /// </summary>
    public void AddEveryKey()
    {
        for (var key = (int)Key.Unknown + 1; key <= (int)Key.RightGui; key++)
        {
            _words[key / BitsPerWord] |= 1UL << (key % BitsPerWord);
        }
    }

    /// <summary>Takes in every key of another set, leaving that set as it is.</summary>
    internal void AddAllOf(KeySet other)
    {
        for (var word = 0; word < WordCount; word++)
        {
            _words[word] |= other._words[word];
        }
    }

    /// <summary>Takes out every key of another set, and of no set at all takes out nothing.</summary>
    internal void RemoveAllOf(KeySet? other)
    {
        if (other is null)
        {
            return;
        }

        for (var word = 0; word < WordCount; word++)
        {
            _words[word] &= ~other._words[word];
        }
    }

    /// <summary>Drops every key that is not in another set too, leaving that set as it is.</summary>
    internal void KeepOnlyThoseIn(KeySet other)
    {
        for (var word = 0; word < WordCount; word++)
        {
            _words[word] &= other._words[word];
        }
    }

    // A keyboard sends more than the keys Key names - its play/pause and browser buttons - and a game binds
    // none of those, so they are in no set: held, pressed and released all read false for them.
    private static bool IsAKey(Key key) => key > Key.Unknown && key <= Key.RightGui;

    private static ulong Bit(Key key) => 1UL << ((int)key % BitsPerWord);
}
