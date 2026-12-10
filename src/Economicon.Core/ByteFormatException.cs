// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>
/// Bytes that are not the engine's byte format: input cut short, a value no writer produces, bytes left over,
/// or a write past the writer's limit. The one exception <see cref="ByteReader"/> throws for bad input, so a
/// loader can catch exactly this and report where the input went wrong.
/// </summary>
/// <param name="message">Where the bytes went wrong, what was being read or written, and why.</param>
/// <param name="offset">The byte the refused value starts at.</param>
/// <param name="what">What was being read or written.</param>
public sealed class ByteFormatException(string message, int offset, string what) : Exception(message)
{
    /// <summary>The byte the refused value starts at, counted from the start of the input or output.</summary>
    public int Offset { get; } = offset;

    /// <summary>
    /// What was being read or written: for a read, the name the caller gave and the kind of value, such as
    /// <c>Order.Price (Fixed64)</c>.
    /// </summary>
    public string What { get; } = what;
}
