// SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// The stand-in for a C# mod (testmods/TestMod) sees only the public API of Economicon.Core,
/// Economicon.Sim and Economicon.Content. It joins a world as a module, places its system between two of the
/// engine's by ID, brings a kind of content of its own, and what it reports through that API is in the files
/// of an <c>econ diag</c> run it takes part in.
/// </summary>
public class TestModTests
{
    private const int Ticks = 10;

    // The 64 chunk zones of the run's parallel part, which every tick has beside the world's own.
    private const int ChunkZonesPerTick = 64;
    private const int ZonesOfTheBuiltInWorkload = Ticks * (DiagWorld.ZonesPerTick + ChunkZonesPerTick);

    // The mod's own zone around its work, and the world's around the system that does it.
    private const int ZonesOfTheModPerTick = 2;

    // The two engine systems the mod's module names in its constraints (TestMod, WorkshopModule): its system
    // runs after the first and before the second, so it falls between them in every tick.
    private const string RunsAfter = "diag:system8";
    private const string RunsBefore = "diag:system9";

    // The mod's own zone around its work, inside the world's zone around the system that does it.
    private const string ModZone = "testmod.build";

    // The two engine systems and the mod's between them: the run order a tick of the three has.
    private static readonly string[] TheModBetweenThem =
        [RunsAfter, WorkshopModule.System.ToString(), RunsBefore];

    // The same four zones, with the mod's own inside the world's around its system: a zone is written when it
    // closes, so the mod's closes before the world's.
    private static readonly string[] TheModsZonesBetweenThem =
        [RunsAfter, ModZone, WorkshopModule.System.ToString(), RunsBefore];

    // What each of the ten ticks earns on its own batch, recorded from a run and the same on every machine:
    // the price and the money are integer arithmetic throughout (WidgetPricingTests).
    private static readonly long[] EarnedByEachTick = [12, 35, 65, 100, 140, 184, 232, 283, 338, 395];

    private static readonly DateTimeOffset Now = new(2026, 12, 6, 21, 5, 7, TimeSpan.Zero);

    // The engine projects the mod's own build file names, which is what the build resolves for it, and the
    // stand-in base game it is a mod of: a mod follows a reference its defs write into content the base game
    // brought, which needs the assembly that declares that content's type (work/m3-world-content, T7). A
    // fourth engine assembly is still never here.
    private static readonly string[] WhatAModDeclares =
        ["Economicon.Core", "Economicon.Sim", "Economicon.Content", "SampleBasePack"];

    // Those three, the libraries their public API speaks in (logging, metrics, and the JSON a def type's
    // metadata is written against), the runtime, and the stand-in base game the mod is a mod of. A runtime
    // library the stand-in comes to use is added here; a fourth engine assembly never is.
    private static readonly string[] WhatAModReferences =
    [
        "Economicon.Core",
        "Economicon.Sim",
        "Economicon.Content",
        "System.Collections",
        "Microsoft.Extensions.Logging.Abstractions",
        "System.Diagnostics.DiagnosticSource",
        "System.Runtime",
        "System.Text.Json",
        "System.Text.Encodings.Web",
        "SampleBasePack",
    ];

    [Test]
    public void TestMod_ReferencesTheEngineAssembliesAModSeesAndNoOther()
    {
        // The assembly file the tests run against, read as metadata: what the compiler wrote into it.
        using var assembly = new PEReader(File.OpenRead(Path.Combine(AppContext.BaseDirectory, "TestMod.dll")));
        var metadata = assembly.GetMetadataReader();

        var references = metadata.AssemblyReferences
            .Select(reference => metadata.GetString(metadata.GetAssemblyReference(reference).Name));

        Assert.That(references, Is.EquivalentTo(WhatAModReferences));
    }

    [Test]
    public void TestMod_DeclaresAReferenceToTheThreeEngineAssembliesAModSeesAlone()
    {
        // What the build resolved for each project the tests run against: a project's own references, those
        // its code never uses included.
        using var resolved = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Economicon.Cli.Tests.deps.json")));

        var testMod = resolved.RootElement.GetProperty("targets").EnumerateObject().Single().Value.EnumerateObject()
            .Single(library => library.Name.StartsWith("TestMod/", StringComparison.Ordinal));

        Assert.That(
            testMod.Value.GetProperty("dependencies").EnumerateObject().Select(reference => reference.Name),
            Is.EquivalentTo(WhatAModDeclares));
    }

