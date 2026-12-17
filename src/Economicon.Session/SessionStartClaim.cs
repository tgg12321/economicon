// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Session;

/// <summary>
/// What a peer tells the peer that orders the turns before the first tick: the content fingerprint of its
/// run, which is the packs it loaded with their versions in load order, the modules it registered with their
/// versions, and the hash over every resolved def. The ordering peer compares every claim with its own and
/// refuses the game at the first part that differs, so a peer running other content or another build is
/// caught at the start rather than as a drifted hash (design section 8).
/// </summary>
/// <remarks>
/// One claim carries all three parts and is compared part by part, so one difference refuses once however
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

    // A module takes its length, one character of text and its three version numbers at the very least, so a
    // claim cannot ask for an array larger than the message it came in. A pack entry is built the same way.
    private const int SmallestEntryBytes = sizeof(uint) + 1 + (3 * sizeof(int));

    // The most one module of a claim takes: an ID as long as an ID may be, with its length and its versions.
    private const int LargestModuleBytes = sizeof(uint) + NamespacedId.MaxLength + (3 * sizeof(int));

    // The most one pack of a claim takes: a pack ID is one part, so it is the shorter limit of the two.
    private const int LargestPackBytes = sizeof(uint) + NamespacedId.MaxPackIdLength + (3 * sizeof(int));

    /// <summary>
    /// The most bytes a claim can take: the kind byte, the two counts, <see cref="MostPacks"/> packs and
    /// <see cref="MostModules"/> modules whose IDs are each as long as an ID may be, and the content hash. A
    /// message longer than this is refused before a single field of it is read, so what a peer sends is
    /// bounded whatever it says about itself; a session of the engine's own capacities carries more than this
    /// in one message (<see cref="PlaySessionBuilder.DefaultMessageByteLimit"/>), which the claim's tests pin.
    /// </summary>
    internal const int MostBytes =
        sizeof(byte)
        + sizeof(uint) + (MostPacks * LargestPackBytes)
        + sizeof(uint) + (MostModules * LargestModuleBytes)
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
        var modules = ReadModules(ref reader, message.Length);
        var contentHash = reader.ReadUInt64("claimed content hash");
        reader.ExpectEnd();
        return ContentFingerprint.Of(packs, modules, contentHash);
    }

    private static FingerprintedPack[] ReadPacks(ref ByteReader reader, int messageBytes)
    {
        var count = reader.ReadCount("claimed packs", MostPacks, SmallestEntryBytes);
        var packs = new FingerprintedPack[count];
        for (var pack = 0; pack < count; pack++)
        {
            var id = ReadPackId(ref reader, messageBytes, "claimed pack");
            var major = ReadVersionPart(ref reader, messageBytes, "claimed pack version major", PackVersion.MaxPart);
            var minor = ReadVersionPart(ref reader, messageBytes, "claimed pack version minor", PackVersion.MaxPart);
            var patch = ReadVersionPart(ref reader, messageBytes, "claimed pack version patch", PackVersion.MaxPart);
            packs[pack] = new FingerprintedPack(id, new PackVersion(major, minor, patch));
        }

        return packs;
    }

    private static FingerprintedModule[] ReadModules(ref ByteReader reader, int messageBytes)
    {
        var count = reader.ReadCount("claimed modules", MostModules, SmallestEntryBytes);
        var modules = new FingerprintedModule[count];
        for (var module = 0; module < count; module++)
        {
            var id = reader.ReadNamespacedId("claimed module");
            var major = ReadVersionPart(ref reader, messageBytes, "claimed module version major", int.MaxValue);
            var minor = ReadVersionPart(ref reader, messageBytes, "claimed module version minor", int.MaxValue);
            var patch = ReadVersionPart(ref reader, messageBytes, "claimed module version patch", int.MaxValue);
            modules[module] = new FingerprintedModule(id, new ModuleVersion(major, minor, patch));
        }

        return modules;
    }

    // A pack ID is text, not a namespaced ID: it is the first part of one on its own, and the type that
    // holds it is a string, so the rule it follows is checked here where the bytes are untrusted.
    private static string ReadPackId(ref ByteReader reader, int messageBytes, string what)
    {
        var offset = messageBytes - reader.Remaining;
        var text = reader.ReadText(what, NamespacedId.MaxPackIdLength);
        var reason = NamespacedId.ReasonItIsNotAPackId(text);
        if (reason is not null)
        {
            var named = what + " (Text)";
            throw new ByteFormatException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"At byte {offset}, reading {named}: '{text}' is not a pack ID: {reason}."),
                offset,
                named);
        }

        return text;
    }

    // A version a peer parsed is within what its type holds, but a version read off damaged bytes need not
    // be: a module version holds whatever numbers it is given and a pack version refuses its own, so the
    // refusal belongs here, where the bytes are untrusted and only one exception may leave.
    private static int ReadVersionPart(ref ByteReader reader, int messageBytes, string what, int most)
    {
        var part = reader.ReadInt32(what);
        if (part < 0 || part > most)
        {
            // Worded as the reader's own refusals are, so every refusal of a claim reads the same way.
            var offset = messageBytes - reader.Remaining - sizeof(int);
            var named = what + " (Int32)";
            throw new ByteFormatException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"At byte {offset}, reading {named}: a version part is from 0 to {most}, found {part}."),
                offset,
                named);
        }

        return part;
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
