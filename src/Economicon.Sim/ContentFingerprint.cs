// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Text;
using Economicon.Content;
using Economicon.Core;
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

    /// <summary>The number as a save, a log line or a mismatch message carries it: always sixteen digits.</summary>
    public override string ToString() => Invariant($"0x{Value:X16}");

    /// <summary>
    /// Why this fingerprint is not <paramref name="other"/>, naming the first of the three parts that
    /// differs and the first difference in it, or null when all three agree.
    /// </summary>
    public string? ReasonItDiffersFrom(ContentFingerprint other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return ReasonThePacksDiffer(other) ?? ReasonTheModulesDiffer(other) ?? ReasonTheContentDiffers(other);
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

    private string? ReasonThePacksDiffer(ContentFingerprint other)
    {
        if (Packs.Length != other.Packs.Length)
        {
            return Invariant(
                $"the pack list differs: {Packs.Length} packs here and {other.Packs.Length} in the other fingerprint.");
        }

        for (var at = 0; at < Packs.Length; at++)
        {
            if (Packs[at] != other.Packs[at])
            {
                return Invariant(
                    $"the pack list differs: pack {at} is '{Packs[at].Id}' {Packs[at].Version} here and '{other.Packs[at].Id}' {other.Packs[at].Version} in the other fingerprint.");
            }
        }

        return null;
    }

    private string? ReasonTheModulesDiffer(ContentFingerprint other)
    {
        if (Modules.Length != other.Modules.Length)
        {
            return Invariant(
                $"the module list differs: {Modules.Length} modules here and {other.Modules.Length} in the other fingerprint.");
        }

        for (var at = 0; at < Modules.Length; at++)
        {
            if (Modules[at] != other.Modules[at])
            {
                return Invariant(
                    $"the module list differs: module {at} is '{Modules[at].Id}' {Modules[at].Version} here and '{other.Modules[at].Id}' {other.Modules[at].Version} in the other fingerprint.");
            }
        }

        return null;
    }

    private string? ReasonTheContentDiffers(ContentFingerprint other) =>
        ContentHash == other.ContentHash
            ? null
            : Invariant(
                $"the content hash differs: 0x{ContentHash:X16} here and 0x{other.ContentHash:X16} in the other fingerprint.");
}
