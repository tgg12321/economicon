// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Persistence.Tests;

/// <summary>
/// How long each tick of a played-back core-load recording takes, for a test that looks at a jump while it
/// runs: from a tick of the test's choosing every one takes <see cref="ASlowTick"/>, so a jump over hundreds
/// of them outlasts the test on any PC, and one that is abandoned ends within a tick.
/// </summary>
internal sealed class TickPace : IDisposable
{
    private const long NoTick = long.MaxValue;

    private static readonly TimeSpan ASlowTick = TimeSpan.FromMilliseconds(50);
    private static readonly NamespacedId CoreLoadId = new("engine:core-load");
    private static readonly NamespacedId PaceId = new("a:pace");

    private readonly ManualResetEventSlim _quick = new(initialState: false);
    private long _slowFrom = NoTick;

    public void Dispose() => _quick.Dispose();

    /// <summary>The modules the core-load recordings are played by, played at this pace.</summary>
    internal IModule? TheLoadAndTheDemo(NamespacedId id)
    {
        var module = CoreLoadRuns.TheLoadAndTheDemo(id);
        return id == CoreLoadId ? new PacedModule(module!, this) : module;
    }

    /// <summary>Makes every tick from <paramref name="tick"/> on slow.</summary>
    internal void SlowFrom(long tick) => Volatile.Write(ref _slowFrom, tick);

    /// <summary>Lets every tick run at the PC's own speed again, the one being played with it.</summary>
    internal void Quicken() => _quick.Set();

    private void Take(long tick)
    {
        if (tick >= Volatile.Read(ref _slowFrom))
        {
            _ = _quick.Wait(ASlowTick);
        }
    }

    private sealed class PacedModule(IModule paced, TickPace pace) : IModule
    {
        public NamespacedId Id => paced.Id;

        public ModuleVersion Version => paced.Version;

        public IReadOnlyList<NamespacedId> DependsOn => paced.DependsOn;

        public void Register(ModuleBuilder builder)
        {
            ArgumentNullException.ThrowIfNull(builder);

            paced.Register(builder);
            builder.AddSystem(new SystemDeclaration(
                PaceId,
                SystemPhase.Update,
                new ContextSystem((in SystemContext context) => pace.Take(context.Tick))));
        }
    }
}
