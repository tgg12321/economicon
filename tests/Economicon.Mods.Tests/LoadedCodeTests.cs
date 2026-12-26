// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Content.Tests;
using Economicon.Core;
using NUnit.Framework;
using static Economicon.Mods.Tests.StandInPacks;

namespace Economicon.Mods.Tests;

/// <summary>
/// The code a run's packs carry, loaded and listed before a single module is made: what a game shows a player
/// who is about to start a run with mods, and the list a host leaves a pack out of.
/// </summary>
[TestFixture]
public sealed class LoadedCodeTests
{
    private static readonly string[] TheTwoCodePacks = ["first", "second"];
    private static readonly string[] OnlyTheKeptPack = ["authority"];
    private static readonly bool[] BothLoaded = [true, true];

    [Test]
    public void Of_PacksCarryingCode_ListsEachWithItsVersionAssembliesAndTiersInLoadOrder()
    {
        using var folder = TestFolder.Create();
        var plain = ContentPackAt(folder, "plain");
        var first = CodePackAt(folder, "first", Authority, dependencies: "plain");
        var second = CodePackAt(folder, "second", Lockstep, dependencies: "first");

        using var packs = PackSet.Open([second, first, plain]);
        var code = LoadedCode.Of(packs);

        Assert.Multiple(() =>
        {
            Assert.That(code.Ok, Is.True, Faults(code));
            Assert.That(code.Packs.Select(pack => pack.Id), Is.EqualTo(TheTwoCodePacks));
            Assert.That(code.Packs.Select(pack => pack.Version), Is.EqualTo(new[] { new PackVersion(1, 0, 0), new PackVersion(1, 0, 0) }));
            Assert.That(
                code.Packs.SelectMany(pack => pack.Assemblies).Select(assembly => assembly.Path),
                Is.EqualTo(new[] { FileOf(Authority), FileOf(Lockstep) }));
            Assert.That(
                code.Packs.SelectMany(pack => pack.Assemblies).Select(assembly => assembly.Tier),
                Is.EqualTo(new SimTier?[] { SimTier.A, SimTier.L }));
            Assert.That(
                code.Packs.SelectMany(pack => pack.Assemblies).Select(assembly => assembly.Loaded),
                Is.EqualTo(BothLoaded));
        });
    }

    // The proof that the list comes before the code runs: this pack's declaration names types no module can
    // be made from, and a loader that had resolved it would have had to refuse. The list has the pack, loaded,
    // with its tier; only making the modules reaches the declaration and reports what is wrong with it.
    [Test]
    public void Of_APackWhoseDeclarationNothingCanBeMadeFrom_ListsItLoadedAndMakesNoModule()
    {
        using var folder = TestFolder.Create();
        var only = CodePackAt(folder, "only", BadDeclaration);

        using var packs = PackSet.Open([only]);
        var code = LoadedCode.Of(packs);
        var modules = PackModules.Of(code);

        Assert.Multiple(() =>
        {
            Assert.That(code.Ok, Is.True, Faults(code));
            Assert.That(code.Packs.Single().Assemblies.Single().Tier, Is.EqualTo(SimTier.L));
            Assert.That(code.Packs.Single().Assemblies.Single().Loaded, Is.True);
            Assert.That(modules.Ok, Is.False);
            Assert.That(
                modules.Errors.Select(fault => fault.Kind),
                Is.EqualTo(new[] { ContentErrorKind.DeclaredModuleUnusable }));
        });
    }

    // Left out by ID, so the pack is not in the list at all and nothing of it reaches the run. Its assembly is
    // deleted after the set is open: were the file opened at all, the load would refuse instead of passing.
    [Test]
    public void Of_WithoutAPackById_LeavesItOutOfTheListAndNeverOpensItsFile()
    {
        using var folder = TestFolder.Create();
        var kept = CodePackAt(folder, "authority", Authority);
        var dropped = CodePackAt(folder, "dropped", Lockstep, dependencies: "authority");

        using var packs = PackSet.Open([kept, dropped]);
        File.Delete(PathInsidePackOf(folder, "dropped", Lockstep));
        var code = LoadedCode.Of(packs, without: ["dropped"]);
        var modules = PackModules.Of(code);

        Assert.Multiple(() =>
        {
            Assert.That(code.Ok, Is.True, Faults(code));
            Assert.That(code.Packs.Select(pack => pack.Id), Is.EqualTo(OnlyTheKeptPack));
            Assert.That(modules.Ok, Is.True, Faults(modules));
            Assert.That(
                modules.Modules.Select(module => module.Id),
                Is.EqualTo(new NamespacedId[] { new("authority:climate"), new("authority:thaw") }));
        });
    }

