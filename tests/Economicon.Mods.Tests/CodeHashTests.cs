// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Content.Tests;
using NUnit.Framework;
using static Economicon.Mods.Tests.StandInPacks;

namespace Economicon.Mods.Tests;

/// <summary>
/// The code part of a load: for each pack that brought code, every file whose bytes became an assembly, with
/// a hash over exactly those bytes. This is what lets a save, a replay or a joining peer tell one build of a
/// mod from another when the mod's ID and version say they are the same (work/m6-code-fingerprint/goal.md).
/// </summary>
[TestFixture]
public sealed class CodeHashTests
{
    [Test]
    public void Of_APackCarryingCode_HashesTheBytesOfEveryAssemblyItLoaded()
    {
        using var folder = TestFolder.Create();
        var only = CodePackAt(folder, "only", Lockstep);

        using var packs = PackSet.Open([only]);
        var code = LoadedCode.Of(packs);

        var hashed = code.Packs.Single().Hashed;
        Assert.Multiple(() =>
        {
            Assert.That(code.Ok, Is.True);
            Assert.That(hashed.Select(assembly => assembly.Path), Is.EqualTo(new[] { FileOf(Lockstep) }));
            Assert.That(hashed.Single().Hash, Is.Not.Zero);
        });
    }

    // The hash is over the bytes, not over the file name or the manifest: these two packs agree on everything
    // a manifest and a module declaration can say, and differ only in which build of the mod they carry.
    [Test]
    public void Of_TwoPacksCarryingTwoBuildsOfOneMod_HashesThemDifferently()
    {
        using var folder = TestFolder.Create();
        var first = RebuiltCodePackAt(folder, "first", "one");
        var second = RebuiltCodePackAt(folder, "second", "two");

        using var firstPacks = PackSet.Open([first]);
        using var secondPacks = PackSet.Open([second]);
        var firstCode = LoadedCode.Of(firstPacks);
        var secondCode = LoadedCode.Of(secondPacks);

        Assert.Multiple(() =>
        {
            Assert.That(firstCode.Ok, Is.True);
            Assert.That(secondCode.Ok, Is.True);

            // The same file name, so nothing but the bytes tells the two apart.
            Assert.That(
                firstCode.Packs.Single().Hashed.Single().Path,
                Is.EqualTo(secondCode.Packs.Single().Hashed.Single().Path));
            Assert.That(
                firstCode.Packs.Single().Hashed.Single().Hash,
                Is.Not.EqualTo(secondCode.Packs.Single().Hashed.Single().Hash));

            // And the same module under the same ID and version, which is why the hash has to be what differs.
            Assert.That(
                PackModules.Of(firstCode).Modules.Select(module => (module.Id, module.New().Version)),
                Is.EqualTo(PackModules.Of(secondCode).Modules.Select(module => (module.Id, module.New().Version))));
        });
    }

    // A zip pack and a folder pack read the same bytes through the same path, so the part cannot depend on
    // how the pack was shipped: a player who zipped his mods keeps every save he made with them unzipped.
    [Test]
    public void Of_OnePackAsAFolderAndAsAZip_HashesBothTheSame()
    {
        using var folder = TestFolder.Create();
        var unzipped = CodePackAt(folder, "only", Lockstep);
        var zipped = ZippedUp(folder, "only");

        using var fromTheFolder = PackSet.Open([unzipped]);
        var ofTheFolder = LoadedCode.Of(fromTheFolder).Packs.Single().Hashed;
        using var fromTheZip = PackSet.Open([zipped]);
        var ofTheZip = LoadedCode.Of(fromTheZip).Packs.Single().Hashed;

        Assert.That(ofTheZip, Is.EqualTo(ofTheFolder));
    }

    // A private library is never named by a manifest, so it would be the easy thing to leave out - and it is
    // code that runs, so leaving it out would let a modder change what his mod does without the part moving.
    [Test]
    public void Of_APackWhosePrivateLibraryItsCodeNeeds_HashesTheLibraryToo()
    {
        using var folder = TestFolder.Create();
        var only = CodePackAt(folder, "only", NeedsLibrary);
        LibraryInPackAt(folder, "only", "one");

        using var packs = PackSet.Open([only]);
        var code = LoadedCode.Of(packs);

        Assert.Multiple(() =>
        {
            Assert.That(code.Ok, Is.True);
            Assert.That(
                code.Packs.Single().Hashed.Select(assembly => assembly.Path),
                Is.EqualTo(new[] { $"code/{LibraryFile}", FileOf(NeedsLibrary) }));
        });
    }

    // Two packs carrying two builds of one library under one file name: each pack's part is its own file's
    // bytes, so the pack that ships the newer build is the one whose part moved.
    [Test]
    public void Of_TwoPacksShippingTwoBuildsOfOneLibrary_HashesEachPacksOwnBuild()
    {
        using var folder = TestFolder.Create();
        var first = CodePackAt(folder, "first", NeedsLibrary);
        LibraryInPackAt(folder, "first", "one");
        var second = CodePackAt(folder, "second", LateLibrary);
        LibraryInPackAt(folder, "second", "two");

        using var packs = PackSet.Open([first, second]);
        var code = LoadedCode.Of(packs);

        var libraries = code.Packs
            .Select(pack => pack.Hashed
                .Single(assembly => string.Equals(assembly.Path, $"code/{LibraryFile}", StringComparison.Ordinal))
                .Hash)
            .ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(code.Ok, Is.True);
            Assert.That(libraries, Has.Length.EqualTo(2));
            Assert.That(libraries[0], Is.Not.EqualTo(libraries[1]));
        });
    }

    // A headless run never opens a presentation assembly's file, so there are no bytes of it to hash: the
    // part holds what ran, and leaving a presentation assembly out of it is what lets a modder ship a new
    // look without every save made with his mod refusing to load.
    [Test]
    public void Of_APackNamingAPresentationAssembly_LeavesItOutOfTheHashedList()
    {
        using var folder = TestFolder.Create();
        var only = CodePackAt(
            folder,
            "only",
            [(Lockstep, PackAssemblyRuns.Simulation), (Presentation, PackAssemblyRuns.Presentation)]);

        using var packs = PackSet.Open([only]);
        var code = LoadedCode.Of(packs);

        Assert.Multiple(() =>
        {
            Assert.That(code.Ok, Is.True);
            Assert.That(
                code.Packs.Single().Hashed.Select(assembly => assembly.Path),
                Is.EqualTo(new[] { FileOf(Lockstep) }));
        });
    }

    // A pack that carries no code is in no part at all, which is what keeps every fingerprint a run without
    // code mods ever took exactly where it was.
    [Test]
    public void Of_APackCarryingNoCode_HasNoPartAtAll()
    {
        using var folder = TestFolder.Create();
        var plain = ContentPackAt(folder, "plain");

        using var packs = PackSet.Open([plain]);
        var code = LoadedCode.Of(packs);

        Assert.That(code.Packs, Is.Empty);
    }
}
