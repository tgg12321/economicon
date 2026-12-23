// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Content.Tests;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;
using Microsoft.Extensions.Logging;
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

    // The shelf the stand-in mod of the test below registers, as wide as its private library says.
    private static readonly NamespacedId TheShelf = new("testlatelibrary:shelf-places");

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

    // A private library is read while its pack is still open, with the manifest's own assemblies, so a pack
    // shipping something that is not an assembly under a library's name is refused there: a fault naming the
    // pack and the file, never the runtime's own refusal thrown out of the load.
    [Test]
    public void Of_APackWhoseLibraryIsNotAnAssembly_RefusesNamingThePackAndWhatWentWrong()
    {
        using var folder = TestFolder.Create();
        var only = CodePackAt(folder, "testlibone", NeedsLibrary);
        folder.WriteBytes($"testlibone/code/{LibraryFile}", "the source, under the build's name"u8.ToArray());

        using var packs = PackSet.Open([only]);
        var code = LoadedCode.Of(packs);

        Assert.That(code.Ok, Is.False);
        var fault = code.Errors.Single();
        Assert.Multiple(() =>
        {
            Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.FileIsNotAnAssembly));
            Assert.That(fault.Where.Pack, Is.EqualTo("testlibone"));
            Assert.That(fault.Where.Path, Is.EqualTo($"code/{LibraryFile}"));
            Assert.That(PackModules.Of(code).Modules, Is.Empty);
        });
    }

    // A host makes its modules, closes the pack set (src/Economicon.Cli/ScenarioCode.cs does exactly that) and
    // only then builds a world out of them. A zip pack's files are unreachable once it is closed, so a private
    // library first asked for at that point would be read from a pack that is no longer there: the bytes of
    // everything a pack's code is built on have to be taken while the pack is still open. This module reads
    // its library nowhere but in its registration, so a world holding its shelf at all is a world whose
    // modules found the library after the pack was gone.
    [TestCase(false)]
    [TestCase(true)]
    public void Of_APackCarryingAPrivateLibrary_BuildsAWorldOnItsCodeAfterTheSetIsClosed(bool zipped)
    {
        using var folder = TestFolder.Create();
        CodePackAt(folder, "testlatelibrary", LateLibrary);
        LibraryInPackAt(folder, "testlatelibrary", "one");
        var only = zipped ? ZippedUp(folder, "testlatelibrary") : folder.PathOf("testlatelibrary");

        PackModules modules;
        using (var packs = PackSet.Open([only]))
        {
            modules = PackModules.Of(LoadedCode.Of(packs));
        }

        Assert.That(modules.Ok, Is.True, Faults(modules.Errors));
        var module = modules.Modules.Single().New();
        Assert.Multiple(() =>
        {
            Assert.That(module.Id.ToString(), Is.EqualTo("testlatelibrary:shelf"));
            Assert.That(module.Version.ToString(), Is.EqualTo("1.0.0"));
            Assert.That(module.DependsOn, Is.Empty);
            Assert.That(PlacesFilledIn(module, ticks: 3), Is.EqualTo(3));
        });
    }

    // The last step of a host that closed its packs: a world built out of the modules it made, advanced a few
    // ticks. The module's shelf is as wide as its private library says and its own system fills a place a
    // tick, so the number that comes back is one the pack's own build of the library had to be read for.
    private static long PlacesFilledIn(IModule module, int ticks)
    {
        using var jobs = new JobScheduler(threadCount: 1);
        using var metrics = new MetricSampler(capacity: 4);
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var world = new WorldBuilder([module])
        {
            Seed = new WorldSeed(1),
            Time = TimeProvider.System,
            Log = log,
            Metrics = metrics,
            Profiler = new Profiler(TimeProvider.System, capacity: 4),
            Jobs = jobs,
            ChunkSize = 64,
            MaximumLiveEntityIds = 1,
            TimedTickCapacity = 1,
        }.Build();
        for (var tick = 0; tick < ticks; tick++)
        {
            world.Advance();
        }

        return ((TableStore)world.GetStore(TheShelf)).Read<long>(0)[0];
    }

    private static string Faults(IEnumerable<ContentError> errors) =>
        string.Join("; ", errors.Select(fault => fault.ToString()));
}
