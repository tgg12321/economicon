// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Text;
using Economicon.Content;
using Economicon.Core;
using static Economicon.Sim.ContentDifference;
using static System.FormattableString;

namespace Economicon.Sim;

/// <summary>
/// What content a run was made with, as one number and the three parts it is made of: the packs with their
/// versions in load order, the modules with their versions, and a hash over the canonical form of every
/// resolved def. Two runs that agree on all three run the same rules, so a save, a replay or a joining
/// client compares the number first and the parts to say what differs.
/// <para>
/// What the sim does not depend on stays out: where the packs lie on disk, which file of a pack declared a
/// def, the order the file system lists those files, where a rule sat in its file, why the load order came
/// out as it did, and what a module says it depends on. Everything a pack declares about itself is in,
/// including the versions it asks of others, because a load that resolves them differently is a different
/// load.
/// </para>
/// </summary>
public sealed class ContentFingerprint
{
    private ContentFingerprint(
        ImmutableArray<FingerprintedPack> packs,
        ImmutableArray<FingerprintedModule> modules,
        ulong contentHash)
    {
        Packs = packs;
        Modules = modules;
        ContentHash = contentHash;
        Value = ValueOf(packs, modules, contentHash);
    }

    /// <summary>The packs of the load, with their versions, in the order they were loaded in.</summary>
    public ImmutableArray<FingerprintedPack> Packs { get; }

    /// <summary>
    /// The modules of the run, with their versions, by ID: a host's own registration order is sorted before
    /// anything registers (ModuleOrder), so the order it hands them in here must not change the number.
    /// </summary>
    public ImmutableArray<FingerprintedModule> Modules { get; }

    /// <summary>A hash over the canonical form of every resolved def of every registered def type.</summary>
    public ulong ContentHash { get; }

    /// <summary>The three parts as one number, which is what two runs compare first.</summary>
    public ulong Value { get; }

    /// <summary>
    /// The fingerprint of a load that read <paramref name="packs"/> with <paramref name="defTypes"/>, run by
    /// a host that registered <paramref name="modules"/>. The same three inputs the canonical form is taken
    /// over, so a caller cannot fingerprint one load's content against another's packs.
    /// </summary>
    public static ContentFingerprint Of(
        ContentLoad content,
        PackSet packs,
        DefTypeRegistry defTypes,
        IReadOnlyList<FingerprintedModule> modules)
    {
        ArgumentNullException.ThrowIfNull(packs);
        ArgumentNullException.ThrowIfNull(modules);
        var form = CanonicalContent.Of(content, packs, defTypes);
        var listed = ImmutableArray.CreateBuilder<FingerprintedPack>(packs.Packs.Length);
        foreach (var pack in packs.Packs)
        {
            listed.Add(new FingerprintedPack(pack.Manifest.Id, pack.Manifest.Version));
        }

        return new ContentFingerprint(listed.MoveToImmutable(), ById(modules), HashOf(form));
    }

    /// <summary>
    /// The fingerprint of the three parts themselves, for a fingerprint that arrives as its parts: out of a
    /// save, off a joining peer's claim. The number is computed from the parts here as it is anywhere else,
    /// so a peer cannot claim a number its parts do not add up to.
    /// </summary>
    public static ContentFingerprint Of(
        IReadOnlyList<FingerprintedPack> packs,
        IReadOnlyList<FingerprintedModule> modules,
        ulong contentHash)
    {
        ArgumentNullException.ThrowIfNull(packs);
        ArgumentNullException.ThrowIfNull(modules);
        return new ContentFingerprint([.. packs], ById(modules), contentHash);
    }

    /// <summary>
    /// The fingerprint of a run that read no pack at all and registered <paramref name="modules"/>: no packs,
    /// and the hash an empty canonical form has, which is what a load of no files hashes to rather than a
    /// number standing in for one.
    /// </summary>
    public static ContentFingerprint OfNoPacks(IReadOnlyList<IModule> modules)
    {
        ArgumentNullException.ThrowIfNull(modules);
        var listed = new FingerprintedModule[modules.Count];
        for (var at = 0; at < modules.Count; at++)
        {
            listed[at] = new FingerprintedModule(modules[at].Id, modules[at].Version);
        }

        return new ContentFingerprint([], ById(listed), StateHash.Of([]));
    }

    /// <summary>The number as a save, a log line or a mismatch message carries it: always sixteen digits.</summary>
    public override string ToString() => Invariant($"0x{Value:X16}");