    // A headless run draws nothing, so a presentation assembly is listed and skipped rather than loaded. Its
    // file is deleted after the set is open, so the skip is proved on the file and not on a flag the loader
    // set: this assembly carries no tier stamp, and loading it would have refused the whole set.
    [Test]
    public void Of_APackNamingAPresentationAssembly_SkipsItWithItsReasonAndNeverOpensItsFile()
    {
        using var folder = TestFolder.Create();
        var only = CodePackAt(
            folder,
            "only",
            [(Lockstep, PackAssemblyRuns.Simulation), (Presentation, PackAssemblyRuns.Presentation)]);

        using var packs = PackSet.Open([only]);
        File.Delete(PathInsidePackOf(folder, "only", Presentation));
        var code = LoadedCode.Of(packs);

        var assemblies = code.Packs.Single().Assemblies;
        Assert.Multiple(() =>
        {
            Assert.That(code.Ok, Is.True, Faults(code));
            Assert.That(assemblies.Select(assembly => assembly.Path), Is.EqualTo(new[] { FileOf(Lockstep), FileOf(Presentation) }));
            Assert.That(assemblies.Select(assembly => assembly.Runs), Is.EqualTo(new[] { PackAssemblyRuns.Simulation, PackAssemblyRuns.Presentation }));
            Assert.That(assemblies[0].Loaded, Is.True);
            Assert.That(assemblies[0].Skipped, Is.Null);
            Assert.That(assemblies[1].Loaded, Is.False);
            Assert.That(assemblies[1].Tier, Is.Null);
            Assert.That(assemblies[1].Skipped, Does.Contain("presentation"));
        });
    }

    // A host that draws has everything to do with a pack's presentation assembly: the screens a mod brings are
    // its own code. It carries no tier stamp, because the sim never ticks it (the mod kit's tier P), so the
    // load takes it without one and reports no tier for it.
    [Test]
    public void Of_APackNamingAPresentationAssembly_LoadsItForAHostThatDrawsAndReportsNoTierForIt()
    {
        using var folder = TestFolder.Create();
        var only = CodePackAt(
            folder,
            "only",
            [(Lockstep, PackAssemblyRuns.Simulation), (Presentation, PackAssemblyRuns.Presentation)]);

        using var packs = PackSet.Open([only]);
        var code = LoadedCode.Of(packs, draws: true);

        var assemblies = code.Packs.Single().Assemblies;
        Assert.Multiple(() =>
        {
            Assert.That(code.Ok, Is.True, Faults(code));
            Assert.That(assemblies.Select(assembly => assembly.Loaded), Is.EqualTo(BothLoaded));
            Assert.That(assemblies[0].Tier, Is.EqualTo(SimTier.L));
            Assert.That(assemblies[1].Tier, Is.Null);
            Assert.That(assemblies[1].Skipped, Is.Null);
        });
    }

    [Test]
    public void Of_APackSetCarryingNoCode_ListsNoPackAndReportsNoFault()
    {
        using var folder = TestFolder.Create();
        var only = ContentPackAt(folder, "only");

        using var packs = PackSet.Open([only]);
        var code = LoadedCode.Of(packs);

        Assert.Multiple(() =>
        {
            Assert.That(code.Ok, Is.True, Faults(code));
            Assert.That(code.Packs, Is.Empty);
        });
    }

    // An assembly that cannot be loaded refuses the set here, where the loading happens, rather than leaving a
    // half-loaded list for a host to show: the list and the modules both come from a set that loaded whole.
    [Test]
    public void Of_APackWhoseAssemblyHasNoTierStamp_RefusesNamingThePackAndTheFileAndListsNothing()
    {
        using var folder = TestFolder.Create();
        var only = CodePackAt(folder, "only", Presentation);

        using var packs = PackSet.Open([only]);
        var code = LoadedCode.Of(packs);

        Assert.Multiple(() =>
        {
            Assert.That(code.Ok, Is.False);
            Assert.That(code.Packs, Is.Empty);
            Assert.That(
                code.Errors.Select(fault => fault.Kind),
                Is.EqualTo(new[] { ContentErrorKind.AssemblyNotStampedWithTier }));
            Assert.That(code.Errors[0].Where.Pack, Is.EqualTo("only"));
            Assert.That(code.Errors[0].Where.Path, Is.EqualTo(FileOf(Presentation)));
        });
    }

    private static string Faults(LoadedCode code) =>
        string.Join("; ", code.Errors.Select(fault => fault.ToString()));

    private static string Faults(PackModules modules) =>
        string.Join("; ", modules.Errors.Select(fault => fault.ToString()));
}
