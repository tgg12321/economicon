// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.Metrics;
using System.Globalization;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.DevTools.Tests;

/// <summary>
/// A module that registers one metric series for every plot the tools hold and counts into each of them
/// every tick, each by a different amount, so a world under the tools has a series for each plot to draw and
/// no two plots draw the same line. Registered the way any module registers an instrument, through the
/// public module API.
/// </summary>
internal sealed class CountingModule : IModule
{
    /// <summary>The pack every series this module brings is named in.</summary>
    internal const string Pack = "testplot";

    /// <summary>How many ticks a series takes to run from its least count back to its least again.</summary>
    internal const int TicksOfTheCycle = 5;

    private readonly Counter<long>[] _counted = new Counter<long>[ToolsScreen.MostPlots];

    public NamespacedId Id => new($"{Pack}:counting");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>The <c>pack:name</c> of the series this module counts into, from 1.</summary>
    internal static string Series(int series) =>
        string.Create(CultureInfo.InvariantCulture, $"{Pack}:count-{series}");

    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var meter = builder.Metrics.CreateMeter(Pack);
        for (var series = 0; series < _counted.Length; series++)
        {
            _counted[series] = meter.CreateCounter<long>(Series(series + 1));
        }

        builder.AddSystem(
            new SystemDeclaration(
                new NamespacedId($"{Pack}:count"),
                SystemPhase.Update,
                new ContextSystem(this.Count)));
    }

    // Each series gains its own number of counts a tick, and that number rises and falls over five ticks, so
    // the thirty-two plots hold thirty-two lines of different heights, each with a least and a greatest of
    // its own for a merged point to keep.
    private void Count(in SystemContext context)
    {
        var over = (int)(context.Tick % TicksOfTheCycle) + 1;
        for (var series = 0; series < _counted.Length; series++)
        {
            _counted[series].Add((series + 1) * over);
        }
    }
}
