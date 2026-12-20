// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Globalization;
using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// What every def inherits: a def that names another def of its own type in <c>parent</c> resolves to its
/// parent's resolved fields with its own written over them (<see cref="MergedFields"/>), through as many
/// levels as <see cref="MaxDepth"/> allows. A def is resolved once and the defs below it are resolved over
/// that form, so a chain of ten costs ten merges and not fifty.
/// </summary>
/// <remarks>
/// The chain is walked up and then merged back down, never by a method that calls itself: a pack is
/// untrusted input (design section 8) and may name a chain as long as it has defs, which one stack frame per
/// link would overflow long before <see cref="MaxDepth"/> refused it (goal.md, "Rejected").
/// <para>
/// Nothing follows from a def that cannot be resolved: the def whose own parent is missing, of another type
/// or in a circle is told so, and every def hanging below it is left unresolved and unbound with no fault of
/// its own, so one broken parent is one fault however many defs inherit from it (design section 7).
/// </para>
/// </remarks>
internal sealed class DefParents
{
    /// <summary>
    /// The most defs a def may have above it in its parent chain. Three times the deepest chain anything in
    /// this repo writes (the benchmark shape's three levels) and five times the sample packs', so no content
    /// a game ships meets it, while it bounds both the merges one def costs and the memory a resolved def
    /// takes - a def at the limit is sixteen merged field lists deep. A pack past it is told the number.
    /// </summary>
    public const int MaxDepth = 16;

    private readonly List<DeclaredDef> _declared;
    private readonly DefOperations _operations;
    private readonly ICollection<ContentError> _faults;

    // Every def by its ID, which is how a parent field finds one: by the ID alone, whatever pack declared
    // it, so a mod's def inherits from the base game's (design principle 3). Read by lookup only - what a
    // dictionary's own order is never decides anything here.
    private readonly Dictionary<NamespacedId, int> _at;

    private readonly Standing[] _standing;
    private readonly WrittenFields?[] _resolved;

    // How many defs are above each one, counted as it resolves, so the limit is judged from the root of the
    // chain down and the def that is one too deep is the def that is told so.
    private readonly int[] _above;

    // The chain being walked, from the def it started at up to the highest def that is not resolved yet.
    // One list for the whole load rather than one per def.
    private readonly List<int> _path = [];

    private DefParents(DefOperations operations, ICollection<ContentError> faults)
    {
        var declared = operations.Defs;
        _declared = declared;
        _operations = operations;
        _faults = faults;
        _at = new Dictionary<NamespacedId, int>(declared.Count);
        _standing = new Standing[declared.Count];
        _resolved = new WrittenFields?[declared.Count];
        _above = new int[declared.Count];
        for (var def = 0; def < declared.Count; def++)
        {
            // One def per ID: the operations of every pack have been applied already, so a def an earlier
            // pack declared and a later one replaced is gone by now (DefOperations).
            _at[declared[def].Id] = def;
        }
    }

    /// <summary>
    /// Resolves every def that names a parent and checks every def into <paramref name="found"/> at the place
    /// it was declared at, reporting what cannot be resolved to <paramref name="faults"/>. A def that names
    /// no parent is its own resolved form, and is checked here only when a later pack's operation changed it:
    /// otherwise the record it checked to in the binding stage stands.
    /// </summary>
    public static void Resolve(
        DefOperations operations,
        DefBinder binder,
        List<CheckedDef?> found,
        ICollection<ContentError> faults)
    {
        ArgumentNullException.ThrowIfNull(operations);

        var parents = new DefParents(operations, faults);
        parents.ResolveEach();
        parents.CheckTheResolved(binder, found);
    }

    private void ResolveEach()
    {
        for (var def = 0; def < _declared.Count; def++)
        {
            if (_declared[def].Parent is null)
            {
                _standing[def] = Standing.Resolved;
            }
        }

        for (var def = 0; def < _declared.Count; def++)
        {
            if (_standing[def] == Standing.NotYet)
            {
                Walk(def);
            }
        }
    }

    // Up the chain from one def, as far as the first def that is resolved already, and then back down.
    private void Walk(int from)
    {
        _path.Clear();
        var now = from;
        while (_standing[now] != Standing.Resolved)
        {
            if (!CanGoOn(now))
            {
                return;
            }

            _standing[now] = Standing.Walking;
            _path.Add(now);
            if (TheParentOf(now) is not { } parent)
            {
                return;
            }

            now = parent;
        }

        MergeDown(now);
    }

    // Whether the walk may go on through this def: a def already given up on, and a def the walk is already
    // standing on - which is a circle - end it, and everything walked through is given up on with it.
    private bool CanGoOn(int now)
    {
        if (_standing[now] == Standing.Failed)
        {
            GiveUpOn(_path.Count - 1);
            return false;
        }

        if (_standing[now] == Standing.Walking)
        {
            _faults.Add(ACircle(_path.IndexOf(now)));
            GiveUpOn(_path.Count - 1);
            return false;
        }

        return true;
    }

