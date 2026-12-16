// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Persistence.Tests;

/// <summary>
/// The trade module as a recording names it, with one system more: one that throws on a tick of the test's
/// choosing. A playback resolves modules by ID and version, so a test hands this one in where the recording
/// names the trade module and sees what a comparison does when a system of the runs breaks while they are
/// being re-simulated.
/// </summary>
/// <param name="throwsAt">The tick the extra system throws on.</param>
internal sealed class BurningTradeModule(long throwsAt) : IModule
{
    internal const string Said = "the trading floor caught fire";

    private static readonly NamespacedId BurningId = new("a:burning");

    private readonly TradeModule _trade = new(leavesTheLedgerToCommands: true);

    public NamespacedId Id => _trade.Id;

    public ModuleVersion Version => _trade.Version;

    public IReadOnlyList<NamespacedId> DependsOn => _trade.DependsOn;

    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        _trade.Register(builder);
        builder.AddSystem(new SystemDeclaration(BurningId, SystemPhase.Update, new BurningSystem(throwsAt)));
    }

    private sealed class BurningSystem(long throwsAt) : ISystem
    {
        public void Run(in SystemContext context)
        {
            if (context.Tick == throwsAt)
            {
                throw new InvalidOperationException(Said);
            }
        }
    }
}
