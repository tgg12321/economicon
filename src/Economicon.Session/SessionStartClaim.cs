// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Session;

/// <summary>
/// What a peer tells the peer that orders the turns before the first tick: the content fingerprint of its
/// run, which is the packs it loaded with their versions in load order, the modules it registered with their
/// versions, every assembly those packs brought with the hash of the bytes it was loaded from, and the hash
/// over every resolved def. The ordering peer compares every claim with its own and refuses the game at the
/// first part that differs, so a peer running other content or another build - a mod rebuilt under its old
/// version included - is caught at the start rather than as a drifted hash (design section 8).
/// </summary>
/// <remarks>
/// One claim carries all four parts and is compared part by part, so one difference refuses once however
/// many parts the fingerprint grows. Read with the bounded reader like every other message off a transport,
/// because on a real network it comes from a peer nothing here controls (design section 11).
/// </remarks>
internal static class SessionStartClaim
{
    /// <summary>
    /// The most modules a claim carries, as a replay bounds its own module list
    /// (<c>ReplayReadLimits.MaxModules</c>): a game of more modules than this is refused where it is built,
    /// so no peer can send a list no peer could read.
    /// </summary>
    internal const int MostModules = 256;

    /// <summary>
    /// The most packs a claim carries, as many as its modules: a load of more packs than this is refused
    /// where the claim is written rather than where it is read.
    /// </summary>
    internal const int MostPacks = 256;

    /// <summary>
    /// The most assemblies a claim says its packs brought: as many as its packs, which is what fits one
    /// message of a session of the engine's own capacities beside everything else a claim carries. A save
    /// and a replay allow four times as many, because neither is bounded by a message; a game that loads
    /// more than this is refused where the claim is written rather than where it is read.
    /// </summary>
    internal const int MostCodeFiles = MostPacks;

    // A module takes its length, one character of text and its three version numbers at the very least, so a
    // claim cannot ask for an array larger than the message it came in. A pack entry is built the same way.
    private const int SmallestEntryBytes = sizeof(uint) + 1 + (3 * sizeof(int));

    // The least one assembly of a claim takes: its pack's length and one character, its path's length and
    // one character, and the hash of the bytes it was loaded from.
    private const int SmallestCodeBytes = (2 * (sizeof(uint) + 1)) + sizeof(ulong);

    // The most one assembly of a claim takes: a pack ID and a path inside that pack, each as long as one
    // may be, with their lengths and the hash.
    private const int LargestCodeBytes =
        (2 * sizeof(uint)) + NamespacedId.MaxPackIdLength + ContentLimits.MaxPathLength + sizeof(ulong);

    // The most one module of a claim takes: an ID as long as an ID may be, with its length and its versions.
    private const int LargestModuleBytes = sizeof(uint) + NamespacedId.MaxLength + (3 * sizeof(int));

    // The most one pack of a claim takes: a pack ID is one part, so it is the shorter limit of the two.
    private const int LargestPackBytes = sizeof(uint) + NamespacedId.MaxPackIdLength + (3 * sizeof(int));

    /// <summary>
    /// The most bytes a claim can take: the kind byte, the three counts, <see cref="MostPacks"/> packs,
    /// <see cref="MostModules"/> modules whose IDs are each as long as an ID may be,
    /// <see cref="MostCodeFiles"/> assemblies named at the longest a pack ID and a path may be, and the
    /// content hash. A
    /// message longer than this is refused before a single field of it is read, so what a peer sends is
    /// bounded whatever it says about itself; a session of the engine's own capacities carries more than this
    /// in one message (<see cref="PlaySessionBuilder.DefaultMessageByteLimit"/>), which the claim's tests pin.
    /// </summary>
    internal const int MostBytes =
        sizeof(byte)
        + sizeof(uint) + (MostPacks * LargestPackBytes)
        + sizeof(uint) + (MostModules * LargestModuleBytes)
        + sizeof(uint) + (MostCodeFiles * LargestCodeBytes)
        + sizeof(ulong);

