// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The benchmark fixture that makes one tick in so many of a world long, and publishes one column of that
/// world for a view to draw: what the heaviest-world presentation scene runs beside
/// <see cref="CoreLoadModule"/>, so every measured frame has a slow simulation tick beside it to be
/// unaffected by (work/m4-frame-bench/goal.md, <c>Heaviest tick</c>). It writes no state and decides nothing
/// about a game; the store it publishes and the module that owns it are handed in, so it publishes a mod's
/// column as readily as the engine's.
/// </summary>
/// <remarks>
/// A heavy tick waits rather than burning the CPU. What the goal asks of it is a length - one tick in a
/// hundred lasting at least 50 ms - and what the frame has to prove is that it keeps drawing while the
/// simulation is inside one; burning would take cores from the frame thread, so the frame's own numbers
/// would measure the burn instead (<see cref="HostLoad"/>'s held tick waits for the same reason). The wait
/// is on an event nobody sets, which ends on its own timeout and ends at once when the fixture is disposed,
/// so a host that stops mid-tick does not wait out the length.
/// </remarks>
internal sealed class HeavyTicks : IModule, ISystem, IPublicationWriter<long>, IDisposable
{
    /// <summary>
    /// The heavy ticks the fixture remembers the tick and the duration of. Past this many it counts them and
    /// remembers no more: a run of thousands of ticks takes tens of heavy ones at the goal's cadence, and the
    /// report lists what it remembers rather than growing with the run.
    /// </summary>
    internal const int MostRemembered = 256;

    private readonly NamespacedId _owner;
    private readonly NamespacedId _publishedStore;
    private readonly int _publishedColumn;
    private readonly int _everyTicks;
    private readonly TimeSpan _length;
    private readonly ManualResetEventSlim _release = new(false, spinCount: 0);
    private readonly HeavyTick[] _remembered = new HeavyTick[MostRemembered];

    private int _started;
    private int _finished;

    // Written by the host's own thread before the measured frames and read by the simulation thread: a world
    // is filled to size and reaches its first played tick before any tick of it is held (StartHoldingTicks).
    private volatile bool _holding;

    /// <summary>
    /// A fixture that makes every <paramref name="everyTicks"/>th tick of the world last at least
    /// <paramref name="length"/>, and publishes column <paramref name="publishedColumn"/> of
    /// <paramref name="publishedStore"/>, a store of the module <paramref name="owner"/>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// A cadence of fewer than one tick, a column before the first, or a length shorter than none.
    /// </exception>
    internal HeavyTicks(
        NamespacedId owner, NamespacedId publishedStore, int publishedColumn, int everyTicks, TimeSpan length)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(everyTicks, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(publishedColumn);
        ArgumentOutOfRangeException.ThrowIfLessThan(length, TimeSpan.Zero);

        _owner = owner;
        _publishedStore = publishedStore;
        _publishedColumn = publishedColumn;
        _everyTicks = everyTicks;
        _length = length;
    }

    /// <summary>The module's ID, which is also the publication's and the view's that reads it.</summary>
    public NamespacedId Id { get; } = new("bench:heavy-ticks");

    public ModuleVersion Version => new(1, 0, 0);

    /// <summary>The module whose store this publishes, so its stores are registered before this runs.</summary>
    public IReadOnlyList<NamespacedId> DependsOn => [_owner];

    /// <summary>
    /// The heavy ticks the simulation thread has begun, read by any thread. One that has begun and not
    /// finished is a tick the simulation is inside right now, which is what a frame has to keep drawing
    /// through.
    /// </summary>
    internal int HeavyTicksStarted => Volatile.Read(ref _started);

    /// <summary>The heavy ticks that have ended, read by any thread.</summary>
    internal int HeavyTicksFinished => Volatile.Read(ref _finished);

