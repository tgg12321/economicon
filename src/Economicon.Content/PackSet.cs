// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Content;

/// <summary>
/// The packs of one game, read and ordered: the one call a game makes to load its content, and the one a
/// mod's pack goes through as well (design principle 3). It runs stage (a) of validation in its two steps -
/// reading every pack and its manifest, then ordering the packs it read - and ordering runs only when
/// reading found nothing, so no fault is a follow-on of another (design section 7).
/// </summary>
public sealed class PackSet : IDisposable
{
    private readonly ImmutableArray<ContentPack> _open;

    private PackSet(
        ImmutableArray<ContentPack> open,
        ImmutableArray<OrderedPack> packs,
        ContentLookup lookup,
        ImmutableArray<ContentError> errors)
    {
        _open = open;
        Packs = packs;
        Lookup = lookup;
        Errors = errors;
    }

    /// <summary>
    /// The packs in the order they load in, each with the reason it sits where it does. Empty when
    /// <see cref="Errors"/> is not: a pack set with a fault has no load order.
    /// </summary>
    public ImmutableArray<OrderedPack> Packs { get; }

    /// <summary>
    /// The packs seen as files: every pack's files in load order, and the layered view of one path. Holds
    /// nothing when <see cref="Errors"/> is not empty.
    /// </summary>
    public ContentLookup Lookup { get; }

    /// <summary>
    /// Every fault, from reading when reading found any and from ordering otherwise, by pack and then by the
    /// line it is at.
    /// </summary>
    public ImmutableArray<ContentError> Errors { get; }

    /// <summary>Whether the packs could be read and ordered.</summary>
    public bool Ok => Errors.IsEmpty;

    /// <summary>
    /// Reads and orders the packs at <paramref name="sources"/>, each a folder or a zip archive.
    /// </summary>
    /// <param name="sources">
    /// Where each pack is: a folder or an archive file. A pack is named by the ID its manifest declares, so
    /// renaming the folder or archive a pack arrived in changes nothing; until its manifest has been read, a
    /// fault about it names the folder or file it was found in, which is all that is known of it.
    /// </param>
    /// <param name="game">
    /// The version of the game that is running, which the engine does not know and the game passes in. When
    /// it is <see langword="null"/> no pack's compatible game versions are checked, and the caller reports
    /// that check as not run.
    /// </param>
    /// <param name="playerOrder">
    /// The order the player chose, as pack IDs, which replaces the ID tie-break. It must name every pack
    /// exactly once. Leave it empty to order by ID.
    /// </param>
    /// <param name="limits">What a pack may not exceed, or <see langword="null"/> for the usual limits.</param>
    /// <exception cref="ArgumentException">
    /// <paramref name="playerOrder"/> does not name every pack that was read exactly once. A player order is
    /// a rearrangement of the packs being loaded: anything else is a mistake in the code that asked for it,
    /// not a fault of a pack. It is checked only once reading found no fault, because a pack whose manifest
    /// cannot be read has no ID to name.
    /// </exception>
    public static PackSet Open(
        ImmutableArray<string> sources,
        PackVersion? game = null,
        ImmutableArray<string> playerOrder = default,
        ContentLimits? limits = null)
    {
        var (manifests, sourceOfId, faults) = Read(sources.IsDefault ? [] : sources, limits);
        if (faults.Count > 0)
        {
            return Faulted(ContentError.ByPlace(faults));
        }

        var order = PackOrder.Of(Named(manifests), game, playerOrder);
        return order.Ok ? Loaded(order, sourceOfId, limits) : Faulted(order.Errors);
    }

    /// <summary>Closes every pack it holds open. An archive holds its file until then.</summary>
    public void Dispose()
    {
        foreach (var pack in _open)
        {
            pack.Dispose();
        }
    }

