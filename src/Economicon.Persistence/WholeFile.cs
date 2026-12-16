// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Globalization;
using Economicon.Core;

namespace Economicon.Persistence;

/// <summary>
/// Reads a whole file of this namespace's own into memory under a caller's byte limit, for the formats a
/// reader walks as one span (a replay, a save) rather than chunk by chunk.
/// </summary>
internal static class WholeFile
{
    // The bytes one read of the input asks for while the file is copied in, the size a stream copies in by
    // default (System.IO.Stream.CopyTo). Internal for the fuzz test that takes this chunk out of the pool to
    // show a read is still measured within its bound without it (SaveBytesFuzzTests).
    internal const int CopyChunkBytes = 81920;

    /// <summary>
    /// Copies <paramref name="input"/> from where it stands to its end.
    /// </summary>
    /// <remarks>
    /// The bytes that arrive say where the read stops, never a length the stream reports: a stream that
    /// reports none, or reports it wrongly, gets no byte past the limit (design section 8). The limit is
    /// weighed here rather than when a section is read, so a file far over it is never held whole in memory.
    /// </remarks>
    /// <param name="input">Where the bytes are read from.</param>
    /// <param name="maxBytes">The most bytes the file may hold.</param>
    /// <param name="what">What the file is, for the refusal's message.</param>
    /// <param name="progress">
    /// What the bytes copied in are counted into as each read arrives, or null where nobody is watching the
    /// read go by.
    /// </param>
    /// <exception cref="ByteFormatException">The input holds more than <paramref name="maxBytes"/> bytes.</exception>
    internal static MemoryStream Of(Stream input, int maxBytes, string what, SaveProgressCounter? progress = null)
    {
        var reported = input.CanSeek ? input.Length : 0;
        var whole = new MemoryStream(reported > 0 && reported <= maxBytes ? (int)reported : 0);
        var chunk = ArrayPool<byte>.Shared.Rent(CopyChunkBytes);
        try
        {
            var total = 0L;
            int read;
            while ((read = input.Read(chunk, 0, chunk.Length)) > 0)
            {
                total += read;
                if (total > maxBytes)
                {
                    throw new ByteFormatException(
                        string.Create(
                            CultureInfo.InvariantCulture,
                            $"At byte {maxBytes}, reading {what}: it holds more bytes than this caller's "
                            + $"limit of {maxBytes} bytes."),
                        maxBytes,
                        what);
                }

                whole.Write(chunk, 0, read);
                progress?.Did(read);
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(chunk);
        }

        return whole;
    }
}
