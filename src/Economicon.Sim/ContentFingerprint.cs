// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Text;
using Economicon.Content;
using Economicon.Core;
using static System.FormattableString;

namespace Economicon.Sim;

/// <summary>
/// What content a run was made with, as one number and the four parts it is made of: the packs with their
/// versions in load order, the modules with their versions, the code those packs brought with a hash over
/// the bytes of every assembly that was loaded, and a hash over the canonical form of every resolved def.
/// Two runs that agree on all four run the same rules, so a save, a replay or a joining client compares the
/// number first and the parts to say what differs.
/// <para>
/// What the sim does not depend on stays out: where the packs lie on disk, which file of a pack declared a
/// def, the order the file system lists those files, where a rule sat in its file, why the load order came
/// out as it did, and what a module says it depends on. Everything a pack declares about itself is in,
/// including the versions it asks of others, because a load that resolves them differently is a different
/// load.
/// </para>
/// </summary>
public sealed partial class ContentFingerprint
{
    private ContentFingerprint(
        ImmutableArray<FingerprintedPack> packs,
        ImmutableArray<FingerprintedModule> modules,
        ImmutableArray<FingerprintedCode> code,
        ulong contentHash)
    {
        Packs = packs;
        Modules = modules;
        Code = code;
        ContentHash = contentHash;
        Value = ValueOf(packs, modules, code, contentHash);
    }

    /// <summary>The packs of the load, with their versions, in the order they were loaded in.</summary>
    public ImmutableArray<FingerprintedPack> Packs { get; }

    /// <summary>
    /// The modules of the run, with their versions, by ID: a host's own registration order is sorted before
    /// anything registers (ModuleOrder), so the order it hands them in here must not change the number.
    /// </summary>
    public ImmutableArray<FingerprintedModule> Modules { get; }

    /// <summary>
    /// Every assembly the run's packs brought, held by pack and then by file: a load's own order is the
    /// packs' load order, which the pack list already carries, so the order it hands them in here must not
    /// move the number. Empty where no pack of the run brought code, which is every run without code mods.
    /// </summary>
    public ImmutableArray<FingerprintedCode> Code { get; }

    /// <summary>A hash over the canonical form of every resolved def of every registered def type.</summary>
    public ulong ContentHash { get; }

    /// <summary>The four parts as one number, which is what two runs compare first.</summary>
    public ulong Value { get; }

    /// <summary>
    /// The fingerprint of a load that read <paramref name="packs"/> with <paramref name="defTypes"/>, run by
    /// a host that registered <paramref name="modules"/> and loaded <paramref name="code"/>. The same three
    /// inputs the canonical form is taken over, so a caller cannot fingerprint one load's content against
    /// another's packs. <paramref name="code"/> is empty for a host that loads no pack code at all, and for
    /// every run whose packs carry none: that run's number is the number it was before the part existed.
    /// </summary>
    public static ContentFingerprint Of(
        ContentLoad content,
        PackSet packs,
        DefTypeRegistry defTypes,
        IReadOnlyList<FingerprintedModule> modules,
        IReadOnlyList<FingerprintedCode> code)
    {
        ArgumentNullException.ThrowIfNull(packs);
        ArgumentNullException.ThrowIfNull(modules);
        ArgumentNullException.ThrowIfNull(code);
        var form = CanonicalContent.Of(content, packs, defTypes);
        var listed = ImmutableArray.CreateBuilder<FingerprintedPack>(packs.Packs.Length);
        foreach (var pack in packs.Packs)
        {
            listed.Add(new FingerprintedPack(pack.Manifest.Id, pack.Manifest.Version));
        }

        return new ContentFingerprint(
            listed.MoveToImmutable(), ById(modules), ByPackAndFile(code), HashOf(form));
    }

    /// <summary>
    /// The fingerprint of the parts themselves, for a fingerprint that arrives as its parts: out of a save,
    /// off a joining peer's claim. The number is computed from the parts here as it is anywhere else, so a
    /// peer cannot claim a number its parts do not add up to. <paramref name="code"/> is empty where the
    /// format being read holds no code part, which is every save and replay written before it existed.
    /// </summary>
    public static ContentFingerprint Of(
        IReadOnlyList<FingerprintedPack> packs,
        IReadOnlyList<FingerprintedModule> modules,
        IReadOnlyList<FingerprintedCode> code,
        ulong contentHash)
    {
        ArgumentNullException.ThrowIfNull(packs);
        ArgumentNullException.ThrowIfNull(modules);
        ArgumentNullException.ThrowIfNull(code);
        return new ContentFingerprint([.. packs], ById(modules), ByPackAndFile(code), contentHash);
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

        return new ContentFingerprint([], ById(listed), [], StateHash.Of([]));
    }

    /// <summary>The number as a save, a log line or a mismatch message carries it: always sixteen digits.</summary>
    public override string ToString() => Invariant($"0x{Value:X16}");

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

        // Named only where a pack brought code: a run without code mods has no code to spell out, and its
        // refusals read exactly as they read before the part existed (goal.md, *Nothing moves without code
        // mods*).
        if (!Code.IsEmpty)
        {
            text.Append("; code: ");
            AppendList(
                text, Code.Length, at => Invariant($"'{Code[at].PackId}' '{Code[at].Path}' 0x{Code[at].Hash:X16}"));
        }

        return text.Append(Invariant($"; content 0x{ContentHash:X16})")).ToString();
    }

    /// <summary>
    /// The four parts as one number. The parts are written out as the short text a mismatch message would
    /// read, so what went into the number is exactly what the comparison can name. An empty code part writes
    /// no line at all, so a load with no code mod hashes the bytes it hashed before the part existed.
    /// </summary>
    private static ulong ValueOf(
        ImmutableArray<FingerprintedPack> packs,
        ImmutableArray<FingerprintedModule> modules,
        ImmutableArray<FingerprintedCode> code,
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

        foreach (var assembly in code)
        {
            text.Append("code ").Append(assembly.PackId).Append(' ').Append(assembly.Path).Append(' ')
                .Append(Invariant($"0x{assembly.Hash:X16}")).Append('\n');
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
    /// The code in the one order a fingerprint holds it in (<see cref="FingerprintedCode.CompareTo"/>): a
    /// load lists it in pack load order and a save or a claim in whatever order it was written in, and none
    /// of those may move the number.
    /// </summary>
    private static ImmutableArray<FingerprintedCode> ByPackAndFile(IReadOnlyList<FingerprintedCode> code)
    {
        if (code.Count == 0)
        {
            return [];
        }

        var sorted = new FingerprintedCode[code.Count];
        for (var at = 0; at < code.Count; at++)
        {
            sorted[at] = code[at];
        }

        Array.Sort(sorted);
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

}
