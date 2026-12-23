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
    private PackSet(
        ImmutableArray<ContentPack> open,
        ImmutableArray<OrderedPack> packs,
        ContentLookup lookup,
        ImmutableArray<ContentError> errors)
    {
        Opened = open;
        Packs = packs;
        Lookup = lookup;
        Errors = errors;
    }

    /// <summary>
    /// The packs it holds open, in load order, one for each entry of <see cref="Packs"/>: what a loader that
    /// reads more out of a pack than its defs - a pack's code above all - reads its bytes from. Empty when
    /// <see cref="Errors"/> is not, because a pack set with a fault holds nothing open.
    /// </summary>
    public ImmutableArray<ContentPack> Opened { get; }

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
        ContentLimits? limits = null) =>
        OpenWatched(sources, game, playerOrder, limits);

    internal static PackSet OpenWatched(
        ImmutableArray<string> sources,
        PackVersion? game = null,
        ImmutableArray<string> playerOrder = default,
        ContentLimits? limits = null,
        ContentStageWatch? watch = null)
    {
        var (read, faults) = Read(sources.IsDefault ? [] : sources, limits);
        if (faults.Count > 0)
        {
            Close(read);
            return Faulted(ContentError.ByPlace(faults));
        }

        try
        {
            watch?.Invoke(ContentStage.Reading);
            var order = PackOrder.Of(Named(Manifests(read)), game, playerOrder);
            if (order.Ok)
            {
                var loaded = Loaded(order, read);
                watch?.Invoke(ContentStage.Ordering);
                return loaded;
            }

            Close(read);
            return Faulted(order.Errors);
        }
        catch
        {
            // Neither a refused player order nor a failed measurement hands back a set to dispose.
            Close(read);
            throw;
        }
    }

    /// <summary>Closes every pack it holds open. An archive holds its file until then.</summary>
    public void Dispose()
    {
        foreach (var pack in Opened)
        {
            pack.Dispose();
        }
    }

    /// <summary>
    /// Reading, stage (a)'s first step: every pack opened and its manifest read, and the faults of the packs
    /// that could not be. A pack is opened under the name it was found on disk under, because a pack with a
    /// broken manifest has no ID a fault could name, and it stays open: the pack a game loads from is the
    /// pack read here, named by the ID it declares once ordering is done, so a pack is opened once.
    /// </summary>
    private static (
        ImmutableArray<ReadPack>.Builder Read,
        ImmutableArray<ContentError>.Builder Faults) Read(
        ImmutableArray<string> sources, ContentLimits? limits)
    {
        // Checked before a pack is opened: a refusal partway through the sources would leave the packs
        // already open with nothing holding them.
        foreach (var source in sources)
        {
            ArgumentNullException.ThrowIfNull(source, nameof(sources));
        }

        var read = ImmutableArray.CreateBuilder<ReadPack>(sources.Length);
        var faults = ImmutableArray.CreateBuilder<ContentError>();
        foreach (var source in sources)
        {
            var (pack, openFault) = OpenAs(NameOnDisk(source), source, limits);
            if (openFault is not null)
            {
                faults.Add(openFault);
                continue;
            }

            var (manifest, manifestFault) = PackManifest.ReadFrom(pack!);
            if (manifestFault is not null)
            {
                // Nothing loads from a pack that does not say what it is, and a set with a fault is never
                // handed over: this one is closed where it was opened.
                pack!.Dispose();
                faults.Add(manifestFault);
                continue;
            }

            read.Add(new ReadPack(manifest!, pack!));
        }

        // Two packs claiming one ID is its own fault, reported here; neither is ever loaded, because a set
        // with that fault has no load order.
        if (PackManifest.DuplicateIdFault(Manifests(read)) is { } duplicate)
        {
            faults.Add(duplicate);
        }

        return (read, faults);
    }

    /// <summary>The manifests as they were read, each named by the folder or archive it was found in.</summary>
    private static ImmutableArray<PackManifest> Manifests(ImmutableArray<ReadPack>.Builder read)
    {
        var manifests = ImmutableArray.CreateBuilder<PackManifest>(read.Count);
        foreach (var each in read)
        {
            manifests.Add(each.Manifest);
        }

        return manifests.MoveToImmutable();
    }

    /// <summary>
    /// The manifests as ordering sees them: each named by the ID it declares, now that reading has found
    /// every ID and agreed that no two packs claim one.
    /// </summary>
    private static ImmutableArray<PackManifest> Named(ImmutableArray<PackManifest> manifests)
    {
        var named = ImmutableArray.CreateBuilder<PackManifest>(manifests.Length);
        foreach (var manifest in manifests)
        {
            named.Add(manifest.UnderTheIdItDeclares());
        }

        return named.MoveToImmutable();
    }

    /// <summary>
    /// Ordering done, the packs reading opened put in load order and named by the IDs they declare, so that
    /// every file, every value and every later fault names the pack a modder knows it by.
    /// </summary>
    private static PackSet Loaded(PackOrder order, ImmutableArray<ReadPack>.Builder read)
    {
        // Looked up by ID and never enumerated, so no result depends on the order a hash table hands its
        // keys back in. Reading refused a set claiming one ID twice, so every pack read has an entry here.
        var packOfId = new Dictionary<string, ContentPack>(read.Count, StringComparer.Ordinal);
        foreach (var each in read)
        {
            packOfId[each.Manifest.Id] = each.Pack;
        }

        var open = ImmutableArray.CreateBuilder<ContentPack>(order.Packs.Length);
        foreach (var ordered in order.Packs)
        {
            var pack = packOfId[ordered.Manifest.Id];
            pack.NameByTheIdItDeclares(ordered.Manifest.Id);
            open.Add(pack);
        }

        var packs = open.MoveToImmutable();
        return new PackSet(packs, order.Packs, ContentLookup.Of(packs), []);
    }

    /// <summary>Closes the packs reading opened, for a set a fault stops from being handed over.</summary>
    private static void Close(ImmutableArray<ReadPack>.Builder read)
    {
        foreach (var each in read)
        {
            each.Pack.Dispose();
        }
    }

    /// <summary>
    /// Opens what lies at <paramref name="source"/>: a folder as a folder pack, anything else as an archive,
    /// and nothing there as a pack that is not there.
    /// </summary>
    private static PackOpenResult OpenAs(string pack, string source, ContentLimits? limits)
    {
        if (Directory.Exists(source))
        {
            // The folder is known to be there from the question just asked, which is why this does not open
            // through FolderPack.Open: the second question costs a fifth of a 200-pack load (T13).
            return FolderPack.OpenTheFolderThatIsThere(pack, source, limits);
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

    /// <summary>A pack reading opened, with the manifest it declared itself in.</summary>
    private readonly record struct ReadPack(PackManifest Manifest, ContentPack Pack);
}
