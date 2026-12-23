// SPDX-License-Identifier: AGPL-3.0-only

using System.IO.Compression;
using System.Reflection;
using System.Runtime.Loader;
using System.Text;
using Economicon.Content;
using Economicon.Content.Tests;
using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Mods.Tests;

/// <summary>
/// Loading the code a pack carries, and reading what it declares. The assemblies these tests load are the
/// stand-in mods, built by the solution and copied into pack folders, never referenced: nothing here knows one
/// of their types at compile time, so a module's identity is only ever what the loaded code itself reports.
/// </summary>
[TestFixture]
public sealed class PackCodeTests
{
    private const string StandInMod = "TestMod";

    /// <summary>The engine assemblies a mod is built on, which a pack may ship a stale build of.</summary>
    private const string SimAssembly = "Economicon.Sim";

    private const string CoreAssembly = "Economicon.Core";

    // The modules testmods/TestMod declares, in the order its declaration lists them, with the identity each
    // one is compiled with. A test that loads the mod gets these and nothing else; UndeclaredModule, which the
    // declaration leaves out, is absent from every one of them.
    private static readonly NamespacedId[] DeclaredIds =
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

    private static readonly ModuleVersion[] DeclaredVersions =
    [
        new(1, 0, 0),
        new(1, 0, 0),
        new(1, 0, 0),
        new(1, 0, 0),
        new(1, 0, 0),
        new(2, 1, 0),
        new(1, 0, 0),
        new(4, 2, 0),
    ];

    private static readonly NamespacedId[][] DeclaredDependsOn =
    [
        [],
        [],
        [],
        [],
        [],
        [new("diag:load")],
        [],
        [new("engine:core-load")],
    ];

