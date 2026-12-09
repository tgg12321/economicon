// SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// The stand-in for a C# mod (testmods/TestMod) sees only Economicon.Core's public API, and what it reports
/// through it is in the files of an <c>econ diag</c> run it takes part in.
/// </summary>
public class TestModTests
{
    private const int Ticks = 10;
    private const int ZonesOfTheBuiltInWorkload = Ticks * DiagWorld.ZonesPerTick;

    // The mod's own zone around its work, and the world's around the system that does it.
    private const int ZonesOfTheModPerTick = 2;

    // What each of the ten ticks earns on its own batch, recorded from a run and the same on every machine:
    // the price and the money are integer arithmetic throughout (WidgetPricingTests).
    private static readonly long[] EarnedByEachTick = [12, 35, 65, 100, 140, 184, 232, 283, 338, 395];

    private static readonly DateTimeOffset Now = new(2026, 12, 6, 21, 5, 7, TimeSpan.Zero);

    // Core, the two libraries Core's public API speaks in (logging, metrics) and the runtime. A runtime library
    // the stand-in comes to use is added here; an engine assembly never is.
    private static readonly string[] WhatAModReferences =
    [
        "Economicon.Core",
        "Microsoft.Extensions.Logging.Abstractions",
        "System.Diagnostics.DiagnosticSource",
        "System.Runtime",
    ];

    [Test]
    public void TestMod_ReferencesEconomiconCoreAndNoOtherEngineAssembly()
    {
        // The assembly file the tests run against, read as metadata: what the compiler wrote into it.
        using var assembly = new PEReader(File.OpenRead(Path.Combine(AppContext.BaseDirectory, "TestMod.dll")));
        var metadata = assembly.GetMetadataReader();

        var references = metadata.AssemblyReferences
            .Select(reference => metadata.GetString(metadata.GetAssemblyReference(reference).Name));

        Assert.That(references, Is.EquivalentTo(WhatAModReferences));
    }

    [Test]
    public void TestMod_DeclaresAReferenceToEconomiconCoreAlone()
    {
        // What the build resolved for each project the tests run against: a project's own references, those
        // its code never uses included.
        using var resolved = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Economicon.Cli.Tests.deps.json")));

        var testMod = resolved.RootElement.GetProperty("targets").EnumerateObject().Single().Value.EnumerateObject()
            .Single(library => library.Name.StartsWith("TestMod/", StringComparison.Ordinal));

        Assert.That(
            string.Join(", ", testMod.Value.GetProperty("dependencies").EnumerateObject().Select(reference => reference.Name)),
            Is.EqualTo("Economicon.Core"));
    }

    [Test]
    public void EconomiconCore_ShowsTestModNoInternals()
    {
        var friends = typeof(EngineInfo).Assembly.GetCustomAttributes<InternalsVisibleToAttribute>()
            .Select(friend => friend.AssemblyName);

        Assert.That(friends, Has.None.StartsWith("TestMod"));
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
                $$"""{"world":1,"tick":{{tick}},"system":"workshop","level":"info","category":"testmod.workshop","message":"Widgets built"}""")));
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
                events.Count(zone => zone.GetProperty("name").ValueEquals("testmod.build")), Is.EqualTo(Ticks));
            Assert.That(events, Has.Length.EqualTo(ZonesOfTheBuiltInWorkload + (Ticks * ZonesOfTheModPerTick)));

            // The mod's system runs in the phase before the engine's load, so its zone is the tick's first to
            // close. The fake clock is a microsecond later at each reading, and the tick's first two readings
            // are the world's own: the boundary its timing starts from, then its zone around this system.
            Assert.That(events[0].GetProperty("name").GetString(), Is.EqualTo("testmod.build"));
            Assert.That(events[0].GetProperty("ts").GetDecimal(), Is.EqualTo(2));
            Assert.That(events[0].GetProperty("dur").GetDecimal(), Is.EqualTo(1));
        });
    }

    // Until the mod loader exists (M6), the code that runs econ in-process is what hands a mod in.
    private static void RunDiagWithTestMod(RunsFolder runs)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["diag", "--runs", runs.Path],
            output,
            error,
            new FakeClock(Now),
            new WorkshopModule());

        Assert.That((exitCode, error.ToString()), Is.EqualTo((0, string.Empty)));
    }

    /// <summary>
    /// The module that puts the stand-in mod's workshop in the world, written here rather than in TestMod
    /// because TestMod still sees Economicon.Core alone; the next task moves it there with the dependency and
    /// the constraints that place it between two of the engine's systems.
    /// </summary>
    private sealed class WorkshopModule : IModule
    {
        public NamespacedId Id { get; } = new("testmod:mod");

        public ModuleVersion Version => new(1, 0, 0);

        public IReadOnlyList<NamespacedId> DependsOn => [];

        public void Register(ModuleBuilder builder) =>
            builder.AddSystem(new SystemDeclaration(
                new NamespacedId("testmod:workshop"),
                SystemPhase.PreUpdate,
                new WorkshopSystem(new Workshop(builder.Profiler, builder.Metrics, builder.Log))));

        private sealed class WorkshopSystem(Workshop workshop) : ISystem
        {
            public void Run(in SystemContext context) => workshop.RunTick(context.Tick);
        }
    }
}
