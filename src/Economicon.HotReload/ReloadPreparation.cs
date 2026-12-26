// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;

using Economicon.Content;
using Economicon.Sim;

namespace Economicon.HotReload;

/// <summary>
/// Turns a coalesced pack edit into a reload candidate, reading and checking the content away from the tick
/// loop. The host begins an attempt when its watcher settles an edit and takes the finished attempt on a
/// later tick; nothing here touches the world.
/// </summary>
/// <remarks>
/// One load runs at a time and the newest edit wins: an edit that arrives while a load is running waits, and
/// edits that arrive after it fold into the same wait, so the next load reads the newest content on disk once
/// instead of reading every state the editor passed through. The load in flight cannot be cancelled, so it is
/// let finish and its result thrown away as <see cref="ReloadAttemptResult.Superseded"/>.
/// </remarks>
public sealed class ReloadPreparation
{
    private readonly Lock _gate = new();
    private readonly Queue<ReloadAttempt> _finished = new();
    private readonly Action<Action> _inTheBackground;
    private readonly ImmutableArray<string> _folders;
    private readonly ImmutableArray<string> _playerOrder;
    private readonly DefTypeRegistry _defTypes;
    private readonly RuleValueCatalogue _values;
    private readonly ImmutableArray<FingerprintedModule> _modules;
    private readonly DefDatabase _inUse;
    private readonly CompiledRules _inUseRules;
    private readonly ImmutableArray<ContentCheck> _checks;

    private bool _loading;
    private PackEdit? _waiting;
    private int _attempts;

    private ReloadPreparation(
        ImmutableArray<string> folders,
        ImmutableArray<string> playerOrder,
        DefTypeRegistry defTypes,
        RuleValueCatalogue values,
        ImmutableArray<FingerprintedModule> modules,
        DefDatabase inUse,
        CompiledRules inUseRules,
        Action<Action> inTheBackground,
        ImmutableArray<ContentCheck> checks)
    {
        _folders = folders;
        _playerOrder = playerOrder;
        _defTypes = defTypes;
        _values = values;
        _modules = modules;
        _inUse = inUse;
        _inUseRules = inUseRules;
        _inTheBackground = inTheBackground;
        _checks = checks;
    }

    /// <summary>
    /// A preparation over the same pack folders, def types, rule values, modules and checks the host's
    /// initial load used: a candidate is only comparable with the content in use if it was made the same way.
    /// </summary>
    /// <param name="folders">The pack folders, as the host handed them to its own load.</param>
    /// <param name="playerOrder">
    /// The order the host's own load put those packs in, as pack IDs: whatever it passed to
    /// <see cref="PackSet.Open"/>, and empty where it passed none and the packs were ordered by ID. A
    /// candidate read in another order gives every def another slot, which <see cref="ReloadLimits"/>
    /// refuses, so a host whose load order is its player's must say so here (work/m5-mod-dev-mode/progress.md, T5).
    /// </param>
    /// <param name="defTypes">The def types the host's modules registered.</param>
    /// <param name="values">The rule values the host's modules registered.</param>
    /// <param name="modules">The host's modules, which the fingerprint names beside the packs.</param>
    /// <param name="inUse">
    /// The database the host loaded, which every candidate is measured against (<see cref="ReloadLimits"/>).
    /// </param>
    /// <param name="inUseRules">
    /// The rules that same load compiled, which the world's systems evaluate: a candidate that compiles them
    /// differently is refused, because a database swap would leave the old formula running.
    /// </param>
    /// <param name="checks">The staged checks that run after binding, in the order they run.</param>
    public static ReloadPreparation Of(
        IReadOnlyList<string> folders,
        ImmutableArray<string> playerOrder,
        DefTypeRegistry defTypes,
        RuleValueCatalogue values,
        IReadOnlyList<IModule> modules,
        DefDatabase inUse,
        CompiledRules inUseRules,
        params ReadOnlySpan<ContentCheck> checks) =>
        Of(
            folders,
            playerOrder,
            defTypes,
            values,
            modules,
            inUse,
            inUseRules,
            work => _ = Task.Run(work),
            checks);

    /// <summary>
    /// Starts loading for <paramref name="edit"/>, or folds it into the load already running. A session of
    /// more than one peer is refused before anything is read: it has no use for a candidate.
    /// </summary>
    /// <param name="edit">The coalesced edit to load for.</param>
    /// <param name="peers">How many peers the session has now, counting this one.</param>
    public void Begin(PackEdit edit, int peers)
    {
        int number;
        lock (_gate)
        {
            if (ReloadLimits.RefusalForPeers(peers) is { } refusal)
            {
                _finished.Enqueue(new ReloadAttempt(
                    ++_attempts, edit, ReloadAttemptResult.Refused, null, [], [refusal]));
                return;
            }

            if (_loading)
            {
                _waiting = _waiting is { } already ? Folded(already, edit) : edit;
                return;
            }

            _loading = true;
            number = ++_attempts;
        }

        Start(number, edit);
    }

    /// <summary>
    /// Takes the attempt that finished longest ago, if one has. The host calls this once a tick, so it
    /// allocates nothing when there is nothing to take.
    /// </summary>
    public bool TryTakeAttempt([NotNullWhen(true)] out ReloadAttempt? attempt)
    {
        lock (_gate)
        {
            if (_finished.Count > 0)
            {
                attempt = _finished.Dequeue();
                return true;
            }
        }

        attempt = null;
        return false;
    }

