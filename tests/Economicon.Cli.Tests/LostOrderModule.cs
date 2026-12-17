// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// A pack outside the stand-in mod that loses one of its orders: at one chosen tick its system takes the
/// newest order off the mod's bench and nothing else, ever. It holds no store of its own, so a world built
/// with it holds exactly the stores the mod's own modules registered, and a run recorded with it differs
/// from a run recorded without it in the mod's orders alone, from that tick on. This is how a test makes two
/// runs of a mod's world part ways at a tick it chooses.
/// </summary>
/// <param name="tick">The tick the order is lost on.</param>
internal sealed class LostOrderModule(long tick) : IModule
{
    public NamespacedId Id { get; } = new("rival:lost-order");

    public ModuleVersion Version => new(1, 0, 0);

    /// <summary>The mod's workbench, so this pack's system is registered after the bench it walks.</summary>
    public IReadOnlyList<NamespacedId> DependsOn => [new OrdersModule().Id];

    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        // A query of no components visits every entity, which is all this pack knows of the mod's bench: it
        // never names the mod's component, only the component a removal writes, as the mod's own system does.
        builder.AddSystem(new SystemDeclaration(
            new NamespacedId("rival:losing"),
            SystemPhase.Update,
            new LosingSystem(builder.AddQuery(), tick))
        {
            Writes = [OrdersModule.OrderId],
        });
    }

    // The bench's rows stand in ascending entity ID order and the tick's structural changes are applied after
    // every system has run, so the last row this walks is the newest order the mod placed before this tick -
    // one the mod's own system does not take off this tick, so the two removals never collide.
    private sealed class LosingSystem(EntityQuery bench, long tick) : ISystem
    {
        public void Run(in SystemContext context)
        {
            if (context.Tick != tick)
            {
                return;
            }

            foreach (var rows in bench)
            {
                var ids = rows.Ids;
                if (ids.Length > 0)
                {
                    context.Remove(ids[^1]);
                }
            }
        }
    }
}
