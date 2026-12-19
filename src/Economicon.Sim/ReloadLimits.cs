// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Globalization;

using Economicon.Content;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The reloads a running world will not take: a candidate whose def IDs are not the ones in use, one that
/// changes what a world reads or compiles only while it is being built, and any reload in a session of more
/// than one peer. A host asks here before it stages a candidate, so every host refuses the same edits for the same
/// named reasons (work/m3-hot-reload/goal.md, "Reload limits").
/// </summary>
public static class ReloadLimits
{
    /// <summary>
    /// The most IDs one refusal lists, the rest counted in its message: a pack dropped from a mod list
    /// removes every def it brought, and a refusal is a line a host logs, not a listing
    /// (.claude/rules/visibility.md, "Output is bounded").
    /// </summary>
    public const int MostIdsNamed = 10;

    /// <summary>
    /// Why a session of <paramref name="peers"/> peers cannot reload, or <see langword="null"/> when it
    /// can. Asked before a candidate is read: a session that cannot reload has no use for one.
    /// </summary>
    public static ReloadRefusal? RefusalForPeers(int peers)
    {
        if (peers <= 1)
        {
            return null;
        }

        var count = peers.ToString(CultureInfo.InvariantCulture);
        return new ReloadRefusal(
            new NamespacedId(ContentReloads.SeveralPeers),
            [],
            $"A reload cannot run in a session of {count} peers: every peer would have to load the same "
            + "content and apply it at the same tick.");
    }

    /// <summary>
    /// Why <paramref name="candidate"/> cannot replace <paramref name="inUse"/>, or nothing when it can.
    /// Both are read, not the world itself: a reload that was applied passed this same check, so it left the
    /// def IDs, the world settings and the tunable defaults of the content the host loaded exactly as they
    /// were, and the verdict is the same whichever of the two the candidate is compared against
    /// (work/m3-hot-reload/progress.md, T5).
    /// </summary>
    /// <param name="inUse">The database the host loaded and the world runs on.</param>
    /// <param name="inUseRules">The rules compiled by that same load, which the world's systems evaluate.</param>
    /// <param name="candidate">The database a prepared candidate carries.</param>
    /// <param name="candidateRules">The rules compiled by the candidate's load.</param>
    public static ImmutableArray<ReloadRefusal> RefusalsForContent(
        DefDatabase inUse, CompiledRules inUseRules, DefDatabase candidate, CompiledRules candidateRules)
    {
        ArgumentNullException.ThrowIfNull(inUse);
        ArgumentNullException.ThrowIfNull(candidate);

        var refusals = ImmutableArray.CreateBuilder<ReloadRefusal>();
        AddIdRefusals(refusals, inUse, candidate);
        // Added or removed IDs already explain why their resulting slot shifts cannot be applied.
        if (refusals.Count == 0)
        {
            AddChangedIdRefusal(refusals, inUse, candidate, compareTypes: false);
        }

        AddChangedIdRefusal(refusals, inUse, candidate, compareTypes: true);
        AddSettingsRefusal(refusals, inUse, candidate);
        AddTunableRefusal(refusals, inUse, candidate);
        AddRuleRefusal(refusals, inUseRules, candidateRules);
        return refusals.DrainToImmutable();
    }

    private static void AddIdRefusals(
        ImmutableArray<ReloadRefusal>.Builder refusals, DefDatabase inUse, DefDatabase candidate)
    {
        var added = ImmutableArray.CreateBuilder<string>();
        var addedInAll = CountIdsMissingFrom(inUse, candidate, added);
        if (addedInAll > 0)
        {
            var named = added.DrainToImmutable();
            refusals.Add(new ReloadRefusal(
                new NamespacedId(ContentReloads.DefsAdded),
                named,
                Saying(
                    $"A reload cannot add content: the candidate has {DefIds(addedInAll)} the content in use has not",
                    addedInAll,
                    named)));
        }

        var removed = ImmutableArray.CreateBuilder<string>();
        var removedInAll = CountIdsMissingFrom(candidate, inUse, removed);
        if (removedInAll > 0)
        {
            var named = removed.DrainToImmutable();
            refusals.Add(new ReloadRefusal(
                new NamespacedId(ContentReloads.DefsRemoved),
                named,
                Saying(
                    $"A reload cannot remove content: the content in use has {DefIds(removedInAll)} the candidate has not",
                    removedInAll,
                    named)));
        }
    }