    internal static ReloadPreparation Of(
        IReadOnlyList<string> folders,
        ImmutableArray<string> playerOrder,
        DefTypeRegistry defTypes,
        RuleValueCatalogue values,
        IReadOnlyList<IModule> modules,
        DefDatabase inUse,
        CompiledRules inUseRules,
        Action<Action> inTheBackground,
        params ReadOnlySpan<ContentCheck> checks)
    {
        ArgumentNullException.ThrowIfNull(folders);
        ArgumentNullException.ThrowIfNull(defTypes);
        ArgumentNullException.ThrowIfNull(values);
        ArgumentNullException.ThrowIfNull(modules);
        ArgumentNullException.ThrowIfNull(inUse);
        ArgumentNullException.ThrowIfNull(inUseRules);
        ArgumentNullException.ThrowIfNull(inTheBackground);

        var named = new FingerprintedModule[modules.Count];
        for (var at = 0; at < modules.Count; at++)
        {
            named[at] = new FingerprintedModule(modules[at].Id, modules[at].Version);
        }

        return new ReloadPreparation(
            [.. folders],
            playerOrder.IsDefault ? [] : playerOrder,
            defTypes,
            values,
            [.. named],
            inUse,
            inUseRules,
            inTheBackground,
            [.. checks]);
    }

    /// <summary>
    /// One edit's files and the next one's together. An empty file list means the whole pack has to be read
    /// again, so it swallows the other list rather than being merged into it.
    /// </summary>
    private static PackEdit Folded(PackEdit already, PackEdit next)
    {
        if (already.Files.IsEmpty || next.Files.IsEmpty)
        {
            return already with { Files = [] };
        }

        var files = new SortedSet<string>(already.Files, StringComparer.Ordinal);
        files.UnionWith(next.Files);
        return already with { Files = [.. files] };
    }

    private void Start(int number, PackEdit edit) => _inTheBackground(() => Load(number, edit));

    private void Load(int number, PackEdit edit)
    {
        var attempt = Attempted(number, edit);

        PackEdit? next;
        var nextNumber = 0;
        lock (_gate)
        {
            next = _waiting;
            _waiting = null;
            if (next is null)
            {
                _loading = false;
            }
            else
            {
                nextNumber = ++_attempts;
                attempt = attempt with
                {
                    Result = ReloadAttemptResult.Superseded,
                    Candidate = null,
                    Errors = [],
                    Refusals = [],
                };
            }

            _finished.Enqueue(attempt);
        }

        if (next is { } overtaking)
        {
            Start(nextNumber, overtaking);
        }
    }

    /// <summary>
    /// One edit read, with anything the read throws reported as a failed attempt rather than left to
    /// escape. The read runs with no caller to return to: an escaping exception would be lost unobserved on
    /// the thread pool's task, would leave this preparation loading for the rest of the run - deaf to every
    /// later edit, because a load is only ever started while none is running - and, where a host runs the
    /// work itself, would be thrown into the host.
    /// </summary>
    /// <remarks>
    /// Every exception is reported, not only the file system's: the content's own faults already come back
    /// as values (<see cref="ContentError"/>), so whatever still throws here is the engine or a host's own
    /// staged check failing on content the host asked to reload, which it must see as surely as it sees
    /// content that will not load.
    /// </remarks>
    private ReloadAttempt Attempted(int number, PackEdit edit)
    {
        try
        {
            return Read(number, edit);
        }
        catch (Exception thrown)
        {
            return new ReloadAttempt(
                number, edit, ReloadAttemptResult.Failed, null, [Unreadable(edit, thrown)], []);
        }
    }

    /// <summary>
    /// A read that threw, as the fault a failed load reports: the pack the edit was in, and no file, since
    /// the read takes in the whole pack set at once (<see cref="Read"/>) and what it could not read is named
    /// by the message it failed with.
    /// </summary>
    private static ContentError Unreadable(PackEdit edit, Exception thrown) =>
        new(
            ContentErrorKind.FileUnreadable,
            ContentStage.Reading,
            new ContentLocation(edit.Pack, string.Empty, 0, 0),
            $"the content of this pack could not be read: {thrown.Message}");

    /// <summary>
    /// Reads the whole pack set, not only the edited files: the loader binds, resolves and checks defs
    /// across packs, so there is no smaller unit it could read. The edit rides along to say what provoked it.
    /// </summary>
    private ReloadAttempt Read(int number, PackEdit edit)
    {
        // In the order the host's own load put them: a candidate read in another order moves every def to
        // another slot, and a reload that moved one is refused.
        using var packs = PackSet.Open(_folders, playerOrder: _playerOrder);
        var load = ContentLoad.Of(packs, _defTypes, _values, _checks.AsSpan());
        if (load.Database is not { } database || !load.Ok)
        {
            return new ReloadAttempt(number, edit, ReloadAttemptResult.Failed, null, load.Errors, []);
        }

        // Checked here, on the thread that read the content, so the tick that takes the attempt has nothing
        // left to decide and a refused candidate is never staged.
        var refusals = ReloadLimits.RefusalsForContent(_inUse, _inUseRules, database, load.Rules);
        return refusals.IsEmpty
            ? new ReloadAttempt(
                number,
                edit,
                ReloadAttemptResult.Prepared,
                new ReloadCandidate(
                    database, load.Rules, packs.Packs,
                    ContentFingerprint.Of(load, packs, _defTypes, _modules, [])),
                [],
                [])
            : new ReloadAttempt(number, edit, ReloadAttemptResult.Refused, null, [], refusals);
    }
}
