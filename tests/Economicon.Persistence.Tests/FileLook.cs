// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.Globalization;
using System.Text;

namespace Economicon.Persistence.Tests;

/// <summary>
/// How a test looks at the bytes of a chunked file (a replay, a save): the hex of a stretch it can freeze,
/// the chunks after the head, and the snapshot section described by the parts that are the same on every
/// machine, since the compressed bytes themselves are the compressor's choice.
/// </summary>
internal static class FileLook
{
    /// <summary>What a snapshot's own chunk spends on its byte counts and hash before its bytes.</summary>
    internal const int SnapshotChunkHeaderBytes = sizeof(uint) + sizeof(uint) + sizeof(ulong);

    private const int BytesPerRow = 8;

    /// <summary>The bytes as rows of hex with their offsets, the form a golden freezes them in.</summary>
    internal static string Described(byte[] bytes)
    {
        var lines = new StringBuilder();
        for (var at = 0; at < bytes.Length; at += BytesPerRow)
        {
            var row = bytes.AsSpan(at, int.Min(BytesPerRow, bytes.Length - at));
            lines.Append(string.Create(CultureInfo.InvariantCulture, $"{at:x4}: "))
                .Append(string.Join(
                    ' ',
                    row.ToArray().Select(static one => one.ToString("x2", CultureInfo.InvariantCulture))))
                .Append('\n');
        }

        return lines.ToString();
    }

    /// <summary>The file's chunks, each as its kind and bytes, from the end of a head of this many bytes.</summary>
    internal static List<(byte Kind, byte[] Bytes)> ChunksIn(byte[] file, int headBytes)
    {
        var chunks = new List<(byte, byte[])>();
        var at = headBytes;
        while (at < file.Length)
        {
            var length = (int)BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(at + sizeof(byte)));
            var bytes = at + FileChunks.HeaderBytes;
            chunks.Add((file[at], file[bytes..(bytes + length)]));
            at = bytes + length;
        }

        return chunks;
    }

    /// <summary>The bytes of one section: its chunks of this file joined in the order they appear.</summary>
    internal static byte[] BytesOfKind(List<(byte Kind, byte[] Bytes)> chunks, byte kind) =>
        [.. chunks.Where(one => one.Kind == kind).SelectMany(static one => one.Bytes)];

    /// <summary>
    /// The snapshot section as a saved world's own form reads it: the form's version, then each chunk by its
    /// uncompressed bytes and their hash, which are the parts that are the same on every machine.
    /// </summary>
    internal static string DescribedSnapshot(byte[] snapshot)
    {
        var lines = new StringBuilder(string.Create(
            CultureInfo.InvariantCulture,
            $"snapshot section: form version {BinaryPrimitives.ReadUInt32LittleEndian(snapshot)}\n"));
        var at = sizeof(uint);
        while (at < snapshot.Length)
        {
            var uncompressed = BinaryPrimitives.ReadUInt32LittleEndian(snapshot.AsSpan(at));
            var compressed = BinaryPrimitives.ReadUInt32LittleEndian(snapshot.AsSpan(at + sizeof(uint)));
            var hash = BinaryPrimitives.ReadUInt64LittleEndian(snapshot.AsSpan(at + (2 * sizeof(uint))));
            lines.Append(string.Create(
                CultureInfo.InvariantCulture,
                $"  {(uncompressed == 0 ? "end marker" : "world chunk")}: {uncompressed} bytes, "
                + $"hash {hash:x16}\n"));
            at += SnapshotChunkHeaderBytes + (int)compressed;
        }

        return lines.ToString();
    }
}
