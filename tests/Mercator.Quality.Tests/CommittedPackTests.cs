// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Content;
using NUnit.Framework;

namespace Mercator.Quality.Tests;

/// <summary>
/// Every pack committed in this repo, read through the engine's own manifest reader and loaded through the
/// one public loading call. Refusing a range no version could match tightens a field every pack already
/// writes, and a dependency may now carry a range, so the packs on disk are the evidence that neither
/// breaks any of them: they load in the order, with the reason for each place, that they loaded in before a
/// dependency could name versions. The manifests are found by scanning rather than listed here, so a pack
/// committed later is read the day it is written.
/// </summary>
public class CommittedPackTests
{
    /// <summary>
    /// The one pack committed with a fault in it on purpose: a mod asking for versions of the base test
    /// pack that the base test pack is not at. It is left out of the load order below and loaded with the
    /// rest in the test under it, which is where that fault is the expected answer.
    /// </summary>
    private const string TheFolderOfThePackCommittedToFault = "testpack-mod-with-a-range-that-misses";

    private const string TheIdOfThePackCommittedToFault = "testpack.asks-for-a-later-base";

    /// <summary>
    /// Where each committed pack that means to load sits in the load order, and the reason it sits there:
    /// the order `main` gives for the packs it has, with the two packs this repo gained when a dependency
    /// could first name versions in their places (work/m3-pack-dependency-versions/progress.md, T6), the
    /// pair that showed a data mod changing input bindings (work/m4-platform-input/progress.md, T8), and the
    /// two it gained when a font could be read from a pack (work/m4-text/progress.md, T8). The font pair
    /// sorts between the bindings pair, so testpack.rebind no longer sits right after the pack it depends on
    /// and the loader gives its place as an ID tie-break rather than as following that dependency. idlegame.many
    /// lost its place the same way to idlegame.added-upgrade, which sorts ahead of it and depends on idle
    /// too (work/m7-idle-rules/progress.md, T4), and lost it again to the pack that mods the idle game,
    /// which sorts ahead of both and depends on idle as well (work/m7-idle-rules/progress.md, T6), and the pack
    /// of neutral themes that came with styles as pack content (work/m5-themes-text/progress.md, T1), with
    /// the data mod that restyles and rewords it following it (work/m5-themes-text/progress.md, T9).
    /// The engine's own navigation pack sorts ahead of every other committed pack but the engine's own audio
    /// pack, which opens the order from the day the engine shipped volume buses as data
    /// (work/engine-audio/progress.md, T3), and the mod that rebinds the navigation keys sits where its ID
    /// puts it rather than after it (work/m5-keyboard-text-entry/progress.md, T3).
    /// The looks the presentation bench switches between (mercator.switch-load) sort between those two,
    /// behind the development tools' own pack.
    /// The five that showed a data mod changing a screen came
    /// in as a pack of screens and four mods of it, two of them mods of the mod: each of the two whose ID
    /// puts it right after the pack it depends on follows that dependency, and the other two sit where their
    /// IDs put them (work/m5-layout-files/progress.md, T6). A pack
    /// committed later belongs in this list, unless it is a sample data mod
    /// (<see cref="TheOrderWithTheSamplesDataMods"/>) or a pack a build lays out
    /// (<see cref="IsNotLaidOutByABuild"/>).
    /// </summary>
    private static readonly string[] TheOrderTheCommittedPacksLoadIn =
    [
        "idle IdTieBreak -",
        "idlegame.added-upgrade IdTieBreak -",
        "idlegame.crowd IdTieBreak -",
        "idlegame.doubled-input IdTieBreak -",
        "idlegame.doubled-late-input IdTieBreak -",
        "idlegame.free-restart IdTieBreak -",

        // The pack that gives a good, a kind of workshop and an upgrade a name longer than one cell of a
        // table holds, so a test can show the column cuts it (work/idle-game-polish/progress.md, T3). Its ID
        // sorts between the two around it and it depends on idle like them.
        "idlegame.long-names IdTieBreak -",
        "idlegame.many IdTieBreak -",
        "idlegame.odd-market IdTieBreak -",
        "idlegame.odd-workshops IdTieBreak -",

        // The pack of the mod that binds a key to an action of its own and words that action itself, so a
        // test can show the settings screen reading the mod's wording (work/idle-game-polish/progress.md,
        // T6). Its ID sorts between the two around it and it depends on idle like them.
        "idlegame.own-key IdTieBreak -",
        "idlegame.quick IdTieBreak -",
        "mercator.audio IdTieBreak -",

        // The engine's own in-game tools, whose ID sorts behind the audio pack and ahead of the rest of the engine's
        // (work/m5-devtools-console/progress.md, T5).
        "mercator.devtools IdTieBreak -",

        // The engine's own moment reports, whose ID sorts between the tools' pack and the rest
        // (work/report-hotkey/progress.md, T4).
        "mercator.moments IdTieBreak -",
        "mercator.switch-load IdTieBreak -",
        "mercator.ui IdTieBreak -",
        "sample IdTieBreak -",

        // The sample screen's own base pack, which holds that screen as layout data and the def types its
        // simulation side brings (work/m5-sample-screen/progress.md, T1).
        "samplescreen IdTieBreak -",

        // The pack of the mod that adds a panel of its own to the development tools, built of a widget kind
        // that mod registered (work/m5-inspector-profiler/progress.md, T9). Its ID sorts ahead of every
        // testpack, and it depends on the tools' own pack.
        "testmod.devtools IdTieBreak -",

        // The pack of the mod that carries code of its own, whose layout file names a widget kind that mod
        // registered (work/m5-layout-files/progress.md, T7). Its ID sorts ahead of every testpack.
        "testmod.floor IdTieBreak -",
        "testpack.base IdTieBreak -",
        "testpack.a-mod FollowsDependency testpack.base",
        "testpack.asks-for-any-version IdTieBreak -",
        "testpack.asks-for-versions IdTieBreak -",
        "testpack.bindings IdTieBreak -",

        // The mod that moves the development tools onto another key, which depends on the tools' pack and
        // so would follow it, except that packs of other IDs sort between the two
        // (work/m5-devtools-console/progress.md, T6).
        "testpack.devtools-rebind IdTieBreak -",

        // The data mod that restyles the tools and the two whose restyle the content tool refuses, which
        // depend on the tools' pack the same way and so sit where their IDs put them
        // (work/m5-devtools-console/progress.md, T8).
        "testpack.devtools-restyle IdTieBreak -",
        "testpack.devtools-unknown-kind IdTieBreak -",
        "testpack.devtools-unknown-style IdTieBreak -",
        "testpack.floor IdTieBreak -",
        "testpack.floor-broken FollowsDependency testpack.floor",
        "testpack.floor-mod IdTieBreak -",
        "testpack.floor-clash FollowsDependency testpack.floor-mod",
        "testpack.floor-later IdTieBreak -",
        "testpack.fonts-base IdTieBreak -",
        "testpack.fonts-mod FollowsDependency testpack.fonts-base",

        // The mod that moves the key a moment report is collected on, which depends on the engine's own
        // report pack but does not follow it: that pack sorts far ahead of this one
        // (work/report-hotkey/progress.md, T8).
        "testpack.momentkey IdTieBreak -",

        "testpack.rebind IdTieBreak -",
        "testpack.sky-and-rock IdTieBreak -",
        "testpack.themes IdTieBreak -",
        "testpack.themes-mod FollowsDependency testpack.themes",
        "testpack.ui-rebind IdTieBreak -",
        "testpack.z-mod IdTieBreak -",

        // The one committed pack that carries code, which this sweep reads like any other: the loader places
        // it by its ID and opens it, and what its assembly hashes to is CommittedCodePackTests.
        "testrebuilt IdTieBreak -",
    ];

