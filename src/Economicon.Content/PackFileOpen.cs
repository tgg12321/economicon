// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// What opening one file of a pack for reading gave: the open stream, or the one fault that stopped it.
/// Disposing this closes the stream, so a caller that got a fault can dispose it just the same.
/// </summary>
/// <param name="Stream">
/// The file open for reading, or <see langword="null"/> when a fault stopped it. The caller reads it
/// forwards and may seek it; how many bytes it holds at once is the reader's own business.
/// </param>
/// <param name="Error">The fault that stopped the read, or <see langword="null"/> when there was none.</param>
public readonly record struct PackFileOpen(Stream? Stream, ContentError? Error) : IDisposable
{
    /// <summary>Whether the file was opened.</summary>
    public bool Ok => Error is null;

    /// <summary>Closes the stream, if there is one.</summary>
    public void Dispose() => Stream?.Dispose();
}
