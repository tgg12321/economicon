// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Content.Tests;
using Economicon.Core;
using NUnit.Framework;
using static Economicon.Mods.Tests.StandInPacks;

namespace Economicon.Mods.Tests;

/// <summary>
/// The modules a resolved pack set brings: the step a host takes once its player has seen what the packs
/// carry (<see cref="LoadedCode"/>). The assemblies are the stand-in mods, copied into pack folders and never
/// referenced, so a module's identity is only ever what the loaded code itself reports.
/// </summary>
[TestFixture]
public sealed class PackModulesTests
{
    // The modules the two stand-in mods declare, in declaration order, as the load order of the packs below
    // puts them: the authority pack loads before the lockstep one, because the lockstep pack depends on it.
    private static readonly NamespacedId[] LockstepModules =
    [
        new("testmod:widgets"),
        new("testmod:catalogue"),
        new("testmod:workshop-floor"),
        new("testmod:workbench"),
        new("testmod:tills"),
        new("testmod:mod"),
        new("testmod:dispatch-desk"),
        new("testmod:nights"),
    ];

    private static readonly NamespacedId[] AuthorityThenLockstep =
        [new("authority:climate"), new("authority:thaw"), .. LockstepModules];

    private static readonly string[] TheTwoCodePacks = ["middle", "last"];

    // Three packs handed in back to front, so the order the modules come back in can only be the resolved one:
    // the pack set reverses them, and the two that carry code come back in the order the dependencies put them.
    [Test]
    public void Of_ThreePacksOrderedByTheirDependencies_GivesTheirModulesInTheResolvedLoadOrder()
    {
        using var folder = TestFolder.Create();
        var first = ContentPackAt(folder, "first");
        var middle = CodePackAt(folder, "middle", Authority, dependencies: "first");
        var last = CodePackAt(folder, "last", Lockstep, dependencies: "middle");

        using var packs = PackSet.Open([last, middle, first]);
        var modules = PackModules.Of(LoadedCode.Of(packs));

        Assert.Multiple(() =>
        {
            Assert.That(packs.Ok, Is.True, Faults(packs));
            Assert.That(modules.Ok, Is.True, Faults(modules));
            Assert.That(modules.Modules.Select(module => module.Id), Is.EqualTo(AuthorityThenLockstep));
            Assert.That(modules.Modules.Select(module => module.Pack).Distinct(StringComparer.Ordinal), Is.EqualTo(TheTwoCodePacks));
        });
    }

    // The same packs read twice give the same modules in the same order: nothing of the host, the file system
    // or a hash table's order reaches the list a world is built from.
    [Test]
    public void Of_TheSamePacksTwice_GivesTheSameModulesInTheSameOrder()
    {
        using var folder = TestFolder.Create();
        var first = ContentPackAt(folder, "first");
        var middle = CodePackAt(folder, "middle", Authority, dependencies: "first");
        var last = CodePackAt(folder, "last", Lockstep, dependencies: "middle");

        using var once = PackSet.Open([last, middle, first]);
        using var again = PackSet.Open([first, last, middle]);
        var modules = PackModules.Of(LoadedCode.Of(once));
        var repeated = PackModules.Of(LoadedCode.Of(again));

        Assert.That(
            repeated.Modules.Select(module => (module.Pack, module.Id)),
            Is.EqualTo(modules.Modules.Select(module => (module.Pack, module.Id))));
    }

    [Test]
    public void Of_APackSetCarryingNoCode_GivesNoModuleAndNoFault()
    {
        using var folder = TestFolder.Create();
        var only = ContentPackAt(folder, "only");

        using var packs = PackSet.Open([only]);
        var modules = PackModules.Of(LoadedCode.Of(packs));

        Assert.Multiple(() =>
        {
            Assert.That(modules.Ok, Is.True, Faults(modules));
            Assert.That(modules.Modules, Is.Empty);
        });
    }

