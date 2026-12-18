// SPDX-License-Identifier: AGPL-3.0-only

using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// Where the stand-in mod ships its scenario files, and the catalog a host hands its modules in through.
/// Shared by the tests that play them: the mod's own peered run and the sweep of every scenario the repo
/// ships. The files are found where the mod ships them, so a scenario the mod adds is played with no test
/// changing.
/// </summary>
internal static class ModScenarios
{
    /// <summary>How many widgets the mod's inspection looks at each tick in a world of this catalog.</summary>
    internal const int WidgetsInspectedATick = 8;

    /// <summary>Beside the mod's own assembly, rather than among the engine's.</summary>
    internal static string Folder => Path.Combine(AppContext.BaseDirectory, "testmod", "scenarios");

    internal static string[] Files() => [.. Directory.GetFiles(Folder, "*.json").Order(StringComparer.Ordinal)];

    /// <summary>
    /// Beside the folder above: the files the mod expects refused, which the sweeps of the scenarios that
    /// must pass never read, so a file written to fail is never counted as a passing sample
    /// (goal.md, Risks: expected refusals).
    /// </summary>
    internal static string RefusedFolder => Path.Combine(AppContext.BaseDirectory, "testmod", "scenarios-refused");

    internal static string[] RefusedFiles() =>
        [.. Directory.GetFiles(RefusedFolder, "*.json").Order(StringComparer.Ordinal)];

    /// <summary>
    /// The mod's modules, as a host hands a mod's modules in until the mod loader exists (M6): every module
    /// the mod ships, so a scenario it adds names one the catalog already holds.
    /// </summary>
    internal static ModuleCatalog Catalog() =>
        new(
            () => new DispatchModule(),
            () => new OrdersModule(),
            () => new FloorModule(),
            () => new StockroomModule(),
            () => new InspectionModule(WidgetsInspectedATick),
            () => new NightShiftModule(),
            () => new WorkshopModule());
}