    private static void AddChangedIdRefusal(
        ImmutableArray<ReloadRefusal>.Builder refusals, DefDatabase inUse, DefDatabase candidate, bool compareTypes)
    {
        var changed = ImmutableArray.CreateBuilder<string>();
        var inAll = 0;
        for (var slot = 0; slot < inUse.Count; slot++)
        {
            var id = inUse.IdAt(slot);
            if (!candidate.TryGetSlot(id, out var other))
            {
                continue;
            }

            var differs = compareTypes
                ? inUse.Get<object>(slot).GetType() != candidate.Get<object>(other).GetType()
                : slot != other;
            if (!differs)
            {
                continue;
            }

            inAll++;
            if (changed.Count < MostIdsNamed)
            {
                changed.Add(id.ToString());
            }
        }

        if (inAll > 0)
        {
            var named = changed.DrainToImmutable();
            refusals.Add(new ReloadRefusal(
                new NamespacedId(compareTypes ? ContentReloads.DefTypesChanged : ContentReloads.DefSlotsChanged),
                named,
                Saying(
                    compareTypes
                        ? "A reload cannot change an existing def ID's runtime type"
                        : "A reload cannot move an existing def ID to another slot",
                    inAll,
                    named)));
        }
    }

    private static void AddSettingsRefusal(
        ImmutableArray<ReloadRefusal>.Builder refusals, DefDatabase inUse, DefDatabase candidate)
    {
        var changed = ImmutableArray.CreateBuilder<string>();
        var inAll = 0;
        var settings = candidate.AllOf<WorldSettingsDef>();
        for (var at = 0; at < settings.Length; at++)
        {
            inAll += ChangedFieldsOf(inUse, candidate, settings[at].Id, changed);
        }

        if (inAll == 0)
        {
            return;
        }

        var named = changed.DrainToImmutable();
        refusals.Add(new ReloadRefusal(
            new NamespacedId(ContentReloads.WorldSettingsChanged),
            named,
            Saying(
                "A reload cannot change a world's settings, which a world reads once, while it is built",
                inAll,
                named)));
    }

    private static void AddTunableRefusal(
        ImmutableArray<ReloadRefusal>.Builder refusals, DefDatabase inUse, DefDatabase candidate)
    {
        var changed = ImmutableArray.CreateBuilder<string>();
        var tunables = ImmutableArray.CreateBuilder<string>();
        var inAll = 0;
        var defaults = TunableDefaultsOf(candidate);
        for (var at = 0; at < defaults.Length; at++)
        {
            var fields = ChangedFieldsOf(inUse, candidate, defaults[at].Id, changed);
            if (fields == 0)
            {
                continue;
            }

            inAll += fields;
            if (tunables.Count < MostIdsNamed)
            {
                tunables.Add(defaults[at].Tunable);
            }
        }

        if (inAll == 0)
        {
            return;
        }

        var named = changed.DrainToImmutable();
        refusals.Add(new ReloadRefusal(
            new NamespacedId(ContentReloads.TunableDefaultChanged),
            named,
            Saying(
                $"A reload cannot change the default of {string.Join(", ", tunables)}, which a world reads "
                + "once, while it is built",
                inAll,
                named)));
    }

    /// <summary>
    /// Why a candidate whose rules compile to something else cannot replace the content in use. A world's
    /// systems take the compiled rules they evaluate when their module registers and size their working space
    /// from them, so swapping the database alone would leave the old formula running while the reload
    /// reported the edit as applied (work/m3-hot-reload/progress.md, T9).
    /// </summary>
    private static void AddRuleRefusal(
        ImmutableArray<ReloadRefusal>.Builder refusals, CompiledRules inUse, CompiledRules candidate)
    {
        var changed = RuleChanges.Between(inUse, candidate);
        if (changed.IsEmpty)
        {
            return;
        }

        var named = changed.Length <= MostIdsNamed ? changed : ImmutableArray.Create(changed, 0, MostIdsNamed);
        refusals.Add(new ReloadRefusal(
            new NamespacedId(ContentReloads.RulesChanged),
            named,
            Saying(
                "A reload cannot change a rule, which a world's systems take and size their working space "
                + "from once, while they register",
                changed.Length,
                named)));
    }

