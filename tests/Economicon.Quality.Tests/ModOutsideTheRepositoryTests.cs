// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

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
    private const string WallClockProject = "wall-clock/WallClock.csproj";

    // Restoring and compiling one small project against a local feed takes seconds; three minutes is the
    // allowance for a PC the owner is gaming on.
    private static readonly TimeSpan BuildTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(3));

    private static readonly string[] OnlyTheBannedSymbolError = ["RS0030"];

    // What a build of this folder reads or writes as text: the project, the restore settings, the sources,
    // and the props, targets and asset files the restore generates from them.
    private static readonly string[] BuildText =
        [".cs", ".csproj", ".config", ".props", ".targets", ".json", ".cache", ".editorconfig"];

    private ScratchFolder _folder = null!;
    private BuildResult _mod = null!;
    private BuildResult _wallClock = null!;

    /// <summary>
    /// Writes the modder's folder and builds both projects in it once: every case below reads one of the two
    /// builds, so the gate pays for the feed and the restores a single time.
    /// </summary>
    [OneTimeSetUp]
    public async Task BuildAModFromThePackagesAsync()
    {
        var feed = await PackedFeed.OfThisCheckoutAsync();
        _folder = ScratchFolder.CreateOutsideTheRepository();
        _folder.Write("NuGet.config", RestoreOnlyFrom(feed));
        _folder.Write(ModProject, ModProjectFile);
        _folder.Write("harvest/HarvestModule.cs", HarvestModuleSource);
        _folder.Write(WallClockProject, ModProjectFile);
        _folder.Write("wall-clock/WallClock.cs", WallClockSource);

        _mod = await DotnetBuild.RunAsync(_folder.PathOf(ModProject), BuildTimeout);
        _wallClock = await DotnetBuild.RunAsync(_folder.PathOf(WallClockProject), BuildTimeout);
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
    private static string ModProjectFile =>
        $"""
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <TargetFramework>net10.0</TargetFramework>
            <EconomiconSimTier>L</EconomiconSimTier>
          </PropertyGroup>
          <ItemGroup>
            <PackageReference Include="Economicon.ModSdk" Version="{ShippedPackageSettings.Version}" />
          </ItemGroup>
        </Project>
        """;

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
            public void Run(in SystemContext context) => harvested.Write<long>(0)[0] += 1;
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