    [Test]
    public void Manifests_AreOnDiskWhereTheReadBelowLooksForThem()
    {
        // Without this the read could pass by finding nothing to read: a moved samples or packs folder would
        // leave it reading an empty list of manifests.
        Assert.That(Manifests(), Is.Not.Empty);
    }

    [Test]
    public void Read_EveryPackCommittedInTheRepo_HasNoFault()
    {
        var faults = new List<string>();
        foreach (var manifest in Manifests())
        {
            // The folder stands in for the pack's name, so a fault points at the manifest's place in the repo
            // rather than at an ID the manifest may be the thing that got wrong.
            var read = PackManifest.Read(RepoPathOf(Path.GetDirectoryName(manifest)!), File.ReadAllBytes(manifest));
            if (read.Error is { } fault)
            {
                faults.Add(fault.ToString());
            }
        }

        Assert.That(faults, Is.Empty);
    }

    [Test]
    public void Open_EveryCommittedPackThatMeansToLoad_LoadsInTheOrderAndForTheReasonsItAlwaysHas()
    {
        using var packs = PackSet.Open([.. PackFolders().Where(IsNotThePackCommittedToFault)]);

        Assert.Multiple(() =>
        {
            Assert.That(packs.Ok, Is.True, Faults(packs));
            Assert.That(Places(packs), Is.EqualTo(TheOrderWithTheSamplesDataMods()));
        });
    }