    /// <summary>
    /// Every def that sets a tunable's default, of either kind, with the tunable it sets. Read out as pairs
    /// so the comparison above is one loop over one array and needs no delegate: a cached lambda or method
    /// group would be static state in a simulation assembly (.claude/rules/determinism.md).
    /// </summary>
    private static ImmutableArray<(NamespacedId Id, string Tunable)> TunableDefaultsOf(DefDatabase defs)
    {
        var defaults = ImmutableArray.CreateBuilder<(NamespacedId, string)>();
        var whole = defs.AllOf<TunableDefaultWholeDef>();
        for (var at = 0; at < whole.Length; at++)
        {
            defaults.Add((whole[at].Id, whole[at].Def.Tunable));
        }

        var fixedPoint = defs.AllOf<TunableDefaultFixedDef>();
        for (var at = 0; at < fixedPoint.Length; at++)
        {
            defaults.Add((fixedPoint[at].Id, fixedPoint[at].Def.Tunable));
        }

        return defaults.DrainToImmutable();
    }

    /// <summary>
    /// How many fields the def called <paramref name="id"/> holds differently in the two databases, naming
    /// them as <c>pack:name.field</c>. A def one of them has not is no change here: that is an added or a
    /// removed ID, which is refused on its own.
    /// </summary>
    private static int ChangedFieldsOf(
        DefDatabase inUse, DefDatabase candidate, NamespacedId id, ImmutableArray<string>.Builder changed)
    {
        if (!inUse.TryGetSlot(id, out var before) || !candidate.TryGetSlot(id, out var after))
        {
            return 0;
        }

        // Read out field by field rather than compared as records, so the refusal can name what changed, and
        // so a def whose type the candidate changed reads as changed fields rather than throwing here.
        var was = inUse.FieldsOf(before);
        var now = candidate.FieldsOf(after);
        var inAll = 0;
        var shared = was.Length < now.Length ? was.Length : now.Length;
        for (var at = 0; at < shared; at++)
        {
            if (string.Equals(was[at].Path, now[at].Path, StringComparison.Ordinal)
                && string.Equals(was[at].Value, now[at].Value, StringComparison.Ordinal))
            {
                continue;
            }

            inAll++;
            Name(id, now[at].Path, changed);
        }

        // A field a def file leaves out is read out by neither side, so one def can hold more fields than
        // the other; the fields past the shorter of the two changed as surely as the ones before them.
        for (var at = shared; at < was.Length; at++)
        {
            inAll++;
            Name(id, was[at].Path, changed);
        }

        for (var at = shared; at < now.Length; at++)
        {
            inAll++;
            Name(id, now[at].Path, changed);
        }

        return inAll;
    }

    /// <summary>
    /// How many of <paramref name="defs"/>' IDs <paramref name="other"/> has not, naming the first
    /// <see cref="MostIdsNamed"/> of them in slot order.
    /// </summary>
    private static int CountIdsMissingFrom(
        DefDatabase other, DefDatabase defs, ImmutableArray<string>.Builder named)
    {
        var missing = 0;
        for (var slot = 0; slot < defs.Count; slot++)
        {
            var id = defs.IdAt(slot);
            if (other.TryGetSlot(id, out _))
            {
                continue;
            }

            missing++;
            if (named.Count < MostIdsNamed)
            {
                named.Add(id.ToString());
            }
        }

        return missing;
    }

    private static void Name(NamespacedId id, string path, ImmutableArray<string>.Builder changed)
    {
        if (changed.Count < MostIdsNamed)
        {
            changed.Add($"{id}.{path}");
        }
    }

    /// <summary>
    /// <paramref name="what"/> followed by the IDs the refusal names and, where more were left out, how many
    /// (<see cref="MostIdsNamed"/>).
    /// </summary>
    private static string Saying(string what, int inAll, ImmutableArray<string> named) =>
        inAll > named.Length
            ? string.Create(
                CultureInfo.InvariantCulture,
                $"{what}: {string.Join(", ", named)}, and {inAll - named.Length} more.")
            : $"{what}: {string.Join(", ", named)}.";

    private static string DefIds(int count) =>
        count == 1 ? "1 def ID" : string.Create(CultureInfo.InvariantCulture, $"{count} def IDs");
}