    /// <summary>
    /// The heavy ticks from the <paramref name="from"/>th onwards that the fixture still remembers, newest
    /// last. A caller reads <see cref="HeavyTicksFinished"/> before the window it cares about and hands that
    /// number back here, so the heavy ticks of a warm-up are not the ones a measured window reports.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A heavy tick before the first.</exception>
    internal IReadOnlyList<HeavyTick> Observed(int from = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(from);
        var end = Math.Min(HeavyTicksFinished, MostRemembered);
        if (from >= end)
        {
            return [];
        }

        var observed = new HeavyTick[end - from];
        Array.Copy(_remembered, from, observed, 0, observed.Length);
        return observed;
    }

    public void RegisterDefTypes(DefTypeRegistry defTypes) { }

    /// <summary>Registers the publication of the handed-in column and the system that makes a tick long.</summary>
    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.AddPublication(
            new PublicationDeclaration(Id, new PublishedColumn(_publishedStore, _publishedColumn))
            {
                Reads = [_publishedStore],
            });
        builder.AddSystem(new SystemDeclaration(new NamespacedId("bench:heavy-tick"), SystemPhase.PostUpdate, this));
    }

    /// <summary>
    /// Lets the cadence start holding ticks. Called once the world is filled and its first tick is played:
    /// the fill's ticks are the world's setup and a host waits for that first tick, so holding either of
    /// them would hold up the setup rather than a frame.
    /// </summary>
    internal void StartHoldingTicks() => _holding = true;

    /// <summary>Holds the tick open for the fixture's length, on every tick of its cadence.</summary>
    public void Run(in SystemContext context)
    {
        if (!_holding || context.Tick % _everyTicks != 0)
        {
            return;
        }

        Volatile.Write(ref _started, _started + 1);
        var startedTimestamp = Stopwatch.GetTimestamp();

        // A wait's timeout is counted in system timer ticks and the hold is measured by the performance
        // counter, so one wait of the whole length can come back before the counter says the length has
        // passed: a 20 ms hold returned after 19.85 ms on a CI machine. The length is a floor the report
        // states, so whatever the counter still says is left is waited out too.
        var left = _length;
        while (left > TimeSpan.Zero && !_release.Wait(left))
        {
            left = _length - Stopwatch.GetElapsedTime(startedTimestamp);
        }

        Remember(new HeavyTick(context.Tick, Stopwatch.GetElapsedTime(startedTimestamp)));
    }

    /// <summary>Copies a column of counts into the rows the reader takes.</summary>
    public void Write(int column, ReadOnlySpan<long> values, Span<long> rows) => values.CopyTo(rows);

    /// <summary>
    /// The same for a column of <see cref="Fixed64"/>, which the rows hold as its own fixed-point number: a
    /// view of this publication draws a colour from it, so it wants a number that changes with the tick and
    /// not a rounded one (<see cref="IPublicationWriter{T}"/>, where the conversion out belongs).
    /// </summary>
    public void Write(int column, ReadOnlySpan<Fixed64> values, Span<long> rows)
    {
        for (var row = 0; row < values.Length; row++)
        {
            rows[row] = values[row].Raw;
        }
    }

    public void Write(ReadOnlySpan<EntityId> ids, Span<long> rows) => throw new NotSupportedException();

    /// <summary>
    /// Ends a heavy tick the simulation is inside, so a host that stops does not wait one out. Called before
    /// the simulation thread is joined; the event itself is disposed after it, because a thread waiting on a
    /// disposed one throws.
    /// </summary>
    internal void ReleaseAHeldTick() => _release.Set();

    public void Dispose()
    {
        _release.Set();
        _release.Dispose();
    }

    // The entry before the count that publishes it, as a save's cost is recorded (SnapshotWriteThread): the
    // count is what tells another thread the entry is there to read.
    private void Remember(HeavyTick observed)
    {
        var heavy = _finished;
        if (heavy < _remembered.Length)
        {
            _remembered[heavy] = observed;
        }

        Volatile.Write(ref _finished, heavy + 1);
    }
}
