// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Persistence.Tests;

/// <summary>
/// The trade module as a recording names it, with one system more: one that keeps each tick of a jump from
/// ending until a whole frame has been run while it was held. A frame that waited on the jump, even for one
/// of its ticks, would never end, and the tick held for it gives up and says so.
/// </summary>
internal sealed class FramePacedTradeModule : IModule
{
    // Two frames are counted because the first may have been under way when the tick was held.
    private const int FramesAHeldTickWaitsFor = 2;

    // A deadline against a hang on a busy PC, not a budget.
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(60);

    private static readonly NamespacedId PacingId = new("a:pacing");

    private readonly TradeModule _trade = new(leavesTheLedgerToCommands: true);
    private int _frames;
    private volatile bool _holding;
    private volatile bool _aFrameNeverEnded;

    public NamespacedId Id => _trade.Id;

    public ModuleVersion Version => _trade.Version;

    public IReadOnlyList<NamespacedId> DependsOn => _trade.DependsOn;

    /// <summary>Whether a held tick ran out of patience before a whole frame had been run.</summary>
    internal bool AFrameNeverEnded => _aFrameNeverEnded;

    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        _trade.Register(builder);
        builder.AddSystem(new SystemDeclaration(
            PacingId, SystemPhase.Update, new ContextSystem((in SystemContext _) => HoldTheTick())));
    }

    /// <summary>Holds every tick played from here on.</summary>
    internal void HoldEveryTick() => _holding = true;

    /// <summary>Counts a frame, once everything the test reads after it has been read.</summary>
    internal void AFrameEnded() => _ = Interlocked.Increment(ref _frames);

    // Lets go for good once a frame has not ended in time, so the test fails on that and does not hang.
    private void HoldTheTick()
    {
        var before = Volatile.Read(ref _frames);
        if (_holding
            && !SpinWait.SpinUntil(() => Volatile.Read(ref _frames) - before >= FramesAHeldTickWaitsFor, Patience))
        {
            _aFrameNeverEnded = true;
            _holding = false;
        }
    }
}
