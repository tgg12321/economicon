// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli.Tests;

/// <summary>
/// The desync demo's module with one more system, which throws on a tick of the test's choosing: a catalog
/// built of it answers a recording of the demo with the same module ID, version and stores, so a replay of
/// the demo builds its world and plays back, and the tick the extra system throws on is an engine error
/// inside a re-simulation. No engine file names it; a test hands it in through the catalog, as a mod's
/// module is handed in.
/// </summary>
/// <param name="failsAt">The tick the extra system throws on.</param>
internal sealed class BurningDesyncModule(long failsAt) : IModule
{
    internal const string Said = "the ledger caught fire";

    private readonly DesyncDemoModule _demo = new();

    public NamespacedId Id => _demo.Id;

    public ModuleVersion Version => _demo.Version;

    public IReadOnlyList<NamespacedId> DependsOn => _demo.DependsOn;

    public void Register(ModuleBuilder builder)
    {
        _demo.Register(builder);
        builder.AddSystem(new SystemDeclaration(
            new NamespacedId("engine:desync-burning"), SystemPhase.Update, new BurningSystem(failsAt)));
    }

    private sealed class BurningSystem(long failsAt) : ISystem
    {
        public void Run(in SystemContext context)
        {
            if (context.Tick == failsAt)
            {
                throw new InvalidOperationException(Said);
            }
        }
    }
}
