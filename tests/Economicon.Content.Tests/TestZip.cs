// SPDX-License-Identifier: AGPL-3.0-only

using System.IO.Compression;
using System.Text;

namespace Economicon.Content.Tests;

/// <summary>
/// Builds the bytes of a zip archive for one test, and the hostile variants a pack reader must survive.
/// Every archive is made here from its bytes rather than committed, so nothing a checkout does to a file can
/// change what a byte-for-byte test reads (goal, *Line ends in test files*).
/// </summary>
internal static class TestZip
{
    /// <summary>An archive of the given files, each packed as a well-behaved tool would pack it.</summary>
    public static byte[] Of(params (string Path, byte[] Bytes)[] files) =>
        Build(CompressionLevel.Optimal, files);

    /// <summary>The same, with text files.</summary>
    public static byte[] OfText(params (string Path, string Text)[] files) =>
        Of([.. files.Select(file => (file.Path, Encoding.UTF8.GetBytes(file.Text)))]);

    /// <summary>
    /// An archive whose entries are not compressed at all, so the bytes it holds are the bytes it unpacks
    /// to: how a test reaches a size limit without the compression ratio deciding first.
    /// </summary>
    public static byte[] StoredOf(params (string Path, byte[] Bytes)[] files) =>
        Build(CompressionLevel.NoCompression, files);

    /// <summary>An archive with these entry names, each holding an empty JSON object.</summary>
    public static byte[] OfNames(params string[] names) =>
        Of([.. names.Select(name => (name, Encoding.UTF8.GetBytes("{}")))]);

    /// <summary>
    /// The same archive with both of a one-entry archive's headers saying the entry unpacks to
    /// <paramref name="declared"/> bytes, whatever it really holds.
    /// </summary>
    public static byte[] DeclaringUnpackedSize(byte[] archive, uint declared)
    {
        var changed = (byte[])archive.Clone();
        var central = Find(changed, [0x50, 0x4B, 0x01, 0x02]);

        // The uncompressed size sits 22 bytes into a local file header and 24 into a central directory
        // record (the ZIP format's field tables).
        BitConverter.GetBytes(declared).CopyTo(changed, 22);
        BitConverter.GetBytes(declared).CopyTo(changed, central + 24);
        return changed;
    }

    /// <summary>The same archive with an entry's packed bytes replaced by bytes no decompressor accepts.</summary>
    public static byte[] WithBrokenPackedBytes(byte[] archive, string entryName)
    {
        var changed = (byte[])archive.Clone();

        // A local file header is 30 bytes plus the name, so the entry's packed bytes start right after it.
        var data = 30 + Encoding.UTF8.GetByteCount(entryName);
        for (var i = data; i < data + 64 && i < changed.Length; i++)
        {
            changed[i] = 0xFF;
        }

        return changed;
    }

    /// <summary>The first half of an archive: the end-of-central-directory record is gone with the rest.</summary>
    public static byte[] TruncatedToHalf(byte[] archive) => archive[..(archive.Length / 2)];

    /// <summary>An archive holding <paramref name="count"/> tiny entries.</summary>
    public static byte[] OfManyEntries(int count) =>
        OfNames([.. Enumerable.Range(0, count).Select(index => $"defs/f{index:D5}.json")]);

    /// <summary>
    /// Bytes no compressor can shrink, from a fixed sequence so every run of a test packs the same archive:
    /// how a test reaches a size limit without the compression ratio deciding first.
    /// </summary>
    public static byte[] Incompressible(int length)
    {
        // xorshift64, which spreads the bits well enough that deflate keeps the bytes as they are.
        var bytes = new byte[length];
        var state = 0x9E3779B97F4A7C15UL;
        for (var i = 0; i < length; i++)
        {
            state ^= state << 13;
            state ^= state >> 7;
            state ^= state << 17;
            bytes[i] = (byte)(state >> 56);
        }

        return bytes;
    }

    private static byte[] Build(CompressionLevel level, (string Path, byte[] Bytes)[] files)
    {
        var buffer = new MemoryStream();
        using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var file in files)
            {
                using var entry = archive.CreateEntry(file.Path, level).Open();
                entry.Write(file.Bytes);
            }
        }

        return buffer.ToArray();
    }

    private static int Find(byte[] bytes, byte[] signature)
    {
        for (var i = 0; i <= bytes.Length - signature.Length; i++)
        {
            if (bytes.AsSpan(i, signature.Length).SequenceEqual(signature))
            {
                return i;
            }
        }

        throw new InvalidOperationException("the archive this test built holds no central directory record");
    }
}
