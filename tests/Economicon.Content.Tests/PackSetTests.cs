// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// The one call a game makes to load its content: the packs it was given, read and then ordered, with the
/// faults of whichever of those two steps found any. The base game's pack goes through it exactly as a mod's
/// does (design principle 3), so every test here hands over packs that have no game meaning.
/// </summary>
public class PackSetTests
{
    private const string Thing = "defs/thing.json";

    /// <summary>A file large enough to be weighed against a limit, and far too small for the ratio to be judged.</summary>
    private static readonly string Filler = new('x', 400);

    private static readonly string[] BaseThenTheMod = ["base", "alpha.mod"];

    private static readonly string[] EveryPacksFiles = ["base", "base", "mod", "mod"];

    private static readonly string[] OnlyBase = ["base"];

    private static readonly string[] OnlySame = ["same"];

    private static readonly string[] BravoThenAlpha = ["bravo", "alpha"];

    [Test]
    public void Open_AFolderPackAndAZipPack_GivesThemInLoadOrderWithTheReasonForEachPlace()
    {
        using var folder = TestFolder.Create();
        var basePack = FolderPackAt(folder, "base-folder", Manifest("base"));
        var mod = ZipPackAt(folder, "mod", Manifest("alpha.mod", dependencies: "base"));

        using var packs = PackSet.Open([mod, basePack]);

        Assert.Multiple(() =>
        {
            Assert.That(packs.Ok, Is.True, Faults(packs));
            Assert.That(packs.Packs.Select(each => each.Manifest.Id), Is.EqualTo(BaseThenTheMod));
            Assert.That(packs.Packs[0].Reason, Is.EqualTo(PackOrderReason.IdTieBreak));
            Assert.That(packs.Packs[1].Reason, Is.EqualTo(PackOrderReason.FollowsDependency));
            Assert.That(packs.Packs[1].Follows, Is.EqualTo("base"));
        });
    }

    [Test]
    public void Open_APackSet_GivesEveryPacksFilesThroughTheLookupInLoadOrder()
    {
        using var folder = TestFolder.Create();
        var basePack = FolderPackAt(folder, "base", Manifest("base"), (Thing, "{}"));
        var mod = FolderPackAt(folder, "mod", Manifest("mod", dependencies: "base"), (Thing, "{\"a\":1}"));

        using var packs = PackSet.Open([basePack, mod]);

        var found = packs.Lookup.Find(Thing);
        Assert.Multiple(() =>
        {
            Assert.That(packs.Lookup.Files.Select(file => file.Pack.Pack), Is.EqualTo(EveryPacksFiles));
            Assert.That(found.File!.Value.Pack.Pack, Is.EqualTo("mod"));
            Assert.That(found.Overrides, Is.EqualTo(OnlyBase));
        });
    }

    // A pack whose manifest cannot be read has no known ID, so a dependency on it would be reported as
    // missing: ordering runs only once reading found nothing (goal.md, *Precise errors, stage (a)*).
    // The packs themselves, not only their manifests: whatever loads more than defs out of a pack - a pack's
    // code above all - needs the open pack to read bytes from, in the order the set resolved.
    [Test]
    public void Open_APackSet_GivesThePacksItHoldsOpenInLoadOrder()
    {
        using var folder = TestFolder.Create();
        var basePack = FolderPackAt(folder, "base", Manifest("base"), (Thing, "{}"));
        var mod = FolderPackAt(folder, "mod", Manifest("alpha.mod", dependencies: "base"));

        using var packs = PackSet.Open([mod, basePack]);

        Assert.Multiple(() =>
        {
            Assert.That(packs.Ok, Is.True, Faults(packs));
            Assert.That(packs.Opened.Select(pack => pack.Pack), Is.EqualTo(BaseThenTheMod));
            Assert.That(packs.Opened[0].Read(Thing).Bytes.Length, Is.EqualTo(2));
        });
    }