    /// <summary>
    /// The <paramref name="fingerprint"/> of a peer's run as the claim it sends, written into
    /// <paramref name="into"/>.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// More packs or modules than a claim carries. A game of that many is refused where it is built rather
    /// than where it is read, so no peer can send a claim no peer could take back.
    /// </exception>
    internal static void Write(ByteWriter into, ContentFingerprint fingerprint)
    {
        ArgumentNullException.ThrowIfNull(fingerprint);
        RefuseMoreThanAClaimCarries("packs", fingerprint.Packs.Length, MostPacks, nameof(fingerprint));
        RefuseMoreThanAClaimCarries("modules", fingerprint.Modules.Length, MostModules, nameof(fingerprint));
        RefuseMoreThanAClaimCarries(
            "assemblies", fingerprint.Code.Length, MostCodeFiles, nameof(fingerprint));

        into.Clear();
        into.WriteByte(PeerMessage.SessionStartKind);
        into.WriteCount(fingerprint.Packs.Length);
        foreach (var pack in fingerprint.Packs)
        {
            into.WriteText(pack.Id);
            into.WriteInt32(pack.Version.Major);
            into.WriteInt32(pack.Version.Minor);
            into.WriteInt32(pack.Version.Patch);
        }

        into.WriteCount(fingerprint.Modules.Length);
        foreach (var module in fingerprint.Modules)
        {
            into.WriteNamespacedId(module.Id);
            into.WriteInt32(module.Version.Major);
            into.WriteInt32(module.Version.Minor);
            into.WriteInt32(module.Version.Patch);
        }

        // Every assembly the peer's packs brought, with the hash of the bytes it was loaded from: what tells
        // one build of a mod from another under the same version. Empty where no pack carried code, which
        // costs the count alone and leaves such a claim the bytes it was before the part existed.
        into.WriteCount(fingerprint.Code.Length);
        foreach (var assembly in fingerprint.Code)
        {
            into.WriteText(assembly.PackId);
            into.WriteText(assembly.Path);
            into.WriteUInt64(assembly.Hash);
        }

        into.WriteUInt64(fingerprint.ContentHash);
    }

    /// <summary>
    /// The fingerprint <paramref name="message"/> claims, read as untrusted bytes. A refusal names
    /// <paramref name="fromPeer"/> and <paramref name="tick"/>, so an agent reading the error sees which peer
    /// sent what and when (visibility rule, <em>Errors say where</em>).
    /// </summary>
    /// <exception cref="ByteFormatException">
    /// The message takes more than <see cref="MostBytes"/> bytes, is not a session start, claims more packs
    /// or modules than the limit or than its own bytes hold, carries a pack ID that is not a pack's name or a
    /// module ID that is not <c>pack:name</c>, carries a version part outside what a version holds, or does
    /// not end where its content hash does. Nothing else: the bytes are a peer's, and every way they can be
    /// wrong is this one exception.
    /// </exception>
    internal static ContentFingerprint Read(ReadOnlySpan<byte> message, int fromPeer, long tick)
    {
        try
        {
            return ReadClaim(message);
        }
        catch (ByteFormatException bad)
        {
            throw new ByteFormatException(
                string.Create(CultureInfo.InvariantCulture, $"Peer {fromPeer} at tick {tick}: {bad.Message}"),
                bad.Offset,
                bad.What);
        }
    }

    /// <summary>
    /// Refuses <paramref name="peer"/> where its <paramref name="claimed"/> fingerprint is not the
    /// <paramref name="ordering"/> peer's, naming the first part that differs and what each side has there.
    /// </summary>
    internal static void RefuseADifference(int peer, ContentFingerprint ordering, ContentFingerprint claimed)
    {
        if (ordering.FirstDifferenceFrom(claimed) is { } difference)
        {
            throw SessionStartRefusedException.OfTheContent(peer, difference, ordering, claimed);
        }
    }

