// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using NUnit.Framework;

namespace IdleGame.Run.Tests;

/// <summary>
/// The game as a player who installed mods beside its program has it: what the load order becomes, and what
/// becomes of a mod the load will not take (work/m7-release-build/goal.md, <i>Mods work in it</i>). None of
/// these opens a window or asks for a device: the packs are read before either
/// (<see cref="IdleGameRun.OpenThePacksAndTheModsInstalled"/>).
/// </summary>
public class ModsBesideTheGameTests
{
    /// <summary>
    /// The packs the game itself plays out of, in the order they load in: every pack after the one it
    /// depends on, ties broken by pack ID, which is the engine's order and not the order they are named in
    /// (<see cref="PackOrder"/>).
    /// </summary>
    private static readonly string[] TheGamesOwnPacks =
        ["economicon.ui", "idle", "idle.keys", "idle.look", "idle.screens"];

    /// <summary>
    /// The two mods of the four installed in
    /// <see cref="OpenThePacksAndTheModsInstalled_WithSomeModsTheLoadWillNotHave_DropsExactlyTheModsItBlames"/>
    /// that the load will not have: one asks for a mod at a version it is not at, the other for a mod
    /// nobody installed.
    /// </summary>
    private static readonly string[] TheModsTheLoadWillNotHave = ["asker", "orphan"];

    /// <summary>The two mods that depend on each other, which neither the load nor a reader can order.</summary>
    private static readonly string[] TheModsOfTheCircle = ["circle.one", "circle.two"];

    private string _folder = null!;

    [SetUp]
    public void MakeAModsFolder()
    {
        _folder = Path.Combine(Path.GetTempPath(), $"economicon-idle-mods-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(_folder, InstalledMods.FolderName));
    }

    [TearDown]
    public void RemoveTheModsFolder() => Directory.Delete(_folder, recursive: true);

    /// <summary>
    /// A build nobody has installed a mod into plays exactly the game it shipped as: the same five packs in
    /// the same order, and nothing refused. The bug this catches is a mods folder that changes the load of a
    /// game that has no mods.
    /// </summary>
    [Test]
    public void OpenThePacksAndTheModsInstalled_WithNoModsInstalled_OpensTheGamesOwnPacksAndNoOther()
    {
        var (packs, refused) = IdleGameRun.OpenThePacksAndTheModsInstalled(
            IdleGameRun.BesideTheProgram, [], InstalledMods.Beside(_folder));

        using (packs)
        {
            Assert.Multiple(() =>
            {
                Assert.That(packs.Packs.Select(pack => pack.Manifest.Id), Is.EqualTo(TheGamesOwnPacks));
                Assert.That(refused, Is.Empty);
            });
        }
    }

    /// <summary>
    /// A mod of files alone, installed in the folder beside the program: it is in the load, after the pack
    /// it declares it depends on. The bug this catches is a mods folder the game never reads, which is what
    /// a player would see as a mod that does nothing.
    /// </summary>
    [Test]
    public void OpenThePacksAndTheModsInstalled_WithADataModInstalled_LoadsItAfterWhatItDependsOn()
    {
        InstallAMod("ASalvageMod", "salvage", dependencies: """["idle"]""");

        var (packs, refused) = IdleGameRun.OpenThePacksAndTheModsInstalled(
            IdleGameRun.BesideTheProgram, [], InstalledMods.Beside(_folder));

        using (packs)
        {
            var loaded = packs.Packs.Select(pack => pack.Manifest.Id).ToList();
            Assert.Multiple(() =>
            {
                Assert.That(loaded, Does.Contain("salvage"));
                Assert.That(loaded.IndexOf("salvage"), Is.GreaterThan(loaded.IndexOf("idle")));
                Assert.That(loaded.Where(TheGamesOwnPacks.Contains), Is.EqualTo(TheGamesOwnPacks));
                Assert.That(refused, Is.Empty);
            });
        }
    }

    /// <summary>
    /// A mod carrying code loads the same way, as the pack it is: the manifest says it carries code and
    /// names the assembly its build laid out, and the load takes it beside the game's own packs. Here the
    /// pack alone is read, which is what decides whether a mod is in the load at all; the code it carries is
    /// loaded by the content load after it (samples/IdleGameCodeMod/README.md).
    /// </summary>
    [Test]
    public void OpenThePacksAndTheModsInstalled_WithAModCarryingCodeInstalled_LoadsItToo()
    {
        var mod = WhereTheManifestGoes("ACodeMod");
        File.WriteAllText(
            mod,
            """
            {
              "id": "salvage.code",
              "version": "1.0.0",
              "gameVersions": "(,)",
              "dependencies": ["idle"],
              "carriesCode": true,
              "assemblies": [{ "path": "code/Salvage.dll", "runs": "simulation" }]
            }
            """);
        File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(mod)!, "code", "Salvage.dll"), []);