    [Test]
    public void Open_APackSetWithAFault_HoldsNoPackOpen()
    {
        using var folder = TestFolder.Create();
        var broken = FolderPackAt(folder, "base", """{ "id": "base", """);

        using var packs = PackSet.Open([broken]);

        Assert.That(packs.Opened, Is.Empty);
    }

    [Test]
    public void Open_APackWhoseManifestCannotBeRead_ReportsThatFaultAloneAndNoMissingDependency()
    {
        using var folder = TestFolder.Create();
        var broken = FolderPackAt(folder, "base", """{ "id": "base", """);
        var mod = FolderPackAt(folder, "mod", Manifest("mod", dependencies: "base"));

        using var packs = PackSet.Open([broken, mod]);

        Assert.Multiple(() =>
        {
            Assert.That(packs.Errors.Select(fault => fault.Kind), Is.EqualTo(new[] { ContentErrorKind.UnclosedObject }));
            Assert.That(packs.Errors[0].Stage, Is.EqualTo(ContentStage.Reading));
            Assert.That(packs.Packs, Is.Empty);
            Assert.That(packs.Lookup.Files, Is.Empty);
        });
    }

    [Test]
    public void Open_TwoPacksClaimingOneId_ReportsTheDuplicateNamingBothManifests()
    {
        using var folder = TestFolder.Create();
        var one = FolderPackAt(folder, "one", Manifest("same"));
        var other = FolderPackAt(folder, "other", Manifest("same"));

        using var packs = PackSet.Open([one, other]);

        Assert.Multiple(() =>
        {
            Assert.That(packs.Errors.Select(fault => fault.Kind), Is.EqualTo(new[] { ContentErrorKind.DuplicatePackId }));
            Assert.That(packs.Errors[0].Also, Is.Not.Null);
            Assert.That(packs.Errors[0].Ids, Is.EqualTo(OnlySame));
        });
    }

    [Test]
    public void Open_NothingAtASource_ReportsThePackAsNotFoundNamingTheSource()
    {
        using var folder = TestFolder.Create();
        var missing = folder.PathOf("not-here");

        using var packs = PackSet.Open([missing]);

        Assert.Multiple(() =>
        {
            Assert.That(packs.Errors.Select(fault => fault.Kind), Is.EqualTo(new[] { ContentErrorKind.PackNotFound }));
            Assert.That(packs.Errors[0].Message, Does.Contain(missing));
            Assert.That(packs.Errors[0].Stage, Is.EqualTo(ContentStage.Reading));
        });
    }

    // A player renames a mod's folder; what the pack is called is what its manifest says it is.
    [Test]
    public void Open_APackInAFolderNamedSomethingElse_NamesEveryFileByTheIdItDeclares()
    {
        using var folder = TestFolder.Create();
        var renamed = FolderPackAt(folder, "downloaded-42", Manifest("alpha.mod"), (Thing, "{}"));

        using var packs = PackSet.Open([renamed]);

        Assert.Multiple(() =>
        {
            Assert.That(packs.Ok, Is.True, Faults(packs));
            Assert.That(packs.Packs[0].Manifest.Id, Is.EqualTo("alpha.mod"));
            Assert.That(packs.Lookup.Find(Thing).File!.Value.Pack.Pack, Is.EqualTo("alpha.mod"));
        });
    }

    // A load-order fault is about packs, which by then are known by the IDs they declare: that is what a
    // mod screen shows and what a tool reading the output matches on, not the folder a download landed in.
    [Test]
    public void Open_APackInAFolderNamedSomethingElse_NamesItsOrderingFaultsByTheIdItDeclares()
    {
        using var folder = TestFolder.Create();
        var renamed = FolderPackAt(folder, "downloaded-42", Manifest("alpha.mod", dependencies: "nobody"));

        using var packs = PackSet.Open([renamed]);

        Assert.Multiple(() =>
        {
            Assert.That(packs.Errors[0].Kind, Is.EqualTo(ContentErrorKind.MissingDependency));
            Assert.That(packs.Errors[0].Where.Pack, Is.EqualTo("alpha.mod"));
            Assert.That(packs.Errors[0].Where.Path, Is.EqualTo(PackManifest.FileName));
        });
    }

