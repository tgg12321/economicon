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

    private static readonly string[] TheTwoCodePacks = ["authority", "testmod"];

    // Three packs handed in back to front, so the order the modules come back in can only be the resolved one:
    // the pack set reverses them, and the two that carry code come back in the order the dependencies put them.
    [Test]
    public void Of_ThreePacksOrderedByTheirDependencies_GivesTheirModulesInTheResolvedLoadOrder()
    {
        using var folder = TestFolder.Create();
        var first = ContentPackAt(folder, "first");
        var authority = CodePackAt(folder, "authority", Authority, dependencies: "first");
        var lockstep = CodePackAt(folder, "testmod", Lockstep, dependencies: "authority");

        using var packs = PackSet.Open([lockstep, authority, first]);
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
        var authority = CodePackAt(folder, "authority", Authority, dependencies: "first");
        var lockstep = CodePackAt(folder, "testmod", Lockstep, dependencies: "authority");

        using var once = PackSet.Open([lockstep, authority, first]);
        using var again = PackSet.Open([first, lockstep, authority]);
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
    // rather than only the first one found. The second pack's IDs also sit outside its own ID, which they
    // have to for it to claim the first's: the collision is what is reported, and only once per ID.
    [Test]
    public void Of_TwoPacksWhoseCodeGivesOneModuleId_RefusesNamingBothPacksAndGivesNoModule()
    {
        using var folder = TestFolder.Create();
        var owner = CodePackAt(folder, "testmod", Lockstep);
        var other = CodePackAt(folder, "other", Lockstep, dependencies: "testmod");

        using var packs = PackSet.Open([owner, other]);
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
            Assert.That(modules.Errors[0].Where.Pack, Is.EqualTo("testmod"));
            Assert.That(modules.Errors[0].Also!.Value.Pack, Is.EqualTo("other"));
        });
    }

    // A module's ID is the pack's own word for what it brings, so it has to sit under the pack's ID: a module
    // declared under another pack's ID would answer for content that pack's own code and data refer to.
    [Test]
    public void Of_APackWhoseModuleIdIsNotUnderItsOwnId_RefusesNamingThePackTheFileAndTheIdItNeeded()
    {
        using var folder = TestFolder.Create();
        var elsewhere = CodePackAt(folder, "elsewhere", Lockstep);

        using var packs = PackSet.Open([elsewhere]);
        var modules = PackModules.Of(LoadedCode.Of(packs));

        Assert.Multiple(() =>
        {
            Assert.That(modules.Ok, Is.False);
            Assert.That(modules.Modules, Is.Empty);
            Assert.That(
                modules.Errors.Select(fault => fault.Kind).Distinct(),
                Is.EqualTo(new[] { ContentErrorKind.ModuleIdOutsideItsPack }));
            Assert.That(
                modules.Errors.Select(fault => fault.Ids[0]),
                Is.EqualTo(LockstepModules.Select(id => id.ToString())));
            Assert.That(modules.Errors[0].Where.Pack, Is.EqualTo("elsewhere"));
            Assert.That(modules.Errors[0].Where.Path, Is.EqualTo(FileOf(Lockstep)));
            Assert.That(modules.Errors[0].Message, Does.Contain("elsewhere:widgets"));
        });
    }

    // A pack whose assembly declares nothing refuses the whole set: the code loaded and was listed, so the
    // fault is the declaration's, named by the pack and the path inside it, and no module of any pack comes back.
    [Test]
    public void Of_APackWhoseAssemblyDeclaresNoModule_RefusesTheSetWithThatFault()
    {
        using var folder = TestFolder.Create();
        var good = CodePackAt(folder, "testmod", Lockstep);
        var bare = CodePackAt(folder, "bare", NoDeclaration, dependencies: "testmod");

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
        var only = CodePackAt(folder, "authority", Authority);

        using var packs = PackSet.Open([only]);
        var modules = PackModules.Of(LoadedCode.Of(packs));

        var made = modules.Modules[0].New();
        Assert.Multiple(() =>
        {
            Assert.That(made.Id, Is.EqualTo(modules.Modules[0].Id));
            Assert.That(made, Is.Not.SameAs(modules.Modules[0].New()));
        });
    }

    // Making a module is the first line of a pack's own code to run, and it may do anything, including throw.
    // The loader has to answer for that the way it answers for a bad file: name the pack, the file and the
    // module, keep what the mod's code said so the modder can fix it, and build nothing of a world.
    [Test]
    public void Of_APackWhoseModuleThrowsWhenMade_RefusesNamingItAndKeepingWhatItThrew()
    {
        using var folder = TestFolder.Create();
        var breaks = CodePackAt(folder, "testthrows", ThrowsWhenMade);

        using var packs = PackSet.Open([breaks]);
        var modules = PackModules.Of(LoadedCode.Of(packs));

        Assert.Multiple(() =>
        {
            Assert.That(modules.Ok, Is.False);
            Assert.That(modules.Modules, Is.Empty);
            Assert.That(modules.Errors[0].Kind, Is.EqualTo(ContentErrorKind.ModuleThrewWhenMade));
            Assert.That(modules.Errors[0].Where.Pack, Is.EqualTo("testthrows"));
            Assert.That(modules.Errors[0].Where.Path, Is.EqualTo(FileOf(ThrowsWhenMade)));
            Assert.That(modules.Errors[0].Message, Does.Contain("TestMod.Throws.TillThatWillNotOpen"));
            Assert.That(modules.Errors[0].Message, Does.Contain("the till has no drawer"));
        });
    }

    // A mod compiled against a member the assembly it is handed no longer has: here the pack ships the second
    // build of the library, whose code the mod was not compiled against. Nothing says so until the module is
    // made and the runtime goes looking for the member, so this is the same boundary, reported as its own
    // fault because the fix is a different one: the build the mod needs, not the mod's own code.
    [Test]
    public void Of_APackWhoseModuleNeedsAMemberItsLibraryHasDropped_RefusesNamingItAndWhatIsMissing()
    {
        using var folder = TestFolder.Create();
        var behind = CodePackAt(folder, "testwithdrawn", NeedsWithdrawn);
        LibraryInPackAt(folder, "testwithdrawn", "two");

        using var packs = PackSet.Open([behind]);
        var modules = PackModules.Of(LoadedCode.Of(packs));

        Assert.Multiple(() =>
        {
            Assert.That(modules.Ok, Is.False);
            Assert.That(modules.Modules, Is.Empty);
            Assert.That(modules.Errors[0].Kind, Is.EqualTo(ContentErrorKind.CodeNeedsAMissingMember));
            Assert.That(modules.Errors[0].Where.Pack, Is.EqualTo("testwithdrawn"));
            Assert.That(modules.Errors[0].Where.Path, Is.EqualTo(FileOf(NeedsWithdrawn)));
            Assert.That(
                modules.Errors[0].Message,
                Does.Contain("TestMod.NeedsWithdrawn.CounterOnAWithdrawnMember"));
            Assert.That(modules.Errors[0].Message, Does.Contain("Withdrawn"));
        });
    }

    // A presentation assembly declares screens, not modules, so the modules of a load a drawing host took come
    // from its simulation assemblies alone: without this the load would be refused for a presentation assembly
    // that declares no module, which is every one of them.
    [Test]
    public void Of_ALoadAHostThatDrawsTook_BringsTheModulesOfItsSimulationAssembliesAlone()
    {
        using var folder = TestFolder.Create();
        var only = CodePackAt(
            folder,
            "testmod",
            [(Lockstep, PackAssemblyRuns.Simulation), (Presentation, PackAssemblyRuns.Presentation)]);

        using var packs = PackSet.Open([only]);
        var modules = PackModules.Of(LoadedCode.Of(packs, draws: true));

        Assert.Multiple(() =>
        {
            Assert.That(modules.Ok, Is.True, Faults(modules));
            Assert.That(modules.Modules.Select(module => module.Id), Is.EqualTo(LockstepModules));
        });
    }

    private static string Faults(PackSet packs) =>
        string.Join("; ", packs.Errors.Select(fault => fault.ToString()));

    private static string Faults(PackModules modules) =>
        string.Join("; ", modules.Errors.Select(fault => fault.ToString()));
}
