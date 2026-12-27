// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.Metrics;
using System.Globalization;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The state the tools' inspector, plots and profiler are measured over: one table store of a million rows
/// for the inspector to page, thirty-two metric series for the plots to draw, and one system that writes a
/// row and records every series on each tick. It runs beside <see cref="ScheduleLoadModule"/>'s two hundred
/// systems, which is the number the profiler view's budget is written for
/// (work/m5-inspector-profiler/goal.md, <c>Performance</c>).
/// </summary>
/// <remarks>
/// A bench fixture and not a game's content: the store holds the tick each of its rows was last written at,
/// which is enough for the inspector to read pages of real numbers out of a store of the size the budget
/// names. Everything it registers goes through the same module API a mod's would
/// (.claude/rules/moddability.md), so the inspector lists its store and its series exactly as it lists the
/// engine's own.
/// </remarks>
internal sealed class InspectedWorld : IModule, ISystem
{
    /// <summary>The rows of the store the inspector pages (goal.md, <c>Performance</c>).</summary>
    internal const int StoreRows = 1_000_000;

    /// <summary>
    /// The metric series the module registers: the thirty-two plots the tools hold at once, so every plot
    /// the tools' pack declares a chart for draws a series of its own
    /// (<see cref="Economicon.DevTools.ToolsScreen.MostPlots"/>).
    /// </summary>
    internal const int SeriesCount = 32;

    /// <summary>
    /// The samples one series holds before its points begin merging upwards, which is also how long a
    /// history a plot walks: eight times the samples one answer carries, so a plot pages over its history
    /// several times before it reaches the newest of it
    /// (<see cref="Economicon.DevTools.StateQueries.SamplesAPlotReads"/>).
    /// </summary>
    internal const int SampleCapacity = 1_024;

    private const string Pack = EngineSuite.Name;

    // The column of the store the tick is written into: the store has one, as the engine's own field store
    // has (CoreLoadFold.Column).
    private const int Column = 0;

    private readonly Counter<long>[] _series = new Counter<long>[SeriesCount];

    private TableStore _rows = null!;

    /// <summary>The module's ID: what a mod names to depend on it.</summary>
    public NamespacedId Id { get; } = new($"{Pack}:inspected-world");

    public ModuleVersion Version => new(1, 0, 0);

    /// <summary>Nothing: the state it holds is its own.</summary>
    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>The ID of the store the inspector pages, which it is asked for by that name.</summary>
    internal static NamespacedId StoreId => new($"{Pack}:inspected-rows");

    /// <summary>The ID of the one system the module registers.</summary>
    internal static NamespacedId RecordId => new($"{Pack}:inspected-record");

    /// <summary>
    /// The name of the <paramref name="series"/>th metric series, from 0, which is what a plot of it is
    /// added by.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">There is no such series.</exception>
    internal static string SeriesName(int series)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(series);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(series, SeriesCount);
        return string.Create(CultureInfo.InvariantCulture, $"{Pack}:inspected-series-{series:D2}");
    }

    /// <summary>
    /// Makes the store and the instruments for the world being built - they are that world's - and adds the
    /// one system that writes to both.
    /// </summary>
    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        _rows = builder.AddTableStore(StoreId, StoreRows, typeof(long));
        var meter = builder.Metrics.CreateMeter(Pack);
        for (var series = 0; series < SeriesCount; series++)
        {
            _series[series] = meter.CreateCounter<long>(SeriesName(series));
        }

        builder.AddSystem(new SystemDeclaration(RecordId, SystemPhase.Update, this) { Writes = [StoreId] });
    }

    /// <summary>
    /// Writes the tick into the row it comes round to and records one value in every series, so the store
    /// the inspector pages and the series the plots draw both move as the run goes on. Allocates nothing.
    /// </summary>
    public void Run(in SystemContext context)
    {
        _rows.Write<long>(Column)[(int)(context.Tick % StoreRows)] = context.Tick;
        for (var series = 0; series < SeriesCount; series++)
        {
            _series[series].Add(series + 1);
        }
    }
}