    // The def this one names as its parent, or null when it names one that cannot be a parent of it.
    private int? TheParentOf(int now)
    {
        var def = _declared[now];
        var parent = def.Parent!.Value;
        if (!_at.TryGetValue(parent.Id, out var found))
        {
            _faults.Add(NoSuchParent(def, parent));
            GiveUpOn(_path.Count - 1);
            return null;
        }

        if (_declared[found].TypeId != def.TypeId)
        {
            _faults.Add(Fault(
                ContentErrorKind.WrongFieldType,
                parent.Where,
                $"'{def.Id}' is a '{def.TypeId}' and names '{parent.Id}', a '{_declared[found].TypeId}', as "
                + "its parent: a def inherits from a def of its own type",
                [def.TypeId.ToString(), def.Id.ToString(), parent.Id.ToString()]) with
            {
                Also = _declared[found].Fields.Where,
            });
            GiveUpOn(_path.Count - 1);
            return null;
        }

        return found;
    }

    // A parent that is not there because a pack took it away names that pack, so a modder who removed a def
    // other defs inherit from is told what his remove did rather than only that something is missing.
    private ContentError NoSuchParent(DeclaredDef def, DefParent parent)
    {
        var ids = ImmutableArray.Create(
            def.TypeId.ToString(), def.Id.ToString(), parent.Id.ToString());
        if (_operations.Removed.TryGetValue(parent.Id, out var gone))
        {
            return Fault(
                ContentErrorKind.MissingParent,
                parent.Where,
                $"'{def.Id}' names '{parent.Id}' as its parent, and the pack '{gone.Pack}' removed it",
                ids) with
            { Also = gone };
        }

        return Fault(
            ContentErrorKind.MissingParent,
            parent.Where,
            $"'{def.Id}' names '{parent.Id}' as its parent, and no pack of this set declares a def called that",
            ids);
    }

    // Every def of the walked chain merged over the resolved def it ends at, the highest one first, so each
    // def is written over its parent's resolved form and not over its parent's own fields.
    private void MergeDown(int root)
    {
        // Cache a shared parent once, leaving untouched leaves in their original bytes.
        var under = _resolved[root] ??= _declared[root].Open();
        var above = _above[root];
        for (var step = _path.Count - 1; step >= 0; step--)
        {
            var now = _path[step];
            var def = _declared[now];
            above++;
            if (above > MaxDepth)
            {
                _faults.Add(TooDeep(def));
                GiveUpOn(step);
                return;
            }

            // At the def's own line, so a field its resolved form still lacks is reported where the def is
            // written and not in the file of an ancestor it never read.
            if (MergedFields.Of(def.Fields.Where, under, def.Open(), _faults) is not { } merged)
            {
                GiveUpOn(step);
                return;
            }

            under = new WrittenFields(merged);
            _resolved[now] = under;
            _above[now] = above;
            _standing[now] = Standing.Resolved;
        }
    }

    // The def at this step of the walked chain and every def below it: told nothing of their own, because
    // what is wrong is above them.
    private void GiveUpOn(int step)
    {
        for (var below = step; below >= 0; below--)
        {
            _standing[_path[below]] = Standing.Failed;
        }
    }

    // In the order the defs were declared, which is the order the packs were read: a def's place in the
    // result does not depend on how deep its parent chain is or on what a later pack changed about it.
    private void CheckTheResolved(DefBinder binder, List<CheckedDef?> found)
    {
        for (var def = 0; def < _declared.Count; def++)
        {
            if (_standing[def] != Standing.Resolved)
            {
                continue;
            }

            var declared = _declared[def];

            // A def that inherits nothing and that no operation touched already bound to the record its own
            // file holds whole, so it is not walked a second time for the same answer.
            found[declared.Slot] = declared.Whole
                ?? binder.CheckResolved(declared.TypeId, declared.Id, _resolved[def] ?? declared.Open(), _faults);
        }
    }

    /// <summary>
    /// One fault for the whole circle, naming every def in it in the order they name each other: each of
    /// them is as much the cause as the next, and a fault apiece would say the same thing over again.
    /// </summary>
    private ContentError ACircle(int closedAt)
    {
        var inIt = new string[_path.Count - closedAt];
        for (var step = closedAt; step < _path.Count; step++)
        {
            inIt[step - closedAt] = _declared[_path[step]].Id.ToString();
        }

        var first = _declared[_path[closedAt]];
        return Fault(
            ContentErrorKind.ParentCycle,
            first.Fields.Where,
            "these defs name each other as parent in a circle, so none of them has a parent to resolve "
            + $"from: {string.Join(", ", inIt)}",
            [first.TypeId.ToString(), .. inIt]);
    }

    private static ContentError TooDeep(DeclaredDef def) => Fault(
        ContentErrorKind.ParentChainTooLong,
        def.Fields.Where,
        $"'{def.Id}' has more defs above it in its parent chain than the "
        + $"{MaxDepth.ToString(CultureInfo.InvariantCulture)} a def may inherit through",
        [def.TypeId.ToString(), def.Id.ToString()]);

    private static ContentError Fault(
        ContentErrorKind kind, ContentLocation where, string message, ImmutableArray<string> ids) =>
        new(kind, ContentStage.Resolving, where, message) { Ids = ids };

    /// <summary>Where one def stands in this load's resolving.</summary>
    private enum Standing
    {
        /// <summary>Nothing has been resolved for it yet.</summary>
        NotYet,

        /// <summary>The walk is standing on it, so meeting it again is a circle.</summary>
        Walking,

        /// <summary>Its resolved fields are known.</summary>
        Resolved,

        /// <summary>It cannot be resolved, and nothing below it can be either.</summary>
        Failed,
    }
}
