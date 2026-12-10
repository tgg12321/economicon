// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Content;

/// <summary>
/// Packs in load order, seen as files. It answers the two different questions content loading asks
/// (design section 7): <see cref="Files"/> is every pack's files, pack by pack in load order, which is what
/// def loading reads because a def in a later pack overrides by ID and not by path; <see cref="Find"/> is
/// the layered view every other file is read through, where a path is the file of the latest pack that
/// holds it and the earlier ones are overridden.
/// </summary>
public sealed class ContentLookup
{
    private readonly ImmutableArray<ContentPack> _packs;

    // Path to the pack that wins it. Built once, because the alternative - searching every pack at every
    // lookup - costs microseconds per path that no pack or only an early pack holds (progress.md, T6).
    private readonly Dictionary<string, int> _latestWithPath;

    private ContentLookup(ImmutableArray<ContentPack> packs)
    {
        _packs = packs;
        var count = 0;
        foreach (var pack in packs)
        {
            count += pack.Files.Length;
        }

        var files = ImmutableArray.CreateBuilder<PackFile>(count);
        _latestWithPath = new Dictionary<string, int>(count, StringComparer.Ordinal);
        for (var index = 0; index < packs.Length; index++)
        {
            foreach (var path in packs[index].Files)
            {
                files.Add(new PackFile(packs[index], path));
                _latestWithPath[path] = index;
            }
        }

        Files = files.MoveToImmutable();
    }

    /// <summary>
    /// Every file of every pack, pack by pack in load order and in ordinal path order within a pack.
    /// </summary>
    public ImmutableArray<PackFile> Files { get; }

    /// <summary>
    /// The lookup over <paramref name="packsInLoadOrder"/>, which must already be ordered: ordering packs is
    /// a step of its own, so that a pack whose manifest could not be read never reaches this one.
    /// </summary>
    public static ContentLookup Of(ImmutableArray<ContentPack> packsInLoadOrder) =>
        new(packsInLoadOrder.IsDefault ? [] : packsInLoadOrder);

    /// <summary>Looks one path up in the layered view.</summary>
    public LayeredFileResult Find(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        if (PackPath.Fault(path) is { } fault)
        {
            return Refused(path, ContentErrorKind.PathNotInsidePack, fault);
        }

        if (!_latestWithPath.TryGetValue(path, out var latest))
        {
            return Refused(
                path,
                ContentErrorKind.FileNotInPack,
                "no pack in the load order has a file at that path");
        }

        return new LayeredFileResult(new PackFile(_packs[latest], path), Overridden(latest, path), null);
    }

    /// <summary>
    /// The IDs of the packs before <paramref name="latest"/> that also hold <paramref name="path"/>. Walked
    /// here rather than kept per path: a pack set this answer grows with is also one a player is shown it
    /// for, once, while the lookup itself is read on the loading path.
    /// </summary>
    private ImmutableArray<string> Overridden(int latest, string path)
    {
        var overridden = ImmutableArray.CreateBuilder<string>();
        for (var index = 0; index < latest; index++)
        {
            if (ImmutableArray.BinarySearch(_packs[index].Files, path, StringComparer.Ordinal) >= 0)
            {
                overridden.Add(_packs[index].Pack);
            }
        }

        return overridden.DrainToImmutable();
    }

    // No pack is named: the fault is about a path across a whole load order, not about one pack's files.
    private static LayeredFileResult Refused(string path, ContentErrorKind kind, string message) =>
        new(null, [], new ContentError(kind, ContentStage.Reading, new ContentLocation(string.Empty, path, 0, 0), message));
}
