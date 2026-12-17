// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Session;

/// <summary>
/// What a peer tells the peer that orders the turns before the first tick: the modules it loaded, each with
/// its version. The ordering peer compares every claim with its own and refuses the game where one differs,
/// so a peer running another build is caught at the start rather than as a drifted hash (design section 8).
/// </summary>
/// <remarks>
/// It is the one message a session starts with, and the place the content fingerprint joins it (M3): a claim
/// read whole and compared field by field reports the first difference and refuses once, however many parts
/// it grows. Read with the bounded reader like every other message off a transport, because on a real
/// network it comes from a peer nothing here controls (design section 11).
/// </remarks>
internal static class SessionStartClaim
{
    /// <summary>
    /// The most modules a claim carries, as a replay bounds its own module list
    /// (<c>ReplayReadLimits.MaxModules</c>): a game of more modules than this is refused where it is built,
    /// so no peer can send a list no peer could read.
    /// </summary>
    internal const int MostModules = 256;

    // A module takes its length, one character of text and its three version numbers at the very least, so a
    // claim cannot ask for an array larger than the message it came in.
    private const int SmallestModuleBytes = sizeof(uint) + 1 + (3 * sizeof(int));

    // The most one module of a claim takes: an ID as long as an ID may be, with its length and its versions.
    private const int LargestModuleBytes = sizeof(uint) + NamespacedId.MaxLength + (3 * sizeof(int));

    /// <summary>
    /// The most bytes a claim can take: the kind byte, the module count and <see cref="MostModules"/>
    /// modules whose IDs are each as long as an ID may be. A message longer than this is refused before a
    /// single field of it is read, so what a peer sends is bounded whatever it says about itself; a session
    /// of the engine's own capacities carries more than this in one message
    /// (<see cref="PlaySessionBuilder.DefaultMessageByteLimit"/>), which the claim's tests pin.
    /// </summary>
    internal const int MostBytes =
        sizeof(byte) + sizeof(uint) + (MostModules * LargestModuleBytes);

    /// <summary>The <paramref name="modules"/> of a peer as the claim it sends, written into <paramref name="into"/>.</summary>
    /// <exception cref="ArgumentException">
    /// More modules than a claim carries. A game of that many is refused where it is built rather than where
    /// it is read, so no peer can send a claim no peer could take back.
    /// </exception>
    internal static void Write(ByteWriter into, IReadOnlyList<IModule> modules)
    {
        if (modules.Count > MostModules)
        {
            throw new ArgumentException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"A peer loaded {modules.Count} modules, and a peer claims at most {MostModules} at the "
                    + $"start of a game."),
                nameof(modules));
        }

        into.Clear();
        into.WriteByte(PeerMessage.SessionStartKind);
        into.WriteCount(modules.Count);
        for (var module = 0; module < modules.Count; module++)
        {
            into.WriteNamespacedId(modules[module].Id);
            var version = modules[module].Version;
            into.WriteInt32(version.Major);
            into.WriteInt32(version.Minor);
            into.WriteInt32(version.Patch);
        }
    }

    /// <summary>
    /// The modules <paramref name="message"/> claims, read as untrusted bytes. A refusal names
    /// <paramref name="fromPeer"/> and <paramref name="tick"/>, so an agent reading the error sees which peer
    /// sent what and when (visibility rule, <em>Errors say where</em>).
    /// </summary>
    /// <exception cref="ByteFormatException">
    /// The message takes more than <see cref="MostBytes"/> bytes, is not a session start, claims more modules
    /// than <see cref="MostModules"/> or than its own bytes hold, carries an ID that is not <c>pack:name</c>
    /// or a version part below zero, or does not end where its modules do. Nothing else: the bytes are a
    /// peer's, and every way they can be wrong is this one exception.
    /// </exception>
    internal static ClaimedModule[] Read(ReadOnlySpan<byte> message, int fromPeer, long tick)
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

    private static ClaimedModule[] ReadClaim(ReadOnlySpan<byte> message)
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

        var count = reader.ReadCount("claimed modules", MostModules, SmallestModuleBytes);
        var claimed = new ClaimedModule[count];
        for (var module = 0; module < count; module++)
        {
            var id = reader.ReadNamespacedId("claimed module");
            var major = ReadVersionPart(ref reader, message.Length, "claimed module version major");
            var minor = ReadVersionPart(ref reader, message.Length, "claimed module version minor");
            var patch = ReadVersionPart(ref reader, message.Length, "claimed module version patch");
            claimed[module] = new ClaimedModule(id, new ModuleVersion(major, minor, patch));
        }

        reader.ExpectEnd();
        return claimed;
    }

    // A version a peer parsed cannot be negative, but a version read off damaged bytes can be: ModuleVersion
    // holds whatever numbers it is given, so the refusal belongs here, where the bytes are untrusted.
    private static int ReadVersionPart(ref ByteReader reader, int messageBytes, string what)
    {
        var part = reader.ReadInt32(what);
        if (part < 0)
        {
            // Worded as the reader's own refusals are, so every refusal of a claim reads the same way.
            var offset = messageBytes - reader.Remaining - sizeof(int);
            var named = what + " (Int32)";
            throw new ByteFormatException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"At byte {offset}, reading {named}: a version part cannot be negative, found {part}."),
                offset,
                named);
        }

        return part;
    }

    /// <summary>The same list read off the modules themselves, which is the claim a peer compares against.</summary>
    internal static ClaimedModule[] Of(IReadOnlyList<IModule> modules)
    {
        var claimed = new ClaimedModule[modules.Count];
        for (var module = 0; module < modules.Count; module++)
        {
            claimed[module] = new ClaimedModule(modules[module].Id, modules[module].Version);
        }

        return claimed;
    }

    /// <summary>
    /// Refuses <paramref name="peer"/> where its claim is not the modules the ordering peer loaded, naming the
    /// first module the two do not agree on and both versions, or the one version where only one peer has it.
    /// </summary>
    /// <remarks>
    /// Ids and versions, not their order: the order modules register in changes a world's stores, and peers
    /// whose stores differ are already refused (<see cref="PeerGroup"/>).
    /// </remarks>
    internal static void RefuseADifference(int peer, ClaimedModule[] ordering, ClaimedModule[] claimed)
    {
        foreach (var module in ordering)
        {
            var here = In(claimed, module.Id);
            if (here is null)
            {
                throw SessionStartRefusedException.OfAModuleList(peer, Text(module), $"no module '{module.Id}'");
            }

            if (here.Value.Version != module.Version)
            {
                throw SessionStartRefusedException.OfAModuleList(peer, Text(module), Text(here.Value));
            }
        }

        foreach (var module in claimed)
        {
            if (In(ordering, module.Id) is null)
            {
                throw SessionStartRefusedException.OfAModuleList(peer, $"no module '{module.Id}'", Text(module));
            }
        }
    }

    private static ClaimedModule? In(ClaimedModule[] modules, NamespacedId id)
    {
        foreach (var module in modules)
        {
            if (module.Id == id)
            {
                return module;
            }
        }

        return null;
    }

    private static string Text(ClaimedModule module) => $"module '{module.Id}' version {module.Version}";

    /// <summary>One module of a peer's claim: what it is and which build of it the peer loaded.</summary>
    internal readonly record struct ClaimedModule(NamespacedId Id, ModuleVersion Version);
}