    // Two packs claiming one ID is the one fault that ID cannot name: it says which folders they were in.
    [Test]
    public void Open_TwoPacksClaimingOneId_NamesTheFoldersTheyWereFoundIn()
    {
        using var folder = TestFolder.Create();
        var one = FolderPackAt(folder, "downloaded-1", Manifest("same"));
        var other = FolderPackAt(folder, "downloaded-2", Manifest("same"));

        using var packs = PackSet.Open([one, other]);

        Assert.Multiple(() =>
        {
            Assert.That(packs.Errors[0].Where.Pack, Is.EqualTo("downloaded-1"));
            Assert.That(packs.Errors[0].Also!.Value.Pack, Is.EqualTo("downloaded-2"));
        });
    }

    [Test]
    public void Open_EveryKindOfReadingFaultOnePerPack_ReportsThemAllInOneRun()
    {
        using var folder = TestFolder.Create();
        var sources = ImmutableArray.Create(
            folder.PathOf("gone"),
            FolderPackAt(folder, "no-manifest", null, (Thing, "{}")),
            FolderPackAt(folder, "broken-json", """{ "id": "broken", """),
            FolderPackAt(folder, "bad-id", Manifest("Not An Id")),
            FolderPackAt(folder, "twin-one", Manifest("twin")),
            FolderPackAt(folder, "twin-other", Manifest("twin")));

        using var packs = PackSet.Open(sources);

        Assert.That(
            packs.Errors.Select(fault => fault.Kind).Order(),
            Is.EqualTo(new[]
            {
                ContentErrorKind.PackNotFound,
                ContentErrorKind.UnclosedObject,
                ContentErrorKind.ManifestMissing,
                ContentErrorKind.MalformedPackId,
                ContentErrorKind.DuplicatePackId,
            }.Order()));
    }

    [Test]
    public void Open_APackDependingOnOneThatIsNotThere_ReportsTheOrderingFaultAndGivesNoLoadOrder()
    {
        using var folder = TestFolder.Create();
        var mod = FolderPackAt(folder, "mod", Manifest("mod", dependencies: "base"));

        using var packs = PackSet.Open([mod]);

        Assert.Multiple(() =>
        {
            Assert.That(packs.Errors.Select(fault => fault.Kind), Is.EqualTo(new[] { ContentErrorKind.MissingDependency }));
            Assert.That(packs.Errors[0].Stage, Is.EqualTo(ContentStage.Ordering));
            Assert.That(packs.Packs, Is.Empty);
        });
    }

    [Test]
    public void Open_APlayerOrderThePacksChoose_LoadsThemInIt()
    {
        using var folder = TestFolder.Create();
        var one = FolderPackAt(folder, "one", Manifest("alpha"));
        var other = FolderPackAt(folder, "other", Manifest("bravo"));

        using var packs = PackSet.Open([one, other], playerOrder: ["bravo", "alpha"]);

        Assert.Multiple(() =>
        {
            Assert.That(packs.Ok, Is.True, Faults(packs));
            Assert.That(packs.Packs.Select(each => each.Manifest.Id), Is.EqualTo(BravoThenAlpha));
            Assert.That(packs.Packs[0].Reason, Is.EqualTo(PackOrderReason.PlayerOrder));
        });
    }

    [Test]
    public void Open_APlayerOrderBreakingADependency_ReportsIt()
    {
        using var folder = TestFolder.Create();
        var basePack = FolderPackAt(folder, "base", Manifest("base"));
        var mod = FolderPackAt(folder, "mod", Manifest("mod", dependencies: "base"));

        using var packs = PackSet.Open([basePack, mod], playerOrder: ["mod", "base"]);

        Assert.That(
            packs.Errors.Select(fault => fault.Kind),
            Is.EqualTo(new[] { ContentErrorKind.PlayerOrderBreaksDependency }));
    }