    /// <summary>
    /// Why this fingerprint is not <paramref name="other"/>, naming the first of the three parts that
    /// differs and the first difference in it, or null when all three agree.
    /// </summary>
    public string? ReasonItDiffersFrom(ContentFingerprint other) => FirstDifferenceFrom(other)?.Reason;

    /// <summary>
    /// The first of the three parts that differs from <paramref name="other"/> and what each side has there,
    /// or null when all three agree. The parts are walked in the order they are listed in - packs, modules,
    /// then the content hash - so a difference in the hash means the two hold the same packs and modules.
    /// </summary>
    public ContentDifference? FirstDifferenceFrom(ContentFingerprint other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return ThePackDifferenceFrom(other) ?? TheModuleDifferenceFrom(other) ?? TheContentDifferenceFrom(other);
    }

    /// <summary>
    /// The number with all three parts spelled out, as a refusal carries the content of each side: what the
    /// comparison saw, on one line, without a reader having to load either side's packs.
    /// </summary>
    public string WithItsParts()
    {
        var text = new StringBuilder();
        text.Append(ToString()).Append(" (packs: ");
        AppendList(text, Packs.Length, at => Invariant($"'{Packs[at].Id}' {Packs[at].Version}"));
        text.Append("; modules: ");
        AppendList(text, Modules.Length, at => Invariant($"'{Modules[at].Id}' {Modules[at].Version}"));
        return text.Append(Invariant($"; content 0x{ContentHash:X16})")).ToString();
    }

    /// <summary>
    /// The three parts as one number. The parts are written out as the short text a mismatch message would
    /// read, so what went into the number is exactly what the comparison can name.
    /// </summary>
    private static ulong ValueOf(
        ImmutableArray<FingerprintedPack> packs,
        ImmutableArray<FingerprintedModule> modules,
        ulong contentHash)
    {
        var text = new StringBuilder();
        foreach (var pack in packs)
        {
            text.Append("pack ").Append(pack.Id).Append(' ').Append(pack.Version.ToString()).Append('\n');
        }

        foreach (var module in modules)
        {
            text.Append("module ").Append(module.Id.ToString()).Append(' ')
                .Append(module.Version.ToString()).Append('\n');
        }

        text.Append("content ").Append(Invariant($"0x{contentHash:X16}")).Append('\n');
        return StateHash.Of(Encoding.UTF8.GetBytes(text.ToString()));
    }

    private static ImmutableArray<FingerprintedModule> ById(IReadOnlyList<FingerprintedModule> modules)
    {
        var ids = new NamespacedId[modules.Count];
        var sorted = new FingerprintedModule[modules.Count];
        for (var at = 0; at < modules.Count; at++)
        {
            ids[at] = modules[at].Id;
            sorted[at] = modules[at];
        }

        Array.Sort(ids, sorted);
        return [.. sorted];
    }

    /// <summary>
    /// Each file of the canonical form hashed on its own, path and text apart, and those hashes hashed
    /// together as a world folds its stores' hashes (WorldStateHashes.Over): the whole form never has to be
    /// one buffer. The hashes are written little-endian whatever the machine is, because two machines
    /// compare this number.
    /// </summary>
    private static ulong HashOf(CanonicalContent form)
    {
        var hashes = new byte[form.Files.Length * 2 * sizeof(ulong)];
        var at = hashes.AsSpan();
        foreach (var file in form.Files)
        {
            BinaryPrimitives.WriteUInt64LittleEndian(at, StateHash.Of(Encoding.UTF8.GetBytes(file.Path)));
            BinaryPrimitives.WriteUInt64LittleEndian(
                at[sizeof(ulong)..], StateHash.Of(Encoding.UTF8.GetBytes(file.Text)));
            at = at[(2 * sizeof(ulong))..];
        }

        return StateHash.Of(hashes);
    }

    private static void AppendList(StringBuilder text, int count, Func<int, string> entry)
    {
        if (count == 0)
        {
            text.Append("none");
            return;
        }

        for (var at = 0; at < count; at++)
        {
            text.Append(at == 0 ? string.Empty : ", ").Append(entry(at));
        }
    }

    // Positions as a reader counts them, from one, and with the length beside each so two lists of
    // different lengths read as what they are.
    private static string AtPosition(FingerprintedPack pack, int at, int of) =>
        Invariant($"pack '{pack.Id}' {pack.Version} at position {at + 1} of {of}");

