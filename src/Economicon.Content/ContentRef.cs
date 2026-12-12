// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// What a world's state points at content by: one dense content ID, the number a load gives a def, with
/// nothing beside it naming the def's kind (design section 4.3 - there is one dense-ID space over every
/// def). A reference means nothing outside the run that assigned it: a snapshot carries the ID table that
/// maps the number back to <c>pack:name</c>.
/// </summary>
/// <remarks>
/// Eight bytes, so a reference sits in a table store column, an entity component or a <see cref="ByteFormatAttribute"/>
/// struct beside the other values of a world, all of which are eight bytes wide
/// (work/m2-snapshots/progress.md, T2). Its byte form is the number it holds, little-endian: the dense ID
/// plus one, so the zero bytes a new column or a new component starts out as point at no content and not at
/// the first def. Every one of the eight bytes' values is a reference; those outside a dense ID's range
/// point at no content, so bytes from a save or a peer can never be read as a def slot that is not there.
/// </remarks>
[ByteFormat]
[StructLayout(LayoutKind.Sequential)]
public readonly partial struct ContentRef : IEquatable<ContentRef>
{
    /// <summary>The <see cref="DenseId"/> of a reference that points at no content.</summary>
    public const int NoContent = -1;

    // The dense ID plus one. Private, because the number a caller means is the dense ID: the shift is how
    // zero bytes come to mean no content, and nothing outside has to know it.
    private long OneMoreThanTheDenseId { get; init; }

    /// <summary>A reference that points at no content: the value of a reference nobody has set.</summary>
    public static ContentRef None => default;

    /// <summary>Whether the reference points at content at all.</summary>
    public bool HasContent => (ulong)(OneMoreThanTheDenseId - 1) <= int.MaxValue;

    /// <summary>
    /// The dense ID of the content the reference points at, or <see cref="NoContent"/> when it points at
    /// none.
    /// </summary>
    public int DenseId => HasContent ? (int)(OneMoreThanTheDenseId - 1) : NoContent;

    /// <summary>The reference to the content a load gave the dense ID <paramref name="denseId"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="denseId"/> is negative; <see cref="None"/> is how a reference points at no content.
    /// </exception>
    public static ContentRef Of(int denseId)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(denseId);
        return new ContentRef { OneMoreThanTheDenseId = denseId + 1L };
    }

    /// <summary>
    /// Whether both references hold the same number. Two references that point at no content by different
    /// bytes are not equal: a world's state is its bytes, and equal state is equal bytes.
    /// </summary>
    public bool Equals(ContentRef other) => OneMoreThanTheDenseId == other.OneMoreThanTheDenseId;

    public override bool Equals(object? obj) => obj is ContentRef other && Equals(other);

    public override int GetHashCode() => OneMoreThanTheDenseId.GetHashCode();

    /// <summary>What the reference points at, for a message or a log line.</summary>
    public override string ToString() =>
        HasContent ? FormattableString.Invariant($"content {DenseId}") : "no content";

    public static bool operator ==(ContentRef left, ContentRef right) => left.Equals(right);

    public static bool operator !=(ContentRef left, ContentRef right) => !left.Equals(right);
}
