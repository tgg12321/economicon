// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli.Tests;

/// <summary>
/// A test-only module whose world comes out differently every time it is built: its one system writes the
/// tick plus the offset it was built with into a table store of its own, so a catalog handing out a larger
/// offset each time makes a second world of the same replay drift from the first at its very first tick.
/// That is a run whose world is not a function of its inputs - the thing a replay is there to catch - and no
/// module of the engine's can be made to do it. No engine file names it: a test hands it in through the
/// catalog.
/// </summary>
/// <param name="offset">What this build of the module adds to the tick it writes.</param>
internal sealed class DriftingModule(long offset) : IModule
{
    public const string Named = "driftmod:mod";

    /// <summary>The ID of the module's table store, whose one row holds the tick and the offset.</summary>
    public const string Drift = "driftmod:drift";

    public const string SystemId = "driftmod:drift-along";

    private const int DriftColumn = 0;

    public NamespacedId Id { get; } = new(Named);

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var drift = builder.AddTableStore(new NamespacedId(Drift), rowCount: 1, typeof(long));
        builder.AddSystem(
            new SystemDeclaration(new NamespacedId(SystemId), SystemPhase.Update, new DriftAlong(drift, offset))
            {
                Writes = [new NamespacedId(Drift)],
            });
    }

    private sealed class DriftAlong(TableStore store, long offset) : ISystem
    {
        public void Run(in SystemContext context) =>
            store.Write<long>(DriftColumn)[0] = context.Tick + offset;
    }
}
