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
