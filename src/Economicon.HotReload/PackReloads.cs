// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;
using Microsoft.Extensions.Logging;

namespace Economicon.HotReload;

/// <summary>
/// The content reloads of a run that watches the pack folders it was given: it notices an edit to one of
/// them, reads the content again in the background, stages what loaded on the world and hands back the
/// command that puts it in use, so a host that keeps ticking never waits for a read. Every reload, whatever
/// became of it, goes into the run's log and into a page a reader of the run is answered with.
/// </summary>
/// <remarks>
/// A game's own program drives one the same way <c>econ serve</c> does: build it over the world and the pack
/// folders the world's content was loaded from, call <see cref="TickClosed"/> at every tick boundary on the
/// thread that advances the world, and submit the payload it hands back as that tick's own order.
/// </remarks>
public sealed partial class PackReloads : IDisposable
{
    private const string TheCategory = "reload";

    // A world driven from one program plays one player's own commands on one machine, so no peer can be a
    // tick behind with the content it had: ReloadLimits refuses nothing for peers at one. A multiplayer
    // session is not reloaded while it runs (work/m5-mod-dev-mode/goal.md, Scope).
    private const int ThePeersOfOneMachine = 1;

    // What the log says instead of a reason where there is none to give: the world took the new content.
    private const string TookTheNewContent = "The world is running on the new content.";

    private readonly World _world;
    private readonly JsonLinesLogger _logger;
    private readonly PackWatch[] _watches;
    private readonly ReloadPreparation _preparation;
    private readonly ByteWriter _payload = new(ContentReload.ByteCount);

    // Oldest first, and never more than a page: a run that is edited all day holds a page of reloads and
    // counts the rest. Dropping the oldest costs a page-sized move, which a reload pays and a tick does not.
    private readonly List<PackReload> _held;
    private readonly int _limit;

    private long _recorded;

    // Why the world is still running on the content it had, written as each reload is recorded and read by
    // whatever draws. The thread that drives the ticks writes it; a frame of the development tools reads it.
    private string? _kept;

    // The staging the world has been given a command for, and which reload of the run it came from. While
    // one is in flight nothing else is staged, so the command the world judges is always the last staging.
    private (int Number, ContentReload Staged)? _inFlight;

    private PackReloads(
        World world,
        JsonLinesLog log,
        IReadOnlyList<string> packs,
        IModule[] modules,
        int limit,
        ImmutableArray<string> loadOrder)
    {
        _world = world;
        _logger = log.CreateLogger(TheCategory);
        _limit = limit;
        _held = new List<PackReload>(limit);
        _watches = new PackWatch[packs.Count];
        for (var pack = 0; pack < packs.Count; pack++)
        {
            _watches[pack] = PackWatch.Over(TheNameOf(packs[pack]), packs[pack], TimeProvider.System);
        }

        // The same checks the run's own content went through (ScenarioContent), so a candidate is comparable
        // with what is in use. That database is the one the world started on and stays the right thing to
        // compare against: a reload that changed its def IDs, world settings or tunable defaults is exactly
        // what ReloadLimits refuses, so every database this world has had holds the same ones.
        _preparation = ReloadPreparation.Of(
            packs,
            loadOrder,
            ModuleDefTypes.Of(modules),
            ModuleRuleValues.Of(modules),
            modules,
            world.Defs,
            world.Rules.Compiled,
            WorldSettingsDef.Check);
    }

    /// <summary>
    /// How many reloads this run has had, counting those it no longer holds. Read from any thread: the thread
    /// that advances the world writes it as each reload is recorded.
    /// </summary>
    public long Recorded => Volatile.Read(ref _recorded);

    /// <summary>
    /// Why the world is still running on the content it had, as the last reload that never came into use put
    /// it, or null where the last reload did come into use. Read from any thread: the thread that advances
    /// the world writes it as each reload is recorded, so a frame shows the reason without reading the
    /// reloads themselves.
    /// </summary>
    public string? WhyTheWorldKeptItsContent => Volatile.Read(ref _kept);

    /// <summary>
    /// The oldest reload it still holds, counted from the first the run ever had, so a client that was given
    /// a number can tell whether that reload is still there to read.
    /// </summary>
    public long OldestHeld => _recorded - _held.Count;

    /// <summary>
    /// A page of the run's reloads, oldest first, for a reader that pages through them.
    /// </summary>
    /// <param name="from">
    /// Which reload to start at, counted from the first the run ever had; one older than it still holds
    /// starts at the oldest it has instead, which the page says, so a reader can tell it missed some.
    /// </param>
    /// <param name="limit">How many to answer at once.</param>
    public StateListing<PackReload> Page(long from, int limit)
    {
        var start = long.Clamp(from, OldestHeld, _recorded);
        var count = (int)long.Min(limit, _recorded - start);
        return new StateListing<PackReload>(
            _recorded, start, limit, _held.GetRange((int)(start - OldestHeld), count));
    }