    private static ContentFingerprint ReadClaim(ReadOnlySpan<byte> message)
    {
        if (message.Length > MostBytes)
        {
            throw new ByteFormatException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"A peer's claim takes at most {MostBytes} bytes, and this one takes {message.Length}."),
                0,
                "claim length");
        }

        var reader = new ByteReader(message);
        var kind = reader.ReadByte("message kind");
        if (kind != PeerMessage.SessionStartKind)
        {
            throw new ByteFormatException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"A peer's claim starts with kind {PeerMessage.SessionStartKind}, and this one starts "
                    + $"with {kind}."),
                0,
                "message kind");
        }

        var packs = ReadPacks(ref reader, message.Length);
        var modules = ReadModules(ref reader);
        var code = ReadCode(ref reader);
        var contentHash = reader.ReadUInt64("claimed content hash");
        reader.ExpectEnd();
        return ContentFingerprint.Of(packs, modules, code, contentHash);
    }

    private static FingerprintedCode[] ReadCode(ref ByteReader reader)
    {
        var count = reader.ReadCount("claimed pack code", MostCodeFiles, SmallestCodeBytes);
        var code = new FingerprintedCode[count];
        for (var at = 0; at < count; at++)
        {
            code[at] = new FingerprintedCode(
                reader.ReadPackId("claimed pack code pack"),

                // A path inside a pack is bounded by what the content reader would accept: the path is
                // named and compared, never opened, so what a reader owes it is a length it cannot grow
                // past and valid text.
                reader.ReadText("claimed pack code file", ContentLimits.MaxPathLength),
                reader.ReadUInt64("claimed pack code hash"));
        }

        return code;
    }

    private static FingerprintedPack[] ReadPacks(ref ByteReader reader, int claimBytes)
    {
        var count = reader.ReadCount("claimed packs", MostPacks, SmallestEntryBytes);
        var packs = new FingerprintedPack[count];
        for (var pack = 0; pack < count; pack++)
        {
            var idAt = claimBytes - reader.Remaining;
            var id = reader.ReadPackId("claimed pack");
            var major = reader.ReadVersionPart("claimed pack version major", PackVersion.MaxPart);
            var minor = reader.ReadVersionPart("claimed pack version minor", PackVersion.MaxPart);
            var patch = reader.ReadVersionPart("claimed pack version patch", PackVersion.MaxPart);
            RefuseAPackClaimedTwice(packs, pack, id, idAt);
            packs[pack] = new FingerprintedPack(id, new PackVersion(major, minor, patch));
        }

        return packs;
    }

    /// <summary>
    /// A load refuses two packs of one name, so a claim naming one twice is not a load's pack list: the peer
    /// is refused here rather than compared, which keeps every list the comparison sees one pack per name.
    /// </summary>
    private static void RefuseAPackClaimedTwice(FingerprintedPack[] packs, int read, string id, int idAt)
    {
        for (var earlier = 0; earlier < read; earlier++)
        {
            if (string.Equals(packs[earlier].Id, id, StringComparison.Ordinal))
            {
                throw new ByteFormatException(
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"A peer's claim names pack '{id}' twice, at positions {earlier + 1} and {read + 1}, "
                        + $"and a load holds one pack of a name."),
                    idAt,
                    "claimed pack");
            }
        }
    }

    private static FingerprintedModule[] ReadModules(ref ByteReader reader)
    {
        var count = reader.ReadCount("claimed modules", MostModules, SmallestEntryBytes);
        var modules = new FingerprintedModule[count];
        for (var module = 0; module < count; module++)
        {
            var id = reader.ReadNamespacedId("claimed module");
            var major = reader.ReadVersionPart("claimed module version major", int.MaxValue);
            var minor = reader.ReadVersionPart("claimed module version minor", int.MaxValue);
            var patch = reader.ReadVersionPart("claimed module version patch", int.MaxValue);
            modules[module] = new FingerprintedModule(id, new ModuleVersion(major, minor, patch));
        }

        return modules;
    }

    private static void RefuseMoreThanAClaimCarries(string what, int count, int most, string parameter)
    {
        if (count > most)
        {
            throw new ArgumentException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"A peer loaded {count} {what}, and a peer claims at most {most} at the start of a game."),
                parameter);
        }
    }
}
