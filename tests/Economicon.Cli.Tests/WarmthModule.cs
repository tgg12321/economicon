// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli.Tests;

/// <summary>
/// A test-only module whose state is decimal: a table store of one decimal column and a component of a
/// narrower decimal field, so a run of it has two stores of decimal numbers for the report to name, of both
/// the kinds a world holds (work/m2-tier-a-stores/goal.md, "The world knows it is single-machine"). No
/// module of the engine's holds a decimal number, so a test hands this one in through the catalog.
/// </summary>
internal sealed class WarmthModule : IModule
{
    public const string Named = "warmthmod:mod";

    /// <summary>The module's two stores: a table of warmth, and the drift rate of each entity.</summary>
    public const string Warmth = "warmthmod:warmth";

    public const string DriftRate = "warmthmod:drift-rate";

    public const string SystemId = "warmthmod:warming";

    private const int WarmthColumn = 0;

    private const int Rows = 1;

    public NamespacedId Id { get; } = new(Named);

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var warmth = builder.AddTableStore(new NamespacedId(Warmth), Rows, typeof(double));
        builder.AddComponent<float>(new NamespacedId(DriftRate));
        builder.AddSystem(
            new SystemDeclaration(new NamespacedId(SystemId), SystemPhase.Update, new Warming(warmth))
            {
                Writes = [new NamespacedId(Warmth)],
            });
    }

    private sealed class Warming(TableStore store) : ISystem
    {
        public void Run(in SystemContext context) => store.Write<double>(WarmthColumn)[0] = context.Tick * 0.5;
    }
}