    private static string NoPackAtPosition(int at, int of) =>
        Invariant($"no pack at position {at + 1} of {of}");

    private static string Text(FingerprintedModule module) =>
        Invariant($"module '{module.Id}' version {module.Version}");

    private static string NoModule(NamespacedId id) => Invariant($"no module '{id}'");

    /// <summary>
    /// A pack one side loaded and the other did not, named with its version on the side that has it,
    /// whatever position it sits at: one added mod reads as that mod, not as every pack after it moving.
    /// </summary>
    private static ContentDifference? ThePackEitherSideIsMissing(
        ImmutableArray<FingerprintedPack> here, ImmutableArray<FingerprintedPack> there, bool mine)
    {
        foreach (var pack in here)
        {
            if (!Holds(there, pack.Id))
            {
                var named = Invariant($"pack '{pack.Id}' {pack.Version}");
                var missing = Invariant($"pack '{pack.Id}' missing");
                return new ContentDifference(ThePackList, mine ? named : missing, mine ? missing : named);
            }
        }

        return null;
    }

    private static bool Holds(ImmutableArray<FingerprintedPack> packs, string id)
    {
        foreach (var pack in packs)
        {
            if (string.Equals(pack.Id, id, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private ContentDifference? ThePackDifferenceFrom(ContentFingerprint other) =>
        ThePackEitherSideIsMissing(Packs, other.Packs, mine: true)
            ?? ThePackEitherSideIsMissing(other.Packs, Packs, mine: false)
            ?? ThePackOutOfPlaceIn(other);

    // Both sides hold the same pack IDs by here, so a difference is a pack in another place in the load order
    // or at another version: the position tells a reader which it is. The lengths are equal for any list a
    // load produced, but one read off the wire may hold a pack twice, so the walk stops at the shorter list
    // and whatever is past its end is the difference.
    private ContentDifference? ThePackOutOfPlaceIn(ContentFingerprint other)
    {
        var shared = int.Min(Packs.Length, other.Packs.Length);
        for (var at = 0; at < shared; at++)
        {
            if (Packs[at] != other.Packs[at])
            {
                return new ContentDifference(
                    ThePackList,
                    AtPosition(Packs[at], at, Packs.Length),
                    AtPosition(other.Packs[at], at, other.Packs.Length));
            }
        }

        if (Packs.Length == other.Packs.Length)
        {
            return null;
        }

        var longer = Packs.Length > other.Packs.Length;
        var named = longer
            ? AtPosition(Packs[shared], shared, Packs.Length)
            : AtPosition(other.Packs[shared], shared, other.Packs.Length);
        var none = NoPackAtPosition(shared, longer ? other.Packs.Length : Packs.Length);
        return new ContentDifference(ThePackList, longer ? named : none, longer ? none : named);
    }

    /// <summary>
    /// The first module ID one side registered and the other did not, or the first they both registered at
    /// different versions. Both lists are held by ID, so one walk over the two finds it.
    /// </summary>
    private ContentDifference? TheModuleDifferenceFrom(ContentFingerprint other)
    {
        int here = 0, there = 0;
        while (here < Modules.Length && there < other.Modules.Length)
        {
            var order = Modules[here].Id.CompareTo(other.Modules[there].Id);
            if (order < 0)
            {
                return new ContentDifference(
                    TheModuleList, Text(Modules[here]), NoModule(Modules[here].Id));
            }

            if (order > 0)
            {
                return new ContentDifference(
                    TheModuleList, NoModule(other.Modules[there].Id), Text(other.Modules[there]));
            }

            if (Modules[here].Version != other.Modules[there].Version)
            {
                return new ContentDifference(TheModuleList, Text(Modules[here]), Text(other.Modules[there]));
            }

            here++;
            there++;
        }

        if (here < Modules.Length)
        {
            return new ContentDifference(TheModuleList, Text(Modules[here]), NoModule(Modules[here].Id));
        }

        return there < other.Modules.Length
            ? new ContentDifference(
                TheModuleList, NoModule(other.Modules[there].Id), Text(other.Modules[there]))
            : null;
    }

    private ContentDifference? TheContentDifferenceFrom(ContentFingerprint other) =>
        ContentHash == other.ContentHash
            ? null
            : new ContentDifference(
                TheContentHash,
                Invariant($"0x{ContentHash:X16}"),
                Invariant($"0x{other.ContentHash:X16}"));
}
