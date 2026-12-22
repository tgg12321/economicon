// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Content.Tests;
using Economicon.Sim;
using NUnit.Framework;
using static Economicon.Mods.Tests.StandInPacks;

namespace Economicon.Mods.Tests;

/// <summary>
/// What a pack's code may reach outside its own files: the types of a pack it declared a dependency on, and
/// the private libraries it carries itself. A pack is built on packs, not on whatever else a run happens to
/// have loaded, so a mod that reaches another pack's assembly without saying so is refused, and two packs
/// carrying different versions of one library each keep their own.
/// </summary>
[TestFixture]
public sealed class PacksBuiltOnPacksTests
{
    private static readonly string[] TheWiderShelfsModuleIds = ["testshelf:shelf", "testwideshelf:shelf"];
    private static readonly string[] TheBorrowerAndTheLender = ["testwideshelf", "testshelf"];

    // The proof a dependency's types are one type and not two: the widened shelf is cut from the shelf of the
    // pack it depends on, so a loader that had read that pack's assembly twice would hand the two packs two
    // base types that are equal in name and different as objects, and a world would have two shelves.
    [Test]
    public void Of_APackNamingTypesOfThePackItDependsOn_GivesBothPacksOneType()
    {
        using var folder = TestFolder.Create();
        var shelf = CodePackAt(folder, "testshelf", Shelf);
        var wider = CodePackAt(folder, "testwideshelf", WideShelf, dependencies: "testshelf");

        using var packs = PackSet.Open([wider, shelf]);
        var code = LoadedCode.Of(packs);
        var modules = PackModules.Of(code);

        Assert.That(code.Ok, Is.True, Faults(code.Errors));
        Assert.That(modules.Ok, Is.True, Faults(modules.Errors));
        var shelfsOwn = modules.Modules[0].New().GetType();
        var widened = modules.Modules[1].New().GetType();
        Assert.Multiple(() =>
        {
            Assert.That(modules.Modules.Select(module => module.Id.ToString()), Is.EqualTo(TheWiderShelfsModuleIds));
            Assert.That(widened.BaseType, Is.SameAs(shelfsOwn));
        });
    }

    // Undeclared, so the dependency is not part of the content fingerprint and a run could start without the
    // pack the code needs. The refusal has to come at load, before any module is made, or a world would be
    // built on a pack nobody said was needed.
    [Test]
    public void Of_APackUsingAnotherPacksAssemblyItNeverDeclared_RefusesNamingBothPacksAndTheFile()
    {
        using var folder = TestFolder.Create();
        var shelf = CodePackAt(folder, "testshelf", Shelf);
        var wider = CodePackAt(folder, "testwideshelf", WideShelf);

        using var packs = PackSet.Open([shelf, wider]);
        var code = LoadedCode.Of(packs);
        var modules = PackModules.Of(code);

        Assert.Multiple(() =>
        {
            Assert.That(code.Ok, Is.False);
            Assert.That(
                code.Errors.Select(fault => fault.Kind),
                Is.EqualTo(new[] { ContentErrorKind.CodeFromAnUndeclaredPack }));
            Assert.That(code.Errors.Single().Message, Does.Contain(FileOf(Shelf)));
            Assert.That(code.Errors.Single().Message, Does.Contain("testwideshelf").And.Contain("testshelf"));
            Assert.That(code.Errors.Single().Ids, Is.EquivalentTo(TheBorrowerAndTheLender));
            Assert.That(modules.Modules, Is.Empty);
        });
    }

    // Two packs, one library name, two versions of it: the version a mod was built against is not the version
    // its pack ships, and nothing in the set may make one pack see the other's. The module each pack brings
    // reads its name and its version out of the library, so a pack handed the wrong build says so.
    [Test]
    public void Of_TwoPacksCarryingTheirOwnBuildOfOneLibrary_GivesEachPackItsOwnVersion()
    {
        using var folder = TestFolder.Create();
        var first = CodePackAt(folder, "testlibone", NeedsLibrary);
        LibraryInPackAt(folder, "testlibone", "one");
        var second = CodePackAt(folder, "testlibtwo", NeedsLibrary);
        LibraryInPackAt(folder, "testlibtwo", "two");

        using var packs = PackSet.Open([first, second]);
        var code = LoadedCode.Of(packs);
        var modules = PackModules.Of(code);

        Assert.That(code.Ok, Is.True, Faults(code.Errors));
        Assert.That(modules.Ok, Is.True, Faults(modules.Errors));
        Assert.Multiple(() =>
        {
            Assert.That(modules.Modules[0].New().Version, Is.EqualTo(new ModuleVersion(1, 0, 0)));
            Assert.That(modules.Modules[1].New().Version, Is.EqualTo(new ModuleVersion(2, 0, 0)));
        });
    }

    // A private library is read where the pack's code first asks for it, long after the manifest's own
    // assemblies were read, so a pack shipping something that is not an assembly under a library's name must
    // still be refused as a fault naming that pack rather than let the runtime's own refusal out of the load.
    [Test]
    public void Of_APackWhoseLibraryIsNotAnAssembly_RefusesNamingThePackAndWhatWentWrong()
    {
        using var folder = TestFolder.Create();
        var only = CodePackAt(folder, "testlibone", NeedsLibrary);
        folder.WriteBytes($"testlibone/code/{LibraryFile}", "the source, under the build's name"u8.ToArray());

        using var packs = PackSet.Open([only]);
        var code = LoadedCode.Of(packs);
        var modules = PackModules.Of(code);

        Assert.Multiple(() =>
        {
            Assert.That(code.Ok, Is.True, Faults(code.Errors));
            Assert.That(modules.Ok, Is.False);
            Assert.That(modules.Modules, Is.Empty);
            Assert.That(modules.Errors.Single().Where.Pack, Is.EqualTo("testlibone"));
            Assert.That(modules.Errors.Single().Where.Path, Is.EqualTo(FileOf(NeedsLibrary)));
        });
    }

    private static string Faults(IEnumerable<ContentError> errors) =>
        string.Join("; ", errors.Select(fault => fault.ToString()));
}
