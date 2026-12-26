// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace Economicon.UI;

/// <summary>
/// The words one cell of a bound row says, carried in the row itself. A row a table reads is a plain struct
/// copied as bytes, so it can hold no string: this carries the characters inline instead, as many as a cell
/// of a table shows and no more, so a name content gives reaches a column of text without a string per frame
/// and without the row holding an identity something else would have to word.
/// </summary>
/// <remarks>
/// A name longer than a cell shows is cut when it is said, not when it is drawn, so it can never overrun the
/// cell beside it. Two of these compare by their characters, so a row whose name changed reads as moved.
/// </remarks>
public readonly struct CellWords : IEquatable<CellWords>
{
    private readonly CellCharacters _characters;
    private readonly int _length;

    private CellWords(ReadOnlySpan<char> name)
    {
        _length = int.Min(name.Length, CellText.CharactersPerCell);
        name[.._length].CopyTo(_characters);
    }

    /// <summary>How many characters a cell says, which is what a cell of a table shows.</summary>
    public static int CharactersPerCell => CellText.CharactersPerCell;

    /// <summary>
    /// The characters the cell says, which are the first <see cref="CharactersPerCell"/> of
    /// <paramref name="name"/> where it is longer than that.
    /// </summary>
    public static CellWords Of(ReadOnlySpan<char> name) => new(name);

    /// <summary>The characters said, which live in the row this cell belongs to.</summary>
    [UnscopedRef]
    public ReadOnlySpan<char> Characters => ((ReadOnlySpan<char>)_characters)[.._length];

    public static bool operator ==(CellWords left, CellWords right) => left.Equals(right);

    public static bool operator !=(CellWords left, CellWords right) => !left.Equals(right);

    /// <summary>Whether both say the same characters. The room past them is never read.</summary>
    public bool Equals(CellWords other) => Characters.SequenceEqual(other.Characters);

    /// <inheritdoc/>
    public override bool Equals([NotNullWhen(true)] object? obj) => obj is CellWords other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => string.GetHashCode(Characters, StringComparison.Ordinal);

    /// <inheritdoc/>
    public override string ToString() => new(Characters);

    /// <summary>The room a cell's characters live in, one cell's worth laid out inside the row.</summary>
    [InlineArray(CellText.CharactersPerCell)]
    private struct CellCharacters
    {
        private char _first;
    }
}