        var (packs, refused) = IdleGameRun.OpenThePacksAndTheModsInstalled(
            IdleGameRun.BesideTheProgram, [], InstalledMods.Beside(_folder));

        using (packs)
        {
            Assert.Multiple(() =>
            {
                Assert.That(packs.Packs.Select(pack => pack.Manifest.Id), Does.Contain("salvage.code"));
                Assert.That(refused, Is.Empty);
            });
        }
    }

    /// <summary>
    /// A mod that needs another mod the player has not got: the load refuses it, so the game is opened again
    /// without it and plays on, naming the mod it left out. The bug this catches is a game that will not
    /// start at all because of one mod - on a player's machine, a game that does nothing when it is
    /// double-clicked.
    /// </summary>
    [Test]
    public void OpenThePacksAndTheModsInstalled_WithAModNeedingOneThePlayerHasNot_LeavesItOutAndNamesIt()
    {
        InstallAMod("ASalvageMod", "salvage", dependencies: """["idle", "nothing.installed"]""");

        var (packs, refused) = IdleGameRun.OpenThePacksAndTheModsInstalled(
            IdleGameRun.BesideTheProgram, [], InstalledMods.Beside(_folder));

        using (packs)
        {
            Assert.Multiple(() =>
            {
                Assert.That(packs.Packs.Select(pack => pack.Manifest.Id), Is.EqualTo(TheGamesOwnPacks));
                Assert.That(refused.Select(fault => fault.Kind), Is.EqualTo(new[] { ContentErrorKind.MissingDependency }));
                Assert.That(refused[0].Message, Does.Contain("nothing.installed"));
            });
        }
    }

    /// <summary>
    /// A mod claiming a pack ID the game itself uses, which is what installing a renamed copy of the game's
    /// own content looks like: the mod is left out and the game plays its own.
    /// </summary>
    [Test]
    public void OpenThePacksAndTheModsInstalled_WithAModClaimingAPackIdOfTheGames_LeavesItOutAndNamesIt()
    {
        InstallAMod("ASalvageMod", "idle", dependencies: "[]");

        var (packs, refused) = IdleGameRun.OpenThePacksAndTheModsInstalled(
            IdleGameRun.BesideTheProgram, [], InstalledMods.Beside(_folder));

        using (packs)
        {
            Assert.Multiple(() =>
            {
                Assert.That(packs.Packs.Select(pack => pack.Manifest.Id), Is.EqualTo(TheGamesOwnPacks));
                Assert.That(
                    refused.Select(fault => fault.Kind),
                    Is.EqualTo(new[] { ContentErrorKind.DuplicatePackId }));
            });
        }
    }

    /// <summary>
    /// The game's own content broken is not a mod's fault and is nobody's to play without: the run fails
    /// naming where the packs were looked for, exactly as it does with no mods folder at all.
    /// </summary>
    [Test]
    public void OpenThePacksAndTheModsInstalled_WithTheGamesOwnContentMissing_RefusesTheRun()
    {
        InstallAMod("ASalvageMod", "salvage", dependencies: "[]");

        var refused = Assert.Throws<InvalidOperationException>(() =>
            IdleGameRun.OpenThePacksAndTheModsInstalled(
                Path.Combine(_folder, "no-content-here"), [], InstalledMods.Beside(_folder)));

        Assert.That(refused!.Message, Does.Contain("no-content-here"));
    }

    /// <summary>
    /// A mod asking for a second mod at a version the second is not at: the one that asked is left out, and
    /// the one it asked for - a mod of this game that loads perfectly well - plays on. The bug this catches
    /// is a blame that reads both pack IDs a dependency fault names, which took the mod that was asked for
    /// out of the load as well and left it in neither the load nor the refusals: content a player installed,
    /// gone, with nothing an agent can read saying so.
    /// </summary>
    [Test]
    public void OpenThePacksAndTheModsInstalled_WithAModAskingForAnotherAtAVersionItIsNotAt_KeepsTheOneAskedFor()
    {
        InstallAMod("AnAskerMod", "asker", dependencies: """["idle", { "id": "innocent", "versions": "[2.0.0,)" }]""");
        InstallAMod("AnInnocentMod", "innocent", dependencies: """["idle"]""");

        var (packs, refused) = IdleGameRun.OpenThePacksAndTheModsInstalled(
            IdleGameRun.BesideTheProgram, [], InstalledMods.Beside(_folder));

        using (packs)
        {
            var loaded = packs.Packs.Select(pack => pack.Manifest.Id).ToList();
            Assert.Multiple(() =>
            {
                Assert.That(loaded, Does.Contain("innocent"));
                Assert.That(loaded, Does.Not.Contain("asker"));
                Assert.That(
                    refused.Select(fault => fault.Kind),
                    Is.EqualTo(new[] { ContentErrorKind.DependencyVersionMismatch }));
                Assert.That(refused[0].Where.Pack, Is.EqualTo("asker"));
            });
        }
    }

    /// <summary>
    /// Four mods installed, two of which the load will not have: every mod the run drops is blamed by a
    /// refusal written in its own manifest, and every mod it does not drop is in the load. The bug this
    /// catches is a load and a list of refusals that disagree about a mod the player installed - a mod in
    /// neither, which an agent reading the report cannot tell from one that was never installed.
    /// </summary>
    [Test]
    public void OpenThePacksAndTheModsInstalled_WithSomeModsTheLoadWillNotHave_DropsExactlyTheModsItBlames()
    {
        InstallAMod("ASalvageMod", "salvage", dependencies: """["idle"]""");
        InstallAMod("AnAskerMod", "asker", dependencies: """["idle", { "id": "innocent", "versions": "[2.0.0,)" }]""");
        InstallAMod("AnInnocentMod", "innocent", dependencies: """["idle"]""");
        InstallAMod("AnOrphanMod", "orphan", dependencies: """["idle", "nothing.installed"]""");
        var installed = InstalledMods.Beside(_folder);

        var (packs, refused) = IdleGameRun.OpenThePacksAndTheModsInstalled(
            IdleGameRun.BesideTheProgram, [], installed);

        using (packs)
        {
            var loaded = packs.Packs.Select(pack => pack.Manifest.Id).ToList();
            var dropped = installed.Packs
                .Select(pack => pack.Id)
                .Where(id => !loaded.Contains(id, StringComparer.Ordinal))
                .ToList();
            Assert.Multiple(() =>
            {
                Assert.That(dropped, Is.EquivalentTo(TheModsTheLoadWillNotHave));
                Assert.That(refused.Select(fault => fault.Where.Pack), Is.EquivalentTo(dropped));
            });
        }
    }

    /// <summary>
    /// Two mods that depend on each other: neither can load first, so both are left out and the one fault
    /// about the circle names them both. A fault about several packs at once is not one pack's dependency
    /// entry gone wrong, so its blame stays on every pack it names - which is what has to keep working
    /// while a dependency fault blames only the pack that declares the entry.
    /// </summary>
    [Test]
    public void OpenThePacksAndTheModsInstalled_WithTwoModsDependingOnEachOther_LeavesBothOutAndNamesBoth()
    {
        InstallAMod("AFirstMod", "circle.one", dependencies: """["idle", "circle.two"]""");
        InstallAMod("ASecondMod", "circle.two", dependencies: """["idle", "circle.one"]""");

        var (packs, refused) = IdleGameRun.OpenThePacksAndTheModsInstalled(
            IdleGameRun.BesideTheProgram, [], InstalledMods.Beside(_folder));

        using (packs)
        {
            Assert.Multiple(() =>
            {
                Assert.That(packs.Packs.Select(pack => pack.Manifest.Id), Is.EqualTo(TheGamesOwnPacks));
                Assert.That(
                    refused.Select(fault => fault.Kind),
                    Is.EqualTo(new[] { ContentErrorKind.DependencyCycle }));
                Assert.That(refused[0].Ids, Is.EquivalentTo(TheModsOfTheCircle));
            });
        }
    }

    // A mod of files alone, as a player installs one: a folder under the mods folder holding a manifest.
    private void InstallAMod(string folder, string id, string dependencies) =>
        File.WriteAllText(
            WhereTheManifestGoes(folder),
            $$"""
            {
              "id": "{{id}}",
              "version": "1.0.0",
              "gameVersions": "(,)",
              "dependencies": {{dependencies}}
            }
            """);

    private string WhereTheManifestGoes(string folder)
    {
        var mod = Path.Combine(_folder, InstalledMods.FolderName, folder);
        Directory.CreateDirectory(Path.Combine(mod, "code"));
        return Path.Combine(mod, PackManifest.FileName);
    }
}
