// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Core;
using static Economicon.Sim.ContentDifference;
using static System.FormattableString;

namespace Economicon.Sim;

/// <summary>
/// Why two content fingerprints are not the same one: the first of the four parts that differs, with what
/// each side holds there. Session starts, saves and replays all refuse by this one walk, so the wording of
/// every side of every part lives here and nowhere else.
/// </summary>
public sealed partial class ContentFingerprint
{

    /// <summary>
    /// Why this fingerprint is not <paramref name="other"/>, naming the first of the four parts that
    /// differs and the first difference in it, or null when all four agree.
    /// </summary>
    public string? ReasonItDiffersFrom(ContentFingerprint other) => FirstDifferenceFrom(other)?.Reason;

    /// <summary>
    /// The first of the four parts that differs from <paramref name="other"/> and what each side has there,
    /// or null when all four agree. The parts are walked in the order they are listed in - packs, modules,
    /// the code and then the content hash - so a difference in the hash means the two hold the same packs,
    /// modules and code. The code is walked before the content hash because a rebuilt mod usually carries
    /// edited defs too, and the rebuild is the thing its player did.
    /// </summary>
    public ContentDifference? FirstDifferenceFrom(ContentFingerprint other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return ThePackDifferenceFrom(other)
            ?? TheModuleDifferenceFrom(other)
            ?? TheCodeItDiffersFrom(other)
            ?? TheContentDifferenceFrom(other);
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

    private static string Text(FingerprintedCode assembly) =>
        Invariant($"pack '{assembly.PackId}' file '{assembly.Path}' 0x{assembly.Hash:X16}");

    private static string NoFile(FingerprintedCode assembly) =>
        Invariant($"pack '{assembly.PackId}' has no file '{assembly.Path}'");

    /// <summary>
    /// A pack that brought code on one side and none on the other, named as that pack: a mod whose code one
    /// side could not load, or a headless side against a side that drew, reads as the pack it is and not as
    /// every file of every pack after it in the order having moved.
    /// </summary>
    private static ContentDifference? ThePackWhoseCodeEitherSideIsMissing(
        ImmutableArray<FingerprintedCode> here, ImmutableArray<FingerprintedCode> there, bool mine)
    {
        foreach (var assembly in here)
        {
            if (!HoldsCodeOf(there, assembly.PackId))
            {
                var named = Invariant($"the code of pack '{assembly.PackId}'");
                var missing = Invariant($"no code from pack '{assembly.PackId}'");
                return new ContentDifference(ThePackCode, mine ? named : missing, mine ? missing : named);
            }
        }

        return null;
    }

    private static bool HoldsCodeOf(ImmutableArray<FingerprintedCode> code, string packId)
    {
        foreach (var assembly in code)
        {
            if (string.Equals(assembly.PackId, packId, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The first difference in the code the packs brought, whatever the other three parts say, or null when
    /// both sides loaded the same bytes from the same files of the same packs. A loaded save is what this
    /// answers for: a mod rebuilt under its old version is not a changed module and does not refuse the save,
    /// so the one thing a build owes the player there is to name the pack whose code moved.
    /// </summary>
    /// <param name="other">The fingerprint to compare this one's code against.</param>
    /// <exception cref="ArgumentNullException"><paramref name="other"/> is null.</exception>
    public ContentDifference? TheCodeDifferenceFrom(ContentFingerprint other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return TheCodeItDiffersFrom(other);
    }

    private ContentDifference? TheCodeItDiffersFrom(ContentFingerprint other) =>
        ThePackWhoseCodeEitherSideIsMissing(Code, other.Code, mine: true)
            ?? ThePackWhoseCodeEitherSideIsMissing(other.Code, Code, mine: false)
            ?? TheFileOutOfPlaceIn(other);

    /// <summary>
    /// The first file the two sides do not agree on, by here: both brought code from the same packs, so a
    /// difference is a file one side has and the other has not - a private library a new build needs - or
    /// one file of one pack whose bytes are not the same bytes, which is a rebuilt mod. Both lists are held
    /// by pack and file, so one walk over the two finds it.
    /// </summary>
    private ContentDifference? TheFileOutOfPlaceIn(ContentFingerprint other)
    {
        int here = 0, there = 0;
        while (here < Code.Length && there < other.Code.Length)
        {
            var order = Code[here].CompareTo(other.Code[there]);
            if (order == 0)
            {
                here++;
                there++;
                continue;
            }

            // The two keys differ, and the lower of them is a file the other side does not have at all
            // unless it is the same file at another hash, which is what a rebuild leaves.
            var lower = order < 0;
            if (string.Equals(Code[here].Path, other.Code[there].Path, StringComparison.Ordinal)
                && string.Equals(Code[here].PackId, other.Code[there].PackId, StringComparison.Ordinal))
            {
                return new ContentDifference(ThePackCode, Text(Code[here]), Text(other.Code[there]));
            }

            return lower
                ? new ContentDifference(ThePackCode, Text(Code[here]), NoFile(Code[here]))
                : new ContentDifference(ThePackCode, NoFile(other.Code[there]), Text(other.Code[there]));
        }

        if (here < Code.Length)
        {
            return new ContentDifference(ThePackCode, Text(Code[here]), NoFile(Code[here]));
        }

        return there < other.Code.Length
            ? new ContentDifference(ThePackCode, NoFile(other.Code[there]), Text(other.Code[there]))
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