    [Test]
    public void TheEngineAssembliesAModSees_ShowTestModNoInternals()
    {
        var friends = new[]
            { typeof(EngineInfo).Assembly, typeof(World).Assembly, typeof(DefTypeRegistry).Assembly }
            .SelectMany(engine => engine.GetCustomAttributes<InternalsVisibleToAttribute>())
            .Select(friend => friend.AssemblyName);

        Assert.That(friends, Has.None.StartsWith("TestMod"));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void World_OfTheEngineModuleAndTheMods_RunsTheModsSystemBetweenTheTwoItNamed(bool modFirst)
    {
        using var metrics = new MetricSampler(capacity: 1);
        var world = WorldOf(metrics, modFirst ? [new WorkshopModule(), new DiagModule()] : [new DiagModule(), new WorkshopModule()]);

        var order = Enumerable.Range(0, world.SystemCount).Select(system => world.GetSystem(system).ToString());

        // The engine's systems in ID order, with the mod's between the two it named: every other system of
        // the load is unconstrained, so the schedule's tie-break by ID leaves them where they are. Ahead of
        // them all is the engine's command step, as in every world.
        Assert.That(
            order,
            Is.EqualTo(Enumerable.Range(0, DiagWorld.Systems - 1).Select(system => $"diag:system{system}")
                .Concat(TheModBetweenThem[1..])
                .Prepend(DiagWorld.CommandStep)));
    }

    [Test]
    public void World_OfTheModWithoutTheEngineModule_FailsToLoadNamingTheModsModuleAndTheModuleItNeeds()
    {
        using var metrics = new MetricSampler(capacity: 1);

        var failed = Assert.Throws<WorldLoadException>(() => WorldOf(metrics, [new WorkshopModule()]));

        Assert.That(
            failed.Message,
            Does.Contain(new WorkshopModule().Id.ToString()).And.Contain(DiagWorld.Module.ToString()));
    }

    [Test]
    public void Diag_WithTestModTakingPart_WritesItsSeriesWithTheValuesItRecorded()
    {
        using var runs = RunsFolder.Create();

        RunDiagWithTestMod(runs);

        using var metrics = JsonDocument.Parse(File.ReadAllText(Path.Combine(runs.Runs().Single(), "metrics.json")));
        var widgets = metrics.RootElement.GetProperty("series").EnumerateArray()
            .Single(series => series.GetProperty("name").ValueEquals("testmod:widgets"));
        Assert.That(
            widgets.GetProperty("values").EnumerateArray().Select(value => value.GetInt64()),
            Is.EqualTo(Enumerable.Range(1, Ticks)));
    }

    [Test]
    public void Diag_WithTestModTakingPart_WritesWhatItsBatchesEarnedWithTheEnginesExactNumbers()
    {
        using var runs = RunsFolder.Create();

        RunDiagWithTestMod(runs);

        using var metrics = JsonDocument.Parse(File.ReadAllText(Path.Combine(runs.Runs().Single(), "metrics.json")));
        var earnings = metrics.RootElement.GetProperty("series").EnumerateArray()
            .Single(series => series.GetProperty("name").ValueEquals("testmod:earnings"));

        // Tick n sells its n + 1 widgets at the price that batch earns: a Fixed64 price from DMath.Sqrt and
        // the money helpers, reached through Economicon.Core's public API alone (WidgetPricingTests).
        Assert.That(
            earnings.GetProperty("values").EnumerateArray().Select(value => value.GetInt64()),
            Is.EqualTo(EarnedByEachTick));
    }

    [Test]
    public void Diag_WithTestModTakingPart_WritesItsLogLinesUnderItsCategoryWithWorldTickAndSystem()
    {
        using var runs = RunsFolder.Create();

        RunDiagWithTestMod(runs);

        var lines = File.ReadAllText(Path.Combine(runs.Runs().Single(), "log.jsonl")).Split('\n');
        Assert.That(
            lines.Where(line => line.Contains("testmod", StringComparison.Ordinal)),
            Is.EqualTo(Enumerable.Range(0, Ticks).Select(tick =>
                $$"""{"world":1,"tick":{{tick}},"system":"{{WorkshopModule.System}}","entity":"","level":"info","category":"testmod.workshop","message":"Built {{tick + 1}} widgets"}""")));
    }

    [Test]
    public void Diag_WithTestModTakingPart_WritesItsLogLineBetweenTheTwoEngineSystemsLinesInEveryTick()
    {
        using var runs = RunsFolder.Create();

        RunDiagWithTestMod(runs);

        var systems = File.ReadAllText(Path.Combine(runs.Runs().Single(), "log.jsonl")).Split('\n')
            .Where(line => line.Length > 0)
            .Select(line => JsonDocument.Parse(line).RootElement.GetProperty("system").GetString())
            .Where(system => TheModBetweenThem.Contains(system, StringComparer.Ordinal))
            .Distinct(StringComparer.Ordinal);

        // The mod's lines come after the first engine system's and before the second's, so the systems the
        // run's lines name, in the order they first appear, are those three in that order.
        Assert.That(systems, Is.EqualTo(TheModBetweenThem));
    }

    [Test]
    public void Diag_WithTestModTakingPart_WritesItsZonesBesideEveryZoneOfTheBuiltInWorkload()
    {
        using var runs = RunsFolder.Create();

        RunDiagWithTestMod(runs);

        using var trace = JsonDocument.Parse(File.ReadAllText(Path.Combine(runs.Runs().Single(), "trace.json")));
        var events = trace.RootElement.GetProperty("traceEvents").EnumerateArray().ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(
                events.Count(zone => zone.GetProperty("name").ValueEquals(ModZone)), Is.EqualTo(Ticks));
            Assert.That(events, Has.Length.EqualTo(ZonesOfTheBuiltInWorkload + (Ticks * ZonesOfTheModPerTick)));

            // A zone is written when it closes, so the tick's first is the world's around the engine's command
            // step and its second the first step of the load's first system. The fake clock is a microsecond
            // later at each reading and the tick's first five readings are the world's own: the boundary its
            // timing starts from, its zone around the command step opening and closing, the boundary that
            // ends that step, then its zone around the load's first system.
            Assert.That(events[0].GetProperty("name").GetString(), Is.EqualTo(DiagWorld.CommandStep));
            Assert.That(events[1].GetProperty("name").GetString(), Is.EqualTo("system0"));
            Assert.That(events[1].GetProperty("ts").GetDecimal(), Is.EqualTo(5));
            Assert.That(events[1].GetProperty("dur").GetDecimal(), Is.EqualTo(1));
        });
    }

    [Test]
    public void Diag_WithTestModTakingPart_ClosesItsZoneBetweenTheTwoEngineSystemsZonesInEveryTick()
    {
        using var runs = RunsFolder.Create();

        RunDiagWithTestMod(runs);

        using var trace = JsonDocument.Parse(File.ReadAllText(Path.Combine(runs.Runs().Single(), "trace.json")));
        var zones = trace.RootElement.GetProperty("traceEvents").EnumerateArray()
            .Select(zone => zone.GetProperty("name").GetString())
            .Where(zone => TheModsZonesBetweenThem.Contains(zone, StringComparer.Ordinal));

        // The world's zone around each system closes when the system is done, so the mod's own zone and the
        // world's around its system closing between the two engine systems it named is these four names, in
        // this order, once per tick.
        Assert.That(
            zones, Is.EqualTo(Enumerable.Repeat(TheModsZonesBetweenThem, Ticks).SelectMany(tick => tick)));
    }

    // Until the mod loader exists (M6), the code that runs econ in-process is what hands a mod in.
    private static void RunDiagWithTestMod(RunsFolder runs)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            // One thread: nothing here is about threads, and the run then costs the same on any machine.
            ["diag", "--runs", runs.Path, "--threads", "1"],
            output,
            error,
            new FakeClock(Now),
            new WorkshopModule());

        Assert.That((exitCode, error.ToString()), Is.EqualTo((0, string.Empty)));
    }

    // The world the mod's module joins, with instruments no test here reads: what the order its systems run
    // in is read off.
    private static World WorldOf(MetricSampler metrics, IReadOnlyList<IModule> modules)
    {
        var time = new FakeClock(Now);
        return DiagWorld.Of(
            modules,
            time,
            new Profiler(time, capacity: 1),
            metrics,
            new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information));
    }
}