    // A player order that is not a rearrangement of the packs being loaded is the caller's own mistake.
    [Test]
    public void Open_APlayerOrderNamingAPackThatIsNotThere_IsRefused()
    {
        using var folder = TestFolder.Create();
        var one = FolderPackAt(folder, "one", Manifest("alpha"));
        var sources = ImmutableArray.Create(one);

        Assert.That(
            () => PackSet.Open(sources, playerOrder: ["alpha", "nobody"]),
            Throws.ArgumentException.With.Message.Contains("nobody"));
    }

    [Test]
    public void Open_AGameVersionAPackExcludes_ReportsIt()
    {
        using var folder = TestFolder.Create();
        var mod = FolderPackAt(folder, "mod", Manifest("mod", gameVersions: "[2.0.0,3.0.0)"));

        using var packs = PackSet.Open([mod], game: new PackVersion(1, 0, 0));

        Assert.Multiple(() =>
        {
            Assert.That(packs.Errors.Select(fault => fault.Kind), Is.EqualTo(new[] { ContentErrorKind.GameVersionMismatch }));
            Assert.That(packs.Errors[0].Where.Line, Is.EqualTo(4));
        });
    }

    [Test]
    public void Open_NoGameVersion_ChecksNoPacksGameVersions()
    {
        using var folder = TestFolder.Create();
        var mod = FolderPackAt(folder, "mod", Manifest("mod", gameVersions: "[2.0.0,3.0.0)"));

        using var packs = PackSet.Open([mod]);

        Assert.That(packs.Ok, Is.True, Faults(packs));
    }

    // The load order is a function of the packs alone, never of the order a game listed them in.
    [Test]
    public void Open_TheSamePacksInAnotherSourceOrder_GivesTheSameLoadOrder()
    {
        using var folder = TestFolder.Create();
        var one = FolderPackAt(folder, "one", Manifest("alpha", dependencies: "charlie"));
        var other = FolderPackAt(folder, "other", Manifest("bravo"));
        var third = FolderPackAt(folder, "third", Manifest("charlie", dependencies: "bravo"));

        using var asGiven = PackSet.Open([one, other, third]);
        using var reversed = PackSet.Open([third, other, one]);

        Assert.That(
            reversed.Packs.Select(each => each.Manifest.Id),
            Is.EqualTo(asGiven.Packs.Select(each => each.Manifest.Id)));
    }

    // The pack a game loads from is the pack reading opened: an archive is opened once and read once, so
    // the bytes its manifest unpacked to are its own and count towards its limit like every other file it
    // gives up. Catches the archive being opened a second time for the load, where the bytes read to order
    // the packs would go uncounted.
    [Test]
    public void Open_AZipPack_CountsItsManifestsBytesTowardsTheArchivesUnpackedLimit()
    {
        using var folder = TestFolder.Create();
        var archive = ZipPackAt(folder, "mod", Manifest("mod"), (Thing, Filler));
        var limits = new ContentLimits { MaxUnpackedBytes = Filler.Length };

        using var packs = PackSet.Open([archive], limits: limits);

        Assert.Multiple(() =>
        {
            Assert.That(packs.Ok, Is.True, Faults(packs));
            Assert.That(
                packs.Lookup.Find(Thing).File!.Value.Read().Error?.Kind,
                Is.EqualTo(ContentErrorKind.ArchiveTooLarge));
        });
    }

    // Every pack read stays open until the set is disposed, and a set with a fault is never handed over:
    // whatever reading opened is closed before the faults go back, or an archive would stay locked for the
    // rest of the run with nothing left holding it.
    [Test]
    public void Open_AZipPackInASetThatCannotBeRead_ClosesTheArchiveItOpened()
    {
        using var folder = TestFolder.Create();
        var archive = ZipPackAt(folder, "mod", Manifest("mod"));
        var broken = FolderPackAt(folder, "broken", """{ "id": "broken", """);

        using var packs = PackSet.Open([archive, broken]);

        Assert.Multiple(() =>
        {
            Assert.That(packs.Ok, Is.False);
            Assert.That(() => File.Delete(archive), Throws.Nothing);
        });
    }

