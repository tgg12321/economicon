// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using NUnit.Framework;
using NUnit.Framework.Constraints;

namespace Economicon.Quality.Tests;

/// <summary>
/// What a modder does: a project in a folder of their own, one package reference, and a module that compiles
/// against the engine's public API under the rules the engine itself is held to (work/m6-mod-sdk/goal.md,
/// *Done when*). The folder is outside the checkout and nothing in it names a path into the checkout, so no
/// setting, package version or project reference of the repository's reaches this build.
/// </summary>
[Category("Slow")]
public class ModOutsideTheRepositoryTests
{
    private const string ModProject = "harvest/Harvest.csproj";
    private const string PrivateLibraryProject = "tally/Tally.csproj";
    private const string WallClockProject = "wall-clock/WallClock.csproj";
    private const string DriftProject = "drift/Drift.csproj";
    private const string TierAProject = "tier-a/TierA.csproj";
    private const string HouseStyleProject = "own-style/OwnStyle.csproj";
    private const string PresentationProject = "screen/Screen.csproj";
    private const string NoTierProject = "no-tier/NoTier.csproj";
    private const string OddTierProject = "odd-tier/OddTier.csproj";

    // Restoring and compiling one small project against a local feed takes seconds; three minutes is the
    // allowance for a PC the owner is gaming on.
    private static readonly TimeSpan BuildTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(3));

    private static readonly string[] OnlyTheBannedSymbolError = ["RS0030"];

    // What a mod's build output holds: the mod itself and the modder's own library, and no engine assembly.
    private static readonly string[] TheModAndItsPrivateLibrary = ["Harvest.dll", "Tally.dll"];

    // A mod that does not say which tier it is built to, whatever else is wrong with it.
    private static readonly string[] OnlyTheMissingTierError = ["ECON0002"];

    // The modder has to be told what to write and what it may say, in the message itself: a mod's build is
    // the one place a modder meets the tiers at all.
    private static readonly IResolveConstraint NamesThePropertyAndItsValues = Does
        .Contain("EconomiconSimTier").And
        .Contain("L (").And
        .Contain("A (").And
        .Contain("P (");

    // The determinism rules goal.md asks a mod's build to be held to, in the order a build reports them:
    // floating point in tier L state, enumerating a Dictionary, mutable static state, and async sim code.
    private static readonly string[] TheDeterminismRules = ["ECON0100", "ECON0101", "ECON0102", "ECON0103"];

    // What a build of this folder reads or writes as text: the project, the restore settings, the sources,
    // and the props, targets and asset files the restore generates from them.
    private static readonly string[] BuildText =
        [".cs", ".csproj", ".config", ".props", ".targets", ".json", ".cache", ".editorconfig"];

    private ScratchFolder _folder = null!;
    private string[] _engineAssemblies = null!;
    private BuildResult _mod = null!;
    private BuildResult _wallClock = null!;
    private BuildResult _drift = null!;
    private BuildResult _tierA = null!;
    private BuildResult _ownStyle = null!;
    private BuildResult _presentation = null!;
    private BuildResult _noTier = null!;
    private BuildResult _oddTier = null!;

    /// <summary>
    /// Writes the modder's folder and builds both projects in it once: every case below reads one of the two
    /// builds, so the gate pays for the feed and the restores a single time.
    /// </summary>
    [OneTimeSetUp]
    public async Task BuildAModFromThePackagesAsync()
    {
        var feed = await PackedFeed.OfThisCheckoutAsync();

        // The engine assemblies, as the packages this checkout actually produces rather than a list written
        // here: whatever the engine ships for a mod to compile against is what a mod's output may not hold.
        _engineAssemblies =
        [
            .. feed.Packages.Keys
                .Where(id => !string.Equals(id, "Economicon.ModSdk", StringComparison.Ordinal))
                .Select(id => id + ".dll")
                .Order(StringComparer.Ordinal),
        ];

        _folder = ScratchFolder.CreateOutsideTheRepository();
        _folder.Write("NuGet.config", RestoreOnlyFrom(feed));
        _folder.Write(ModProject, ModProjectFile("L", "../" + PrivateLibraryProject));
        _folder.Write("harvest/HarvestModule.cs", HarvestModuleSource);
        _folder.Write(PrivateLibraryProject, ModProjectFile("L"));
        _folder.Write("tally/Tally.cs", TallySource);
        _folder.Write(WallClockProject, ModProjectFile("L"));
        _folder.Write("wall-clock/WallClock.cs", WallClockSource);
        _folder.Write(DriftProject, ModProjectFile("L"));
        _folder.Write("drift/Drift.cs", DriftSource);
        _folder.Write("drift/Share.cs", FloatingPointSource);
        _folder.Write(TierAProject, ModProjectFile("A"));
        _folder.Write("tier-a/Share.cs", FloatingPointSource);
        _folder.Write(HouseStyleProject, ModProjectFile("L"));
        _folder.Write("own-style/Tally.cs", OwnStyleSource);
        _folder.Write(PresentationProject, ModProjectFile("P"));
        _folder.Write("screen/Share.cs", FloatingPointSource);
        _folder.Write(NoTierProject, ModProjectFile(null));
        _folder.Write("no-tier/Share.cs", FloatingPointSource);
        _folder.Write(OddTierProject, ModProjectFile("l"));
        _folder.Write("odd-tier/Share.cs", FloatingPointSource);

        _mod = await DotnetBuild.RunAsync(_folder.PathOf(ModProject), BuildTimeout);
        _wallClock = await DotnetBuild.RunAsync(_folder.PathOf(WallClockProject), BuildTimeout);
        _drift = await DotnetBuild.RunAsync(_folder.PathOf(DriftProject), BuildTimeout);
        _tierA = await DotnetBuild.RunAsync(_folder.PathOf(TierAProject), BuildTimeout);
        _ownStyle = await DotnetBuild.RunAsync(_folder.PathOf(HouseStyleProject), BuildTimeout);
        _presentation = await DotnetBuild.RunAsync(_folder.PathOf(PresentationProject), BuildTimeout);
        _noTier = await DotnetBuild.RunAsync(_folder.PathOf(NoTierProject), BuildTimeout);
        _oddTier = await DotnetBuild.RunAsync(_folder.PathOf(OddTierProject), BuildTimeout);
    }

    [OneTimeTearDown]
    public void RemoveTheFolder() => _folder.Dispose();

    [Test]
    public void ModFolder_NamesNoPathIntoTheCheckout()
    {
        // The modder's own files and everything the restore wrote beside them: if none of it reaches into
        // the checkout, nothing of the repository's settings or references can have taken part in the build.
        var naming = Directory
            .EnumerateFiles(_folder.Root, "*", SearchOption.AllDirectories)
            .Where(file => BuildText.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase))
            .Where(file => File.ReadAllText(file).Contains(Worktree.Root, StringComparison.OrdinalIgnoreCase))
            .ToArray();

        Assert.That(
            naming,
            Is.Empty,
            $"The mod's folder reaches into the checkout, in {string.Join(", ", naming)}.");
    }

    [Test]
    public void ModWithAStoreAndASystem_BuildsFromTheOnePackageReference()
    {
        Assert.Multiple(() =>
        {
            Assert.That(_mod.Errors, Is.Empty, _mod.Output);
            Assert.That(_mod.ExitCode, Is.Zero, _mod.Output);
        });
    }

    [Test]
    public void ModReadingTheWallClock_FailsWithTheRuleTheEngineIsHeldTo()
    {
        // The project names no analyzer package of its own: the rule arrives with the SDK package alone, and
        // under the same diagnostic ID the engine's own tier L assemblies fail on (SimBannedCallTests).
        Assert.Multiple(() =>
        {
            Assert.That(_wallClock.ExitCode, Is.Not.Zero, _wallClock.Output);
            Assert.That(
                _wallClock.Errors.Select(error => error.Code),
                Is.EqualTo(OnlyTheBannedSymbolError),
                _wallClock.Output);
            Assert.That(
                _wallClock.Errors.Select(error => error.Message),
                Has.All.Contains("'DateTime.Now'"),
                _wallClock.Output);
        });
    }

    [Test]
    public void ModBreakingTheDeterminismRules_FailsWithTheRuleIdsTheEngineIsHeldTo()
    {
        // One build per rule would cost a restore each; the four rules are independent of one another, so
        // one project breaking all four proves each of them travelled.
        Assert.Multiple(() =>
        {
            Assert.That(_drift.ExitCode, Is.Not.Zero, _drift.Output);
            Assert.That(
                _drift.Errors.Select(error => error.Code).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal),
                Is.EqualTo(TheDeterminismRules),
                _drift.Output);
        });
    }

    [Test]
    public void FloatingPointInATierAMod_BuildsWithNoError()
    {
        // The same file as the tier L mod holds, in a project that asks for tier A: the one rule scoped to
        // tier L is off, and a mod that simulates in floating point is a mod the engine allows.
        Assert.Multiple(() =>
        {
            Assert.That(_tierA.Errors, Is.Empty, _tierA.Output);
            Assert.That(_tierA.ExitCode, Is.Zero, _tierA.Output);
        });
    }

    [Test]
    public void ModInTheModdersOwnStyle_BuildsWithNoError()
    {
        // Naming the engine would refuse, no documentation comment on anything public, and a field the
        // compiler warns is never used: how a mod is written is the modder's business, and only the rules
        // about reaching the same result on every machine are errors (work/m6-mod-sdk/goal.md, *Done when*).
        Assert.Multiple(() =>
        {
            Assert.That(_ownStyle.Errors, Is.Empty, _ownStyle.Output);
            Assert.That(_ownStyle.ExitCode, Is.Zero, _ownStyle.Output);

            // The modder is still told: the build is clean because the compiler's own warning stays a
            // warning, not because anything in the SDK stopped it from looking.
            Assert.That(_ownStyle.Output, Does.Contain("warning CS0169"), _ownStyle.Output);
        });
    }

    [Test]
    public void ModsOutput_HoldsItsOwnAssemblyAndItsPrivateLibrary_AndNoEngineAssembly()
    {
        // A mod is loaded into a game that already has the engine. A copy of Economicon.Core beside the mod
        // is a second Economicon.Core the loader can bind to, and a type from it is not the type the running
        // engine knows: the mod's own store would not be the engine's store. The modder's own library is
        // copied, so this is a build that copies what belongs to the mod and nothing of the engine's.
        Assert.That(
            AssembliesBuiltBeside(ModProject),
            Is.EqualTo(TheModAndItsPrivateLibrary),
            _mod.Output);
    }

    [Test]
    public void ModsDependencyFile_NamesNoEngineAssemblyToLoad()
    {
        // The output folder being clean is not enough: the dependency file is what a loader reads to find
        // the files a mod needs, and an engine assembly named there is one it would go looking for - and
        // find, if the game's folder holds a different version of it.
        var named = EngineAssembliesNamedToLoadBy(ModProject);

        Assert.That(
            named,
            Is.Empty,
            $"The mod's dependency file names {string.Join(", ", named)} as a file to load.\n{_mod.Output}");
    }

    [TestCase(ModProject, SimTier.L)]
    [TestCase(TierAProject, SimTier.A)]
    [TestCase(PresentationProject, null)]
    public void ModsAssembly_CarriesTheTierItsProjectNames(string project, SimTier? tier)
    {
        // Read off the built file, which is what the engine reads at run time to see what a world a mod
        // registers systems into is fit for (World.GetSystemTier). A presentation mod carries no stamp: it
        // takes no part in a simulation, so there is no tier to hold it to (design section 5).
        Assert.That(TierStamp.Of(AssemblyBuiltFrom(project)), Is.EqualTo(tier));
    }

    [Test]
    public void ModOfThePresentationTier_BuildsWithNoError()
    {
        // The same floating-point state the tier L mod is refused for: a mod that only draws is held to the
        // bans every assembly is held to and to none of the determinism rules.
        Assert.Multiple(() =>
        {
            Assert.That(_presentation.Errors, Is.Empty, _presentation.Output);
            Assert.That(_presentation.ExitCode, Is.Zero, _presentation.Output);
        });
    }

    [Test]
    public void ModNamingNoTier_FailsWithTheMessageNamingThePropertyAndItsValues()
    {
        // Silence would otherwise build a mod the sim ticks with none of the determinism rules on it and no
        // stamp for the engine to read, which is a mod that desyncs a session rather than failing to build.
        Assert.Multiple(() =>
        {
            Assert.That(_noTier.ExitCode, Is.Not.Zero, _noTier.Output);
            Assert.That(_noTier.Errors.Select(error => error.Code), Is.EqualTo(OnlyTheMissingTierError), _noTier.Output);
            Assert.That(_noTier.Errors.Select(error => error.Message).Single(), NamesThePropertyAndItsValues, _noTier.Output);
        });
    }

    [Test]
    public void ModNamingATierTheEngineDoesNotKnow_FailsWithTheSameMessage()
    {
        // The tier is 'l', which is no member of SimTier. MSBuild compares strings case-insensitively, so
        // this is the value that would otherwise pass for tier L and reach the compiler as a stamp of an
        // enum member that does not exist - an error about generated code, naming neither the property the
        // modder wrote nor the values it takes.
        Assert.Multiple(() =>
        {
            Assert.That(_oddTier.ExitCode, Is.Not.Zero, _oddTier.Output);
            Assert.That(_oddTier.Errors.Select(error => error.Code), Is.EqualTo(OnlyTheMissingTierError), _oddTier.Output);
            Assert.That(_oddTier.Errors.Select(error => error.Message).Single(), NamesThePropertyAndItsValues, _oddTier.Output);
        });
    }

    /// <summary>
    /// What the mod's build wrote: the assembly a project of this folder produces, under the configuration
    /// a plain <c>dotnet build</c> uses.
    /// </summary>
    private string AssemblyBuiltFrom(string project) =>
        Path.Combine(
            Path.GetDirectoryName(_folder.PathOf(project))!,
            "bin", "Debug", "net10.0",
            Path.GetFileNameWithoutExtension(project) + ".dll");

    /// <summary>The assemblies a project of this folder leaves in its output, in path order.</summary>
    private IReadOnlyList<string> AssembliesBuiltBeside(string project) =>
        [.. Directory
            .EnumerateFiles(Path.GetDirectoryName(AssemblyBuiltFrom(project))!, "*.dll")
            .Select(file => Path.GetFileName(file))
            .Order(StringComparer.Ordinal)];

    /// <summary>
    /// The engine assemblies a project's dependency file names as files to load: every runtime and native
    /// asset of every library it lists, read as the file name a loader would resolve.
    /// </summary>
    private IReadOnlyList<string> EngineAssembliesNamedToLoadBy(string project)
    {
        using var deps = JsonDocument.Parse(
            File.ReadAllText(Path.ChangeExtension(AssemblyBuiltFrom(project), ".deps.json")));

        return [.. deps
            .RootElement.GetProperty("targets")
            .EnumerateObject()
            .SelectMany(target => target.Value.EnumerateObject())
            .SelectMany(library => library.Value.EnumerateObject())
            .Where(assets => assets.Name is "runtime" or "native" or "runtimeTargets")
            .SelectMany(assets => assets.Value.EnumerateObject())
            .Select(asset => Path.GetFileName(asset.Name.Replace('/', Path.DirectorySeparatorChar)))
            .Where(file => _engineAssemblies.Contains(file, StringComparer.OrdinalIgnoreCase))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)];
    }

    /// <summary>
    /// The modder's restore settings: the two feed folders and nothing else. No package comes off the
    /// network, the package folder is this folder's own, and the machine's package cache is out of the way
    /// both as a folder to install into and as a fallback to read from - a fallback NuGet reads before any
    /// source, so a pack of the same version left there by an earlier run would shadow the feed in silence.
    /// </summary>
    private static string RestoreOnlyFrom(PackedFeed feed) =>
        $"""
        <?xml version="1.0" encoding="utf-8"?>
        <configuration>
          <config>
            <add key="globalPackagesFolder" value="packages" />
          </config>
          <packageSources>
            <clear />
            <add key="engine" value="{feed.Folder}" />
            <add key="engine-dependencies" value="{feed.DependencyFolder}" />
          </packageSources>
          <fallbackPackageFolders>
            <clear />
          </fallbackPackageFolders>
        </configuration>
        """;

    /// <summary>
    /// A mod's whole project file: the tier it simulates in and the one package it installs. Nothing about
    /// the engine's own build is repeated here.
    /// </summary>
    private static string ModProjectFile(string? tier, string? privateLibrary = null) =>
        $"""
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <TargetFramework>net10.0</TargetFramework>{TierLine(tier)}
          </PropertyGroup>
          <ItemGroup>
            <PackageReference Include="Economicon.ModSdk" Version="{ShippedPackageSettings.Version}" />{PrivateLibraryLine(privateLibrary)}
          </ItemGroup>
        </Project>
        """;

    // The tier line of a mod's project file, left out altogether for a mod that writes none.
    private static string TierLine(string? tier) =>
        tier is null ? "" : $"{Environment.NewLine}    <EconomiconSimTier>{tier}</EconomiconSimTier>";

    // A library of the modder's own, split out of the mod the way a mod of any size is split.
    private static string PrivateLibraryLine(string? privateLibrary) =>
        privateLibrary is null
            ? ""
            : $"{Environment.NewLine}    <ProjectReference Include=\"{privateLibrary}\" />";

    /// <summary>
    /// A module of a mod's own pack with a store and a system, written against the public API and nothing
    /// else. The usings are spelled out: a project outside the repository has no implicit ones.
    /// </summary>
    private static string HarvestModuleSource =>
        """
        using System;
        using System.Collections.Generic;
        using Economicon.Core;
        using Economicon.Sim;
        using Tally;

        namespace Harvest;

        public sealed class HarvestModule : IModule
        {
            public NamespacedId Id { get; } = new("harvest:harvest");

            public ModuleVersion Version => new(1, 0, 0);

            public IReadOnlyList<NamespacedId> DependsOn => [];

            public static NamespacedId HarvestedId => new("harvest:harvested");

            public void Register(ModuleBuilder builder)
            {
                ArgumentNullException.ThrowIfNull(builder);
                var harvested = builder.AddTableStore(HarvestedId, 1, typeof(long));
                builder.AddSystem(
                    new SystemDeclaration(new("harvest:gather"), SystemPhase.Update, new GatherSystem(harvested))
                    {
                        Writes = [HarvestedId],
                    });
            }
        }

        public sealed class GatherSystem(TableStore harvested) : ISystem
        {
            public void Run(in SystemContext context) =>
                harvested.Write<long>(0)[0] = Yield.AddedTo(harvested.Write<long>(0)[0]);
        }
        """;

    /// <summary>
    /// A library of the modder's own, in a second project of their folder: it is their code, so a mod's
    /// output carries it beside the mod, which is what tells a missing engine assembly apart from a build
    /// that copies nothing at all.
    /// </summary>
    private static string TallySource =>
        """
        namespace Tally;

        public static class Yield
        {
            public static long AddedTo(long harvested) => harvested + 1;
        }
        """;

    /// <summary>
    /// A mod breaking three of the determinism rules at once: it enumerates a <c>Dictionary</c> to produce
    /// state, keeps that state in a static field it reassigns, and waits on a task.
    /// </summary>
    private static string DriftSource =>
        """
        using System.Collections.Generic;
        using System.Threading.Tasks;

        namespace Harvest;

        public sealed class Drift
        {
            private static long _counted;

            public static long Count(Dictionary<string, long> holdings)
            {
                long total = 0;
                foreach (var holding in holdings)
                {
                    total += holding.Value;
                }

                _counted = total;
                return total;
            }

            public static async Task SettleAsync() => await Task.Yield();
        }
        """;

    /// <summary>
    /// State a mod holds in floating point: refused in tier L, where every machine must reach the same
    /// number, and allowed in tier A, which simulates in floating point by design.
    /// </summary>
    private static string FloatingPointSource =>
        """
        namespace Harvest;

        public sealed class Share
        {
            public float Of { get; set; }
        }
        """;

    /// <summary>
    /// A mod written the modder's own way: snake case where the engine wants Pascal, a private field with no
    /// underscore, no documentation comment on a public type or member, and a field nothing reads, which the
    /// C# compiler warns about (CS0169). Every one of these is a build error in the engine's own projects.
    /// </summary>
    private static string OwnStyleSource =>
        """
        namespace own_style;

        public sealed class harvest_tally
        {
            private long running_total;
            private readonly long spare;

            public long add(long amount)
            {
                running_total += amount;
                return running_total;
            }
        }
        """;

    /// <summary>A mod reaching for the wall clock, which a tier the sim ticks in may not read.</summary>
    private static string WallClockSource =>
        """
        using System;

        namespace Harvest;

        public static class WallClock
        {
            public static DateTime Read() => DateTime.Now;
        }
        """;
}