    /// <summary>
    /// Reading, stage (a)'s first step: every pack's manifest, and the faults of the packs whose could not
    /// be read. A pack is opened under the name it was found on disk under, because a pack with a broken
    /// manifest has no ID a fault could name, and closed again once its manifest has been read: the pack a
    /// game loads from is opened under the ID it declares.
    /// </summary>
    private static (
        ImmutableArray<PackManifest>.Builder Manifests,
        Dictionary<string, string> SourceOfId,
        ImmutableArray<ContentError>.Builder Faults) Read(
        ImmutableArray<string> sources, ContentLimits? limits)
    {
        var manifests = ImmutableArray.CreateBuilder<PackManifest>(sources.Length);
        var sourceOfId = new Dictionary<string, string>(sources.Length, StringComparer.Ordinal);
        var faults = ImmutableArray.CreateBuilder<ContentError>();
        foreach (var source in sources)
        {
            ArgumentNullException.ThrowIfNull(source, nameof(sources));

            var (manifest, fault) = ManifestOf(source, limits);
            if (fault is not null)
            {
                faults.Add(fault);
                continue;
            }

            manifests.Add(manifest!);

            // Two packs claiming one ID is its own fault, reported below; the last source wins here and
            // neither is ever opened, because a set with that fault is not loaded.
            sourceOfId[manifest!.Id] = source;
        }

        if (PackManifest.DuplicateIdFault(manifests.ToImmutable()) is { } duplicate)
        {
            faults.Add(duplicate);
        }

        return (manifests, sourceOfId, faults);
    }

    /// <summary>
    /// The manifests as ordering sees them: each named by the ID it declares, now that reading has found
    /// every ID and agreed that no two packs claim one.
    /// </summary>
    private static ImmutableArray<PackManifest> Named(ImmutableArray<PackManifest>.Builder manifests)
    {
        var named = ImmutableArray.CreateBuilder<PackManifest>(manifests.Count);
        foreach (var manifest in manifests)
        {
            named.Add(manifest.UnderTheIdItDeclares());
        }

        return named.MoveToImmutable();
    }

    private static PackManifestResult ManifestOf(string source, ContentLimits? limits)
    {
        var (pack, fault) = OpenAs(NameOnDisk(source), source, limits);
        if (fault is not null)
        {
            return new PackManifestResult(null, fault);
        }

        using (pack)
        {
            return PackManifest.ReadFrom(pack!);
        }
    }

    /// <summary>
    /// Ordering done, the packs read again under the IDs they declare, in load order, so that every file,
    /// every value and every later fault names the pack a modder knows it by.
    /// </summary>
    private static PackSet Loaded(PackOrder order, Dictionary<string, string> sourceOfId, ContentLimits? limits)
    {
        var open = ImmutableArray.CreateBuilder<ContentPack>(order.Packs.Length);
        foreach (var ordered in order.Packs)
        {
            var id = ordered.Manifest.Id;
            var (pack, fault) = OpenAs(id, sourceOfId[id], limits);
            if (fault is not null)
            {
                foreach (var already in open)
                {
                    already.Dispose();
                }

                return Faulted([fault]);
            }

            open.Add(pack!);
        }

        var packs = open.DrainToImmutable();
        return new PackSet(packs, order.Packs, ContentLookup.Of(packs), []);
    }

    /// <summary>
    /// Opens what lies at <paramref name="source"/>: a folder as a folder pack, anything else as an archive,
    /// and nothing there as a pack that is not there.
    /// </summary>
    private static PackOpenResult OpenAs(string pack, string source, ContentLimits? limits)
    {
        if (Directory.Exists(source))
        {
            return FolderPack.Open(pack, source, limits);
        }

        if (File.Exists(source))
        {
            return ZipPack.Open(pack, source, limits);
        }

        var missing = ContentPack.Fault(
            pack,
            string.Empty,
            ContentErrorKind.PackNotFound,
            $"there is no folder and no archive at '{source}' to read as a pack");
        return new PackOpenResult(null, missing with { Ids = [pack] });
    }

    /// <summary>
    /// What to call a pack before its manifest has been read: the folder or file it arrived in, which is the
    /// only name a pack with an unreadable manifest has. A source path that ends in a separator, or is a
    /// whole drive, keeps the path itself as its name rather than becoming nameless.
    /// </summary>
    private static string NameOnDisk(string source)
    {
        var named = Path.GetFileName(source.TrimEnd('/', '\\'));
        return named.Length > 0 ? named : source;
    }

    private static PackSet Faulted(ImmutableArray<ContentError> faults) =>
        new([], [], ContentLookup.Of([]), faults);
}