    [Test]
    public void Open_AZipPackInASetThatCannotBeOrdered_ClosesTheArchiveItOpened()
    {
        using var folder = TestFolder.Create();
        var archive = ZipPackAt(folder, "mod", Manifest("mod", dependencies: "nobody"));

        using var packs = PackSet.Open([archive]);

        Assert.Multiple(() =>
        {
            Assert.That(packs.Ok, Is.False);
            Assert.That(() => File.Delete(archive), Throws.Nothing);
        });
    }

    // A refused player order leaves no pack set behind to dispose, so the call itself has to close what it
    // opened before it throws.
    [Test]
    public void Open_APlayerOrderThatIsRefused_ClosesTheArchiveItOpened()
    {
        using var folder = TestFolder.Create();
        var archive = ZipPackAt(folder, "mod", Manifest("mod"));
        var sources = ImmutableArray.Create(archive);

        Assert.Multiple(() =>
        {
            Assert.That(
                () => PackSet.Open(sources, playerOrder: ["nobody"]),
                Throws.ArgumentException.With.Message.Contains("nobody"));
            Assert.That(() => File.Delete(archive), Throws.Nothing);
        });
    }

    [TestCase(ContentStage.Reading)]
    [TestCase(ContentStage.Ordering)]
    public void Open_WatchThrows_ClosesTheArchive(ContentStage stop)
    {
        using var folder = TestFolder.Create();
        var archive = ZipPackAt(folder, "mod", Manifest("mod"));

        void Watch(ContentStage stage)
        {
            if (stage == stop)
            {
                throw new InvalidOperationException();
            }
        }

        Assert.That(() => PackSet.OpenWatched([archive], watch: Watch), Throws.InvalidOperationException);
        Assert.That(() => File.Delete(archive), Throws.Nothing);
    }

    // The same for the other mistake a caller can make: a source that is null is refused before a pack is
    // opened, so the refusal cannot leave a pack of the set open with nothing holding it.
    [Test]
    public void Open_ASourceThatIsNull_IsRefusedWithNoArchiveLeftOpen()
    {
        using var folder = TestFolder.Create();
        var archive = ZipPackAt(folder, "mod", Manifest("mod"));
        var sources = ImmutableArray.Create<string>(archive, null!);

        Assert.Multiple(() =>
        {
            Assert.That(() => PackSet.Open(sources), Throws.ArgumentNullException);
            Assert.That(() => File.Delete(archive), Throws.Nothing);
        });
    }

    [Test]
    public void Dispose_APackSetOfZipPacks_LetsTheArchivesBeDeleted()
    {
        using var folder = TestFolder.Create();
        var archive = ZipPackAt(folder, "mod", Manifest("mod"));

        var packs = PackSet.Open([archive]);
        packs.Dispose();

        Assert.That(() => File.Delete(archive), Throws.Nothing);
    }

    private static string Manifest(string id, string? dependencies = null, string gameVersions = "(,)") =>
        $$"""
        {
          "id": "{{id}}",
          "version": "1.0.0",
          "gameVersions": "{{gameVersions}}",
          "dependencies": [{{(dependencies is null ? string.Empty : $"\"{dependencies}\"")}}]
        }
        """;

    /// <summary>A folder pack whose folder name is <paramref name="name"/>, holding no manifest when none is given.</summary>
    private static string FolderPackAt(
        TestFolder folder, string name, string? manifest, params (string Path, string Text)[] files)
    {
        if (manifest is not null)
        {
            folder.Write($"{name}/{PackManifest.FileName}", manifest);
        }

        foreach (var file in files)
        {
            folder.Write($"{name}/{file.Path}", file.Text);
        }

        return folder.PathOf(name);
    }

    private static string ZipPackAt(
        TestFolder folder, string name, string manifest, params (string Path, string Text)[] files)
    {
        (string Path, string Text)[] entries = [(PackManifest.FileName, manifest), .. files];
        folder.WriteBytes($"{name}.zip", TestZip.OfText(entries));
        return folder.PathOf($"{name}.zip");
    }

    private static string Faults(PackSet packs) => string.Join("; ", packs.Errors.Select(fault => fault.ToString()));
}
