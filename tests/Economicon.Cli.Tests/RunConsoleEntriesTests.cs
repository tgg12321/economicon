// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Session;
using Economicon.Sim;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// The one list of what may be run against a run of this binary's world: the control API methods
/// <c>econ call</c> already names and the console commands the world's own modules registered, together
/// (work/m5-devtools-console/goal.md, <i>One registry</i>). The stand-in mod's command is in it through its
/// module alone: no file of the engine names the mod.
/// </summary>
public class RunConsoleEntriesTests
{
    [Test]
    public void Entries_OfAWorldOfTheStandInMod_HoldTheControlApiMethodsAndTheModsOwnCommand()
    {
        using var jobs = new JobScheduler(threadCount: 1);
        var world = TheDispatchDesk(jobs);

        var registry = new ConsoleRegistry(ServedMethods.All, world);

        var names = registry.Entries.Select(entry => entry.Name).ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(names, Is.SupersetOf(ServedMethods.Names));
            Assert.That(names, Does.Contain(DispatchModule.Crates.ToString()));
            Assert.That(names, Is.Ordered.Using<string>(StringComparer.Ordinal));
        });
    }

    /// <summary>
    /// The mod's command is listed as the mod declared it: a console and a control client tell a developer
    /// what a mod's command does and what it takes without the engine knowing anything about it.
    /// </summary>
    [Test]
    public void Entries_OfTheStandInModsConsoleCommand_HoldTheMeaningAndArgumentsItsModuleRegistered()
    {
        using var jobs = new JobScheduler(threadCount: 1);
        var world = TheDispatchDesk(jobs);

        var registry = new ConsoleRegistry(ServedMethods.All, world);

        var crates = registry.Entries.Single(
            entry => string.Equals(entry.Name, DispatchModule.Crates.ToString(), StringComparison.Ordinal));
        Assert.Multiple(() =>
        {
            Assert.That(crates.Means, Is.EqualTo(DispatchModule.CratesMeans));
            Assert.That(crates.Takes, Is.EqualTo(new[] { DispatchModule.Lane }));
        });
    }

    // A world of the stand-in mod's dispatch desk alone, which is the mod's console command, its tunable and
    // its command type: nothing here runs a tick, so the world is only ever asked what its modules registered.
    private static World TheDispatchDesk(JobScheduler jobs) =>
        new WorldBuilder([new DispatchModule()])
        {
            Seed = new WorldSeed(20_261_224),
            Time = TimeProvider.System,
            Log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information),
            Metrics = new MetricSampler(capacity: 4),
            Profiler = new Profiler(TimeProvider.System, capacity: 4),
            Jobs = jobs,
            ChunkSize = 1,
            MaximumLiveEntityIds = 4,
            TimedTickCapacity = 1,
        }.Build();
}