    [Test]
    public void Declared_AssemblyInThePack_GivesBackTheModulesItDeclaresAsTheyAreCompiled()
    {
        var code = CodeIn(StandInMod);
        var declared = code.Declared(code.Load(FileOf(StandInMod)));

        var made = declared.Modules.Select(declaration => declaration.New()).ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(declared.Error, Is.Null);
            Assert.That(made.Select(module => module.Id), Is.EqualTo(DeclaredIds));
            Assert.That(made.Select(module => module.Version), Is.EqualTo(DeclaredVersions));
            Assert.That(made.Select(module => module.DependsOn), Is.EqualTo(DeclaredDependsOn));
        });
    }

    [Test]
    public void Declared_ATypeTheDeclarationLeavesOut_IsNeverMade()
    {
        // UndeclaredModule is a public module of the same assembly whose constructor throws, so a loader that
        // scanned for modules instead of reading the declaration would fail this test rather than pass it
        // quietly with one module too many.
        var code = CodeIn(StandInMod);
        var declared = code.Declared(code.Load(FileOf(StandInMod)));

        var made = declared.Modules.Select(declaration => declaration.New()).ToArray();

        Assert.That(made.Select(module => module.Id), Has.No.Member(new NamespacedId("testmod:undeclared")));
    }

    [Test]
    public void Load_AssemblyInThePack_KeepsTheBytesItLoadedFrom()
    {
        var loaded = CodeIn(StandInMod).Load(FileOf(StandInMod));

        Assert.That(loaded.Bytes.ToArray(), Is.EqualTo(File.ReadAllBytes(FilePathOf(StandInMod))));
    }

    [Test]
    public void Load_AssemblyInThePack_NamesThePathInsideThePackItCameFrom()
    {
        var loaded = CodeIn(StandInMod).Load(FileOf(StandInMod));

        Assert.That(loaded.Path, Is.EqualTo(FileOf(StandInMod)));
    }

    [TestCase(StandInMod, SimTier.L)]
    [TestCase("TestMod.Authority", SimTier.A)]
    public void Load_AStampedAssembly_ReportsTheTierOfItsStamp(string assembly, SimTier tier)
    {
        var loaded = CodeIn(assembly).Load(FileOf(assembly));

        Assert.Multiple(() =>
        {
            Assert.That(loaded.Error, Is.Null);
            Assert.That(loaded.Tier, Is.EqualTo(tier));
        });
    }

    [Test]
    public void Load_AnAssemblyWithNoTierStamp_RefusesNamingThePackAndTheFile()
    {
        // The presentation stand-in mod: a real assembly a pack may carry, with no tier stamp because its
        // project is not a simulation assembly. A manifest calling it one changes nothing (design section 5).
        var loaded = CodeIn("TestMod.Presentation").Load(FileOf("TestMod.Presentation"));

        Assert.Multiple(() =>
        {
            Assert.That(loaded.Assembly, Is.Null);
            Assert.That(loaded.Tier, Is.Null);
            Assert.That(loaded.Error!.Kind, Is.EqualTo(ContentErrorKind.AssemblyNotStampedWithTier));
            Assert.That(loaded.Error.Where.Pack, Is.EqualTo("testmod-presentation"));
            Assert.That(loaded.Error.Where.Path, Is.EqualTo(FileOf("TestMod.Presentation")));
            Assert.That(loaded.Error.Message, Does.Contain("carries no tier stamp"));
        });
    }

    // An assembly whose declaration is unusable still loads and still reports its tier: a host lists what the
    // pack carries before anything resolves a type the mod named, so the fault can only come from this step.
    [Test]
    public void Declared_AnAssemblyThatDeclaresNoModule_RefusesNamingThePackAndTheFile()
    {
        var code = CodeIn("TestMod.NoDeclaration");
        var loaded = code.Load(FileOf("TestMod.NoDeclaration"));

        var declared = code.Declared(loaded);

        Assert.Multiple(() =>
        {
            Assert.That(loaded.Error, Is.Null);
            Assert.That(declared.Modules, Is.Empty);
            Assert.That(declared.Error!.Kind, Is.EqualTo(ContentErrorKind.AssemblyDeclaresNoModule));
            Assert.That(declared.Error.Where.Pack, Is.EqualTo("testmod-nodeclaration"));
            Assert.That(declared.Error.Where.Path, Is.EqualTo(FileOf("TestMod.NoDeclaration")));
            Assert.That(declared.Error.Message, Does.Contain("declares no module"));
        });
    }

    [Test]
    public void Declared_ADeclarationNamingTypesThatCannotBeModules_RefusesSayingWhatIsWrongWithEach()
    {
        var code = CodeIn("TestMod.BadDeclaration");
        var loaded = code.Load(FileOf("TestMod.BadDeclaration"));

        var declared = code.Declared(loaded);

        Assert.Multiple(() =>
        {
            Assert.That(loaded.Error, Is.Null);
            Assert.That(declared.Modules, Is.Empty);
            Assert.That(declared.Error!.Kind, Is.EqualTo(ContentErrorKind.DeclaredModuleUnusable));
            Assert.That(declared.Error.Where.Pack, Is.EqualTo("testmod-baddeclaration"));
            Assert.That(declared.Error.Message, Does.Contain("System.String is not a module"));
            Assert.That(declared.Error.Message, Does.Contain("the type at position 2 of the declaration is missing"));
            Assert.That(
                declared.Error.Message,
                Does.Contain("TestMod.BadDeclaration.SizedFloorModule cannot be made without arguments"));
        });
    }

    [Test]
    public void Declared_AnAssemblyThatWasRefused_SaysToReadTheRefusalInstead()
    {
        var code = CodeIn("TestMod.Presentation");
        var refused = code.Load(FileOf("TestMod.Presentation"));

        Assert.That(() => code.Declared(refused), Throws.ArgumentException);
    }

    [Test]
    public void Declared_AModBuiltAgainstTheEngine_BindsToTheHostsOwnTypes()
    {
        var code = CodeIn(StandInMod);
        var declared = code.Declared(code.Load(FileOf(StandInMod)));

        var first = declared.Modules[0].New();

        // The mod's module arrives as the host's own IModule, and the ID it reports is the host's own
        // NamespacedId: against a second copy of the engine neither the cast nor this comparison would hold.
        Assert.That(first.Id, Is.EqualTo(new NamespacedId("testmod:widgets")));
    }

    // The fault this whole goal is about: a pack shipping its own build of an engine assembly. If the loader
    // read that copy, the mod's types would come from it and a run would hold two of every engine type. The
    // files staged here are real, readable assemblies - the host's own builds - so a loader that preferred the
    // pack's own file would load them and bind the mod to them rather than fail over a file it cannot read.
    [Test]
    public void New_WithRealEngineAssembliesStagedBesideTheMod_BindsTheModuleToTheHostsOwn()
    {
        using var folder = TestFolder.Create();
        folder.WriteBytes(FileOf(StandInMod), File.ReadAllBytes(FilePathOf(StandInMod)));
        StageTheHostsOwnBuildOf(folder, SimAssembly);
        StageTheHostsOwnBuildOf(folder, CoreAssembly);
        var code = new PackCode(OpenPack("shipstheengine", folder.Path));

        var loaded = code.Load(FileOf(StandInMod));

        // The mod's own tier stamp is a type out of the engine, so a loader that served the pack's copy
        // leaves the host reading for a stamp that is no longer the one the mod carries: the load refuses the
        // mod here, before a module is ever made. Said out loud, because it is the first thing to go wrong.
        Assert.That(loaded.Error, Is.Null, "the mod should load against the host's own engine");

        var module = code.Declared(loaded).Modules[0].New();
        var itsContext = AssemblyLoadContext.GetLoadContext(module.GetType().Assembly)!;

        Assert.Multiple(() =>
        {
            // A type implements only the interface its own code was built against, so a module that is the
            // host's own IModule was bound to the host's assembly, not to the copy staged beside it.
            Assert.That(typeof(IModule).IsAssignableFrom(module.GetType()), Is.True);

            // And the value type that interface names arrives as the host's own.
            Assert.That(module.Id, Is.EqualTo(new NamespacedId("testmod:widgets")));

            // Asked the way the runtime asks when it binds one of the mod's own references: out of the pack's
            // own context, both engine names give the very assembly this test is compiled against.
            Assert.That(
                itsContext.LoadFromAssemblyName(new AssemblyName(SimAssembly)),
                Is.SameAs(typeof(IModule).Assembly));
            Assert.That(
                itsContext.LoadFromAssemblyName(new AssemblyName(CoreAssembly)),
                Is.SameAs(typeof(NamespacedId).Assembly));
        });
    }

    // The narrower claim, and the only one that can be made about the file itself: the pack's copy is never
    // opened. It is held with no sharing for the whole load, so a loader that read a byte of it would fail
    // here. It cannot say which copy won - a loader that tried the pack's own file and fell back to the host's
    // when that read failed would pass - which is what the test above is for.
    [Test]
    public void Load_AnEngineAssemblyBesideTheMod_NeverOpensThePacksCopy()
    {
        using var folder = TestFolder.Create();
        folder.WriteBytes(FileOf(StandInMod), File.ReadAllBytes(FilePathOf(StandInMod)));
        StageTheHostsOwnBuildOf(folder, SimAssembly);

        using var held = new FileStream(
            folder.PathOf(FileOf(SimAssembly)),
            FileMode.Open,
            FileAccess.Read,
            FileShare.None);
        var code = new PackCode(OpenPack("beside", folder.Path));

        var declared = code.Declared(code.Load(FileOf(StandInMod)));

        Assert.That(declared.Modules[0].New().Id, Is.EqualTo(new NamespacedId("testmod:widgets")));
    }

    [Test]
    public void Load_OnAHostThatLoadsNoCode_RefusesNamingThePackAndTheFile()
    {
        var code = new PackCode(OpenPack(PackIdOf(StandInMod), PackFolderFor(StandInMod)), dynamicCodeSupported: false);

        var loaded = code.Load(FileOf(StandInMod));

        Assert.Multiple(() =>
        {
            Assert.That(loaded.Assembly, Is.Null);
            Assert.That(loaded.Bytes.IsEmpty, Is.True);
            Assert.That(loaded.Error!.Kind, Is.EqualTo(ContentErrorKind.HostLoadsNoCode));
            Assert.That(loaded.Error.Where.Pack, Is.EqualTo("testmod"));
            Assert.That(loaded.Error.Where.Path, Is.EqualTo(FileOf(StandInMod)));
            Assert.That(loaded.Error.Message, Does.Contain("native build loads no mod code"));
        });
    }

    [Test]
    public void Load_AFileThatIsNotInThePack_RefusesWithoutLoadingAnything()
    {
        var loaded = CodeIn(StandInMod).Load("code/NotHere.dll");

        Assert.Multiple(() =>
        {
            Assert.That(loaded.Assembly, Is.Null);
            Assert.That(loaded.Error!.Kind, Is.EqualTo(ContentErrorKind.FileNotInPack));
            Assert.That(loaded.Error.Where.Pack, Is.EqualTo(PackIdOf(StandInMod)));
            Assert.That(loaded.Error.Where.Path, Is.EqualTo("code/NotHere.dll"));
        });
    }

    // What a pack holds where its manifest names an assembly is whatever the modder shipped: a build cut
    // short, a source file under a built file's name, an archive nobody unpacked. None of them is an assembly,
    // and the runtime refusing the bytes is the only thing that can say so, so the loader has to turn that
    // refusal into a fault naming the pack and the file rather than let it out of the load.
    [TestCaseSource(nameof(FilesThatAreNotAssemblies))]
    public void Load_AFileThatIsNotAnAssembly_RefusesNamingThePackAndTheFile(byte[] bytes)
    {
        using var folder = TestFolder.Create();
        folder.WriteBytes(FileOf(StandInMod), bytes);
        var code = new PackCode(OpenPack(PackIdOf(StandInMod), folder.Path));

        var loaded = code.Load(FileOf(StandInMod));

        Assert.Multiple(() =>
        {
            Assert.That(loaded.Assembly, Is.Null);
            Assert.That(loaded.Error!.Kind, Is.EqualTo(ContentErrorKind.FileIsNotAnAssembly));
            Assert.That(loaded.Error.Where.Pack, Is.EqualTo(PackIdOf(StandInMod)));
            Assert.That(loaded.Error.Where.Path, Is.EqualTo(FileOf(StandInMod)));
            Assert.That(loaded.Error.Message, Does.Contain("not a .NET assembly"));
        });
    }

    private static IEnumerable<TestCaseData> FilesThatAreNotAssemblies()
    {
        yield return new TestCaseData(File.ReadAllBytes(FilePathOf(StandInMod))[..128])
            .SetName("a build cut short");
        yield return new TestCaseData(Encoding.UTF8.GetBytes("the source, under the build's name"))
            .SetName("a text file");
        yield return new TestCaseData(AnArchive()).SetName("an archive");
    }

    private static byte[] AnArchive()
    {
        using var bytes = new MemoryStream();
        using (var archive = new ZipArchive(bytes, ZipArchiveMode.Create, leaveOpen: true))
        {
            using var entry = archive.CreateEntry(FileOf(StandInMod)).Open();
            entry.WriteByte(0);
        }

        return bytes.ToArray();
    }

    /// <summary>The loader for the pack folder the build copied <paramref name="assembly"/> into.</summary>
    private static PackCode CodeIn(string assembly) =>
        new(OpenPack(PackIdOf(assembly), PackFolderFor(assembly)));

    /// <summary>Where a stand-in mod sits inside its pack: the path a manifest would carry.</summary>
    private static string FileOf(string assembly) => $"code/{assembly}.dll";

    /// <summary>
    /// Puts the host's own build of an engine assembly inside the pack, under the file name it carries: a
    /// real, readable assembly, which is what a modder shipping a stale engine build beside a mod leaves.
    /// </summary>
    private static void StageTheHostsOwnBuildOf(TestFolder folder, string engine) =>
        folder.WriteBytes(
            FileOf(engine),
            File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, $"{engine}.dll")));

    private static string PackFolderFor(string assembly) =>
        Path.Combine(AppContext.BaseDirectory, "packs", assembly);

    private static string FilePathOf(string assembly) =>
        Path.Combine(PackFolderFor(assembly), "code", $"{assembly}.dll");

    // A pack ID is lower case with hyphens, so the stand-in mods' assembly names become one each.
    private static string PackIdOf(string assembly) => assembly.Replace('.', '-').ToLowerInvariant();

    private static ContentPack OpenPack(string id, string root)
    {
        var opened = FolderPack.Open(id, root);
        Assert.That(opened.Error, Is.Null, "the pack holding a stand-in mod should open");
        return opened.Pack!;
    }
}