    /// <summary>
    /// Watches over the pack folders <paramref name="packs"/> names, or null where a scenario named no pack:
    /// a run with nothing to watch keeps no watch, prepares nothing and costs its ticks nothing.
    /// </summary>
    /// <param name="world">The world the reloads are staged on.</param>
    /// <param name="log">The run's log, which every reload is written to.</param>
    /// <param name="packs">The pack folders the scenario named, in the order it named them.</param>
    /// <param name="modules">Its modules, whose def types and rule values say what its packs may hold.</param>
    /// <param name="limit">How many reloads to hold at once, which is the scenario's page size.</param>
    /// <param name="loadOrder">
    /// The order the host's own load put those packs in, as pack IDs, where it put them in one of its own:
    /// whatever it passed to <see cref="PackSet.Open"/>. Empty, the default, is a host that passed none and
    /// had its packs ordered by ID (<see cref="ReloadPreparation"/>).
    /// </param>
    /// <exception cref="DirectoryNotFoundException">A folder it names is no longer there.</exception>
    public static PackReloads? Over(
        World world,
        JsonLinesLog log,
        IReadOnlyList<string> packs,
        IModule[] modules,
        int limit,
        ImmutableArray<string> loadOrder = default) =>
        packs.Count == 0 ? null : new PackReloads(world, log, packs, modules, limit, loadOrder);

    /// <summary>
    /// Settles what the tick that just closed did to the reload in flight, takes whatever the watches and the
    /// background read have for it, and stages the next candidate on the world.
    /// </summary>
    /// <param name="reload">
    /// The payload of the <see cref="ContentReloads.CommandType"/> command that puts the staged content in
    /// use, which the caller submits as the tick's own order. Valid until the next call.
    /// </param>
    /// <returns>Whether a candidate was staged and is waiting for that command.</returns>
    public bool TickClosed(out ReadOnlySpan<byte> reload)
    {
        reload = default;
        TheReloadThatLanded();
        TheEditsSeen();
        return _inFlight is null && TheNextStaging(out reload);
    }

    public void Dispose()
    {
        foreach (var watch in _watches)
        {
            watch.Dispose();
        }
    }

    // The folder's own name, which is what a scenario names a pack by and what a reader of the run sees a
    // watch report an edit under. The pack's manifest ID is not known until the folder has been read again.
    private static string TheNameOf(string folder) =>
        Path.GetFileName(Path.TrimEndingDirectorySeparator(folder));

    // The world says which staging came into use and on which tick, so the reload is reported on the tick it
    // actually landed on rather than the tick its command was submitted on.
    private void TheReloadThatLanded()
    {
        if (_inFlight is not { } flight || _world.LastReload is not { } last || last.Number != flight.Staged.Number)
        {
            return;
        }

        _inFlight = null;
        Record(PackReload.Applied(flight.Number, last));
    }

    private void TheEditsSeen()
    {
        foreach (var watch in _watches)
        {
            while (watch.TryTakeEdit(out var edit))
            {
                _preparation.Begin(edit, ThePeersOfOneMachine);
            }
        }
    }

    private bool TheNextStaging(out ReadOnlySpan<byte> reload)
    {
        reload = default;
        while (_preparation.TryTakeAttempt(out var attempt))
        {
            if (attempt.Result is not ReloadAttemptResult.Prepared || attempt.Candidate is not { } candidate)
            {
                Record(PackReload.Settled(_world.Tick, attempt));
                continue;
            }

            var staged = _world.StageReload(candidate.Defs, candidate.Fingerprint);
            _payload.Clear();
            ContentReload.Write(_payload, staged);
            reload = _payload.Written;
            _inFlight = (attempt.Number, staged);
            return true;
        }

        return false;
    }

    private void Record(PackReload reload)
    {
        Volatile.Write(ref _recorded, _recorded + 1);
        if (_held.Count == _limit)
        {
            _held.RemoveAt(0);
        }

        _held.Add(reload);
        Volatile.Write(ref _kept, reload.Reason);
        LogTheReload(
            _logger,
            reload.Number,
            reload.Result,
            TheTextOf(reload.Fingerprint),
            reload.Errors.Length,
            reload.Refusals.Length,
            reload.Reason ?? TookTheNewContent);
    }

    // The sixteen hexadecimal digits every file of the engine writes a fingerprint in (ReportJson.Hash), so
    // a line of the log and the control API's answer name the same content by the same text.
    private static string TheTextOf(ulong? fingerprint) =>
        fingerprint is { } value ? FormattableString.Invariant($"{value:x16}") : "none";

    [LogMessage(
        LogLevel.Information,
        "Reload {Number} {Result}: content {Fingerprint}, {Faults} fault(s), {Refusals} refusal(s). {Reason}")]
    private static partial void LogTheReload(
        JsonLinesLogger logger,
        int number,
        string result,
        string fingerprint,
        int faults,
        int refusals,
        string reason);
}
