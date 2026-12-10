// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// What reading one file of a pack gave: its bytes, or the one fault that stopped the read.
/// </summary>
/// <param name="Bytes">
/// The file's bytes, or empty when a fault stopped the read. Hand them to
/// <see cref="ContentReader.Read"/>, which keeps them rather than copying.
/// </param>
/// <param name="Error">The fault that stopped the read, or <see langword="null"/> when there was none.</param>
public readonly record struct PackFileResult(ReadOnlyMemory<byte> Bytes, ContentError? Error)
{
    /// <summary>Whether the file was read.</summary>
    public bool Ok => Error is null;
}