    [Test]
    public void Open_EveryCommittedPackIncludingTheOneCommittedToFault_FaultsOnThatPackAndNoOther()
    {
        using var packs = PackSet.Open([.. PackFolders()]);

        var fault = packs.Errors.Single();
        Assert.Multiple(() =>
        {
            Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.DependencyVersionMismatch));
            Assert.That(fault.Where.Pack, Is.EqualTo(TheIdOfThePackCommittedToFault));

            // A pack set with an ordering fault has no load order, so none of the packs beside it loads.
            Assert.That(packs.Packs, Is.Empty);
        });
    }

    /// <summary>
    /// The order above with the sample packs that are files alone, each where its ID puts it unless a pack it
    /// depends on loads later than that, which holds it back to just after that pack. They are found on disk
    /// rather than named here, because no test but its own may name one
    /// (<see cref="SamplePackNamesTests"/>). A pack follows a pack it depends on only when that pack is the
    /// one loaded right before it; where it is not, nothing holds the pack back and its ID decides its place.
    /// </summary>
    private static string[] TheOrderWithTheSamplesDataMods()
    {
        var order = TheOrderTheCommittedPacksLoadIn.ToList();
        var packs = TheSamplesDataPacks();
        foreach (var pack in packs)
        {
            Place(order, pack, packs);
        }

        return [.. order];
    }

    // Puts one data pack where it loads, after putting there any data pack it depends on: a pack is held
    // back to just behind the packs it changes, so a mod whose ID sorts ahead of the pack it depends on
    // still loads behind it.
    private static void Place(List<string> order, PackManifest pack, PackManifest[] packs)
    {
        if (At(order, pack.Id) >= 0)
        {
            return;
        }

        foreach (var dependency in pack.Dependencies)
        {
            if (Array.Find(packs, other => string.Equals(other.Id, dependency.Id, StringComparison.Ordinal))
                is { } earlier)
            {
                Place(order, earlier, packs);
            }
        }

        var place = order.FindIndex(other => string.CompareOrdinal(IdIn(other), pack.Id) > 0);
        foreach (var dependency in pack.Dependencies)
        {
            place = At(order, dependency.Id) >= place ? At(order, dependency.Id) + 1 : place;
        }

        var before = IdIn(order[place - 1]);
        order.Insert(
            place,
            pack.Dependencies.Any(dependency => string.Equals(dependency.Id, before, StringComparison.Ordinal))
                ? $"{pack.Id} FollowsDependency {before}"
                : $"{pack.Id} IdTieBreak -");
    }

    private static int At(List<string> order, string id) =>
        order.FindIndex(other => string.Equals(IdIn(other), id, StringComparison.Ordinal));

    private static string IdIn(string place) => place[..place.IndexOf(' ', StringComparison.Ordinal)];

    /// <summary>
    /// Every sample pack that is files alone, in the order their IDs put them in: a sample folder with no
    /// project in it, which is what a data mod is (the same rule <see cref="SamplePackNamesTests"/> finds
    /// them by).
    /// </summary>
    private static PackManifest[] TheSamplesDataPacks() =>
    [
        .. PackFolders()
            .Where(static folder => RepoPathOf(folder).StartsWith("samples/", StringComparison.Ordinal)
                && !Directory.EnumerateFiles(Path.GetDirectoryName(folder)!, "*.csproj").Any())
            .Select(static folder => ManifestIn(folder))
            .OrderBy(static manifest => manifest.Id, StringComparer.Ordinal),
    ];

    /// <summary>
    /// Each committed pack that is a pack where it is committed, as the loading call takes it: the folder its
    /// manifest sits in. A pack that depends on one a build lays out is left out with it: the mod it needs is
    /// not among the folders this sweep can hand the loader, so loading it here would say only that its
    /// dependency is missing. The pack that mods the sample mod loads over it in SampleCodeModRunTests, where
    /// that mod has been built.
    /// </summary>
    private static string[] PackFolders()
    {
        var laidOut = ThePackFoldersABuildLaysOut()
            .Select(folder => ManifestIn(folder).Id)
            .ToHashSet(StringComparer.Ordinal);

        return
        [
            .. Manifests()
                .Select(manifest => Path.GetDirectoryName(manifest)!)
                .Where(folder => IsNotLaidOutByABuild(folder)
                    && !ManifestIn(folder).Dependencies.Any(dependency => laidOut.Contains(dependency.Id))),
        ];
    }

    private static PackManifest ManifestIn(string folder) =>
        PackManifest
            .Read(RepoPathOf(folder), File.ReadAllBytes(Path.Combine(folder, PackManifest.FileName)))
            .Manifest!;

    /// <summary>
    /// Whether the folder is a pack as it stands. A mod whose code is built from a project beside its pack
    /// folder has no loadable pack committed at all: the mod kit mirrors that folder into the build output
    /// and adds the assemblies under code/, so what is committed names an assembly it does not hold until a
    /// build has run. The pack those files make is read where the build writes it, by the fixture that
    /// builds the mod (<c>IdleGameCodeModBuildTests</c>); its manifest is still read here, by the test above.
    /// </summary>
    private static bool IsNotLaidOutByABuild(string pack) =>
        Directory.GetParent(pack) is not { } beside
        || !Directory
            .EnumerateFiles(beside.FullName, "*.csproj")
            .Any(static project => File.ReadAllText(project).Contains(TheModKit, StringComparison.Ordinal));

    /// <summary>The package a project installs to have its pack laid out for it.</summary>
    private const string TheModKit = "Mercator.ModSdk";

    /// <summary>
    /// What reading the manifest of a pack a build lays out, from the committed folder itself, has to say:
    /// the pack names a file under code/ that it does not hold. The path after it is the mod's own and is
    /// not written here, because no test but a sample pack's own may name it
    /// (<see cref="SamplePackNamesTests"/>).
    /// </summary>
    private const string TheFaultOfAFolderABuildLaysOut = "file-not-in-pack code/";

    // The bug this catches: the sweeps over committed packs leave a pack out because a build lays it out,
    // and nothing says so once no pack is laid out by a build any more - an assembly committed beside the
    // pack's files, or a manifest that stopped naming one, would turn those sweeps into sweeps of every
    // committed pack while they still read as skipping one. One folder of a mod carries the pack the build
    // lays out and another may carry a pack of files alone beside it, so this asks that one of them names
    // the assembly rather than that every one does; the message lists what each read as.
    [Test]
    public void ReadFromItsOwnFolder_EveryCommittedPackABuildLaysOut_NamesAnAssemblyUnderCodeItHasNot()
    {
        var read = ThePackFoldersABuildLaysOut()
            .Select(static folder => $"{RepoPathOf(folder)}: {WhatTheReaderMakesOfItsFolder(folder)}")
            .ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(read, Is.Not.Empty, "no committed pack is laid out by a build any more");
            Assert.That(
                read,
                Has.Some.Contains($": {TheFaultOfAFolderABuildLaysOut}"),
                string.Join("; ", read));
        });
    }

    /// <summary>Each committed pack folder whose pack a build lays out, which <see cref="PackFolders"/> leaves out.</summary>
    private static string[] ThePackFoldersABuildLaysOut() =>
    [
        .. Manifests()
            .Select(static manifest => Path.GetDirectoryName(manifest)!)
            .Where(static pack => !IsNotLaidOutByABuild(pack)),
    ];

    /// <summary>
    /// What the engine's own reader makes of one committed pack folder: the kind of the fault reading its
    /// manifest out of the folder reports and the files that fault names, or that it read clean.
    /// </summary>
    private static string WhatTheReaderMakesOfItsFolder(string folder)
    {
        var opened = FolderPack.Open(RepoPathOf(folder), folder);
        if (opened.Pack is not { } pack)
        {
            return ContentError.NameOf(opened.Error!.Kind);
        }

        using (pack)
        {
            var read = PackManifest.ReadFrom(pack);
            return read.Error is { } fault
                ? $"{ContentError.NameOf(fault.Kind)} {string.Join(",", fault.Ids)}"
                : "read clean";
        }
    }

    private static bool IsNotThePackCommittedToFault(string folder) =>
        !string.Equals(Path.GetFileName(folder), TheFolderOfThePackCommittedToFault, StringComparison.Ordinal);

    /// <summary>
    /// Each pack in load order as its ID, why it sits there and the pack it follows, which is written as a
    /// dash for a pack that follows none.
    /// </summary>
    private static string[] Places(PackSet packs) =>
    [
        .. packs.Packs.Select(pack =>
            $"{pack.Manifest.Id} {pack.Reason} {(pack.Follows.Length > 0 ? pack.Follows : "-")}"),
    ];

    private static string Faults(PackSet packs) => string.Join("; ", packs.Errors.Select(fault => fault.ToString()));

    private static string[] Manifests() =>
    [
        .. Directory
            .EnumerateFiles(Worktree.Root, PackManifest.FileName, SearchOption.AllDirectories)
            .Where(static path => !IsNotCommitted(path))
            .Select(RepoPathOf)
            .Order(StringComparer.Ordinal)
            .Select(path => Path.Combine(Worktree.Root, path)),
    ];

    // What is on disk but not committed: build output, and the scratch folder a test or a command built a
    // pack in. A pack under tmp/ is nobody's committed pack, and one carrying an ID a committed pack also
    // carries would read here as two packs of one name.
    private static bool IsNotCommitted(string path) =>
        RepoPathOf(path).Contains("/bin/", StringComparison.Ordinal)
        || RepoPathOf(path).Contains("/obj/", StringComparison.Ordinal)
        || RepoPathOf(path).StartsWith("tmp/", StringComparison.Ordinal);

    private static string RepoPathOf(string path) =>
        Path.GetRelativePath(Worktree.Root, path).Replace(Path.DirectorySeparatorChar, '/');
}