    // Two packs carrying one assembly: the modules of the second are the modules of the first, which no world
    // could tell apart, so the set is refused. Every ID claimed twice is named, each fault naming both packs,
    // rather than only the first one found.
    [Test]
    public void Of_TwoPacksWhoseCodeGivesOneModuleId_RefusesNamingBothPacksAndGivesNoModule()
    {
        using var folder = TestFolder.Create();
        var one = CodePackAt(folder, "one", Lockstep);
        var other = CodePackAt(folder, "other", Lockstep, dependencies: "one");

        using var packs = PackSet.Open([one, other]);
        var modules = PackModules.Of(LoadedCode.Of(packs));

        Assert.Multiple(() =>
        {
            Assert.That(modules.Ok, Is.False);
            Assert.That(modules.Modules, Is.Empty);
            Assert.That(
                modules.Errors.Select(fault => fault.Kind).Distinct(),
                Is.EqualTo(new[] { ContentErrorKind.DuplicateModuleId }));
            Assert.That(
                modules.Errors.Select(fault => fault.Ids[0]),
                Is.EqualTo(LockstepModules.Select(id => id.ToString())));
            Assert.That(modules.Errors[0].Where.Pack, Is.EqualTo("one"));
            Assert.That(modules.Errors[0].Also!.Value.Pack, Is.EqualTo("other"));
        });
    }

    // A pack whose assembly declares nothing refuses the whole set: the code loaded and was listed, so the
    // fault is the declaration's, named by the pack and the path inside it, and no module of any pack comes back.
    [Test]
    public void Of_APackWhoseAssemblyDeclaresNoModule_RefusesTheSetWithThatFault()
    {
        using var folder = TestFolder.Create();
        var good = CodePackAt(folder, "good", Lockstep);
        var bare = CodePackAt(folder, "bare", NoDeclaration, dependencies: "good");

        using var packs = PackSet.Open([good, bare]);
        var modules = PackModules.Of(LoadedCode.Of(packs));

        Assert.Multiple(() =>
        {
            Assert.That(modules.Ok, Is.False);
            Assert.That(modules.Modules, Is.Empty);
            Assert.That(
                modules.Errors.Select(fault => fault.Kind),
                Is.EqualTo(new[] { ContentErrorKind.AssemblyDeclaresNoModule }));
            Assert.That(modules.Errors[0].Where.Pack, Is.EqualTo("bare"));
            Assert.That(modules.Errors[0].Where.Path, Is.EqualTo(FileOf(NoDeclaration)));
        });
    }

    // A load that was refused brings no module and reports the load's own fault, rather than a follow-on one
    // about a declaration that was never read.
    [Test]
    public void Of_ALoadThatWasRefused_GivesNoModuleAndRepeatsItsFault()
    {
        using var folder = TestFolder.Create();
        var only = CodePackAt(folder, "only", Presentation);

        using var packs = PackSet.Open([only]);
        var code = LoadedCode.Of(packs);
        var modules = PackModules.Of(code);

        Assert.Multiple(() =>
        {
            Assert.That(modules.Ok, Is.False);
            Assert.That(modules.Modules, Is.Empty);
            Assert.That(modules.Errors, Is.EqualTo(code.Errors));
        });
    }

    // The module a pack brings is made from the pack's own code, once per world: the maker is what the host
    // holds, so a second world gets a second module rather than the one the identity was read from.
    [Test]
    public void Of_APackCarryingCode_GivesAMakerThatBuildsANewModuleEachTime()
    {
        using var folder = TestFolder.Create();
        var only = CodePackAt(folder, "only", Authority);

        using var packs = PackSet.Open([only]);
        var modules = PackModules.Of(LoadedCode.Of(packs));

        var made = modules.Modules[0].New();
        Assert.Multiple(() =>
        {
            Assert.That(made.Id, Is.EqualTo(modules.Modules[0].Id));
            Assert.That(made, Is.Not.SameAs(modules.Modules[0].New()));
        });
    }

    private static string Faults(PackSet packs) =>
        string.Join("; ", packs.Errors.Select(fault => fault.ToString()));

    private static string Faults(PackModules modules) =>
        string.Join("; ", modules.Errors.Select(fault => fault.ToString()));
}
