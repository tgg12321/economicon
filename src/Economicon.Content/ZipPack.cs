// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Globalization;
using System.IO.Compression;

namespace Economicon.Content;

/// <summary>
/// A pack held as a zip archive, read where it lies: no entry is ever written to disk (goal, *Approach*),
/// and the same pack as a folder (<see cref="FolderPack"/>) gives the same list and the same bytes. An
/// archive a player shared is untrusted input, so every limit is counted on the bytes that actually arrive
/// and nothing an archive declares about itself decides whether a read goes on (design section 8).
/// </summary>
public sealed class ZipPack : ContentPack
{
    private readonly ZipArchive _archive;
    private readonly CountedStream _source;
    private readonly Dictionary<string, long> _unpackedByPath;

    private long _unpackedTotal;

    private ZipPack(
        string pack,
        ImmutableArray<string> files,
        ContentLimits limits,
        ZipArchive archive,
        CountedStream source)
        : base(pack, files, limits)
    {
        _archive = archive;
        _source = source;
        _unpackedByPath = new Dictionary<string, long>(files.Length, StringComparer.Ordinal);
    }

    /// <summary>Opens the archive at <paramref name="path"/> as the pack with ID <paramref name="pack"/>.</summary>
    /// <param name="pack">The ID every value and every fault from this pack is named under.</param>
    /// <param name="path">The archive file. It stays open until the pack is disposed.</param>
    /// <param name="limits">What the pack may not exceed, or <see langword="null"/> for the usual limits.</param>
    public static PackOpenResult Open(string pack, string path, ContentLimits? limits = null)
    {
        ArgumentNullException.ThrowIfNull(pack);
        ArgumentNullException.ThrowIfNull(path);
        limits ??= new ContentLimits();

        if (!File.Exists(path))
        {
            var missing = Fault(
                pack,
                string.Empty,
                ContentErrorKind.PackNotFound,
                "there is no archive for this pack to read");
            return new PackOpenResult(null, missing with { Ids = [pack] });
        }

        // The archive and the file under it stay open for the pack's life, so an entry is read where it
        // lies; they are handed to the pack, or closed here when a fault stops it.
        var source = new CountedStream(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read));
        ZipArchive? archive = null;
        try
        {
            archive = new ZipArchive(source, ZipArchiveMode.Read);
            var (files, refusal) = Listing(pack, archive, limits);
            if (refusal is null)
            {
                return new PackOpenResult(new ZipPack(pack, files, limits, archive, source), null);
            }

            archive.Dispose();
            source.Dispose();
            return new PackOpenResult(null, refusal);
        }
        catch (InvalidDataException broken)
        {
            // Whatever the bytes are, they are not an archive: the pack is refused, not the run.
            archive?.Dispose();
            source.Dispose();
            return new PackOpenResult(
                null,
                Fault(pack, string.Empty, ContentErrorKind.ArchiveCorrupt, Corrupt(broken)));
        }
    }

    /// <inheritdoc/>
    protected override PackFileResult ReadWithinTheLimits(string path)
    {
        // What this entry unpacked to the last time it was read, which the pack's total already holds: the
        // limit bounds the pack, not how often a later stage asks for one of its files.
        _unpackedByPath.TryGetValue(path, out var alreadyCounted);
        var otherFiles = _unpackedTotal - alreadyCounted;
        var packedBefore = _source.BytesRead;

        PackFileResult read;
        try
        {
            using var entry = _archive.GetEntry(path)!.Open();
            // No capacity from the size the entry declares: an archive claiming four gigabytes would
            // have the pack allocate them before a byte of it had been read.
            read = CopyWithinTheLimits(
                path,
                entry,
                capacityBytes: 0,
                total => Refusal(path, total, otherFiles, packedBefore));
        }
        catch (InvalidDataException broken)
        {
            return new PackFileResult(
                default,
                Fault(Pack, path, ContentErrorKind.ArchiveCorrupt, Corrupt(broken)));
        }

        if (read.Ok)
        {
            _unpackedByPath[path] = read.Bytes.Length;
            _unpackedTotal = otherFiles + read.Bytes.Length;
        }

        return read;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The entry's bytes, read through every limit and handed over as a stream over them. An entry inside a
    /// deflated archive cannot be seeked where it lies, and a compressed format's decoder reads its file's
    /// end to learn how long the track is, so there is nothing to stream from here; what the caller is
    /// spared is the samples, which are several times what the entry holds.
    /// </remarks>
    protected override PackFileOpen OpenWithinTheLimits(string path)
    {
        var read = ReadWithinTheLimits(path);

        return read.Ok
            ? new PackFileOpen(new MemoryStream(read.Bytes.ToArray(), writable: false), null)
            : new PackFileOpen(null, read.Error);
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _archive.Dispose();
            _source.Dispose();
        }

        base.Dispose(disposing);
    }

    private static (ImmutableArray<string> Files, ContentError? Refusal) Listing(
        string pack,
        ZipArchive archive,
        ContentLimits limits)
    {
        var entries = archive.Entries;
        if (entries.Count > limits.MaxEntries)
        {
            return (default, Fault(
                pack,
                string.Empty,
                ContentErrorKind.TooManyEntries,
                FormattableString.Invariant(
                    $"a pack's archive cannot hold more than {limits.MaxEntries} entries")));
        }

        var found = new List<string>(entries.Count);
        foreach (var entry in entries)
        {
            // Nearly every zip tool writes an entry for each folder, and a folder holds no bytes: a folder
            // pack lists no folders, so neither does an archive, or the two kinds of one pack would differ.
            if (!entry.FullName.EndsWith('/'))
            {
                found.Add(entry.FullName);
            }
        }

        // Sorted before anything is judged, so the fault a broken pack reports is the same one on every
        // machine however the archive happens to order its entries.
        found.Sort(StringComparer.Ordinal);
        var files = ImmutableArray.CreateBuilder<string>(found.Count);
        var byFoldedPath = new Dictionary<string, string>(found.Count, StringComparer.OrdinalIgnoreCase);
        foreach (var path in found)
        {
            if (PackPath.Fault(path) is { } fault)
            {
                return (default, Fault(pack, path, ContentErrorKind.PathNotInsidePack, fault));
            }

            if (PathClash(pack, path, byFoldedPath) is { } clash)
            {
                return (default, clash);
            }

            byFoldedPath.Add(path, path);
            files.Add(path);
        }

        return (files.DrainToImmutable(), null);
    }

    private static string Corrupt(InvalidDataException broken) =>
        $"this pack's archive cannot be read: {broken.Message}";

    private ContentError? Refusal(string path, long total, long otherFiles, long packedBefore)
    {
        if (otherFiles + total > Limits.MaxUnpackedBytes)
        {
            return Fault(
                Pack,
                path,
                ContentErrorKind.ArchiveTooLarge,
                FormattableString.Invariant(
                    $"a pack's archive cannot unpack to more than {Limits.MaxUnpackedBytes} bytes"));
        }

        // Judged on the packed bytes the archive has actually given up for this entry, never on the sizes
        // it declares. A file small enough to cost nothing is not judged at all: a short run of repeated
        // bytes beats any ratio honestly.
        var packed = _source.BytesRead - packedBefore;
        if (total > Limits.RatioCountsPastBytes && total > packed * Limits.MaxCompressionRatio)
        {
            return Fault(
                Pack,
                path,
                ContentErrorKind.CompressesTooWell,
                $"this file unpacks to more than "
                + Limits.MaxCompressionRatio.ToString(CultureInfo.InvariantCulture)
                + " bytes for each byte of the archive it was read from, which no content file does");
        }

        return null;
    }
}
