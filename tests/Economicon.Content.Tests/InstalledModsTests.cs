// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// The mods a player installed in the folder beside a game's program, as the engine finds them: which folders
/// are packs, the order they load in, and what happens to an entry that is no pack
/// (work/m7-release-build/goal.md, <i>Mods work in it</i>).
/// </summary>
public class InstalledModsTests
{
    private const string AGameMod = """
        {
          "id": "amod",
          "version": "1.0.0",
          "gameVersions": "(,)"
        }
        """;

    /// <summary>The three mods of the order case, as the engine must hand them back whatever it found first.</summary>
    private static readonly string[] InTheOrderTheirFoldersSortIn = ["salvage", "apples", "zeppelins"];

    private TestFolder _folder = null!;

    [SetUp]
    public void MakeTheFolder() => _folder = TestFolder.Create();

    [TearDown]
    public void RemoveTheFolder() => _folder.Dispose();

    /// <summary>
    /// A build nobody has installed a mod into: no folder beside the program at all, which is every build as
    /// it is downloaded. The bug this catches is a game that will not start until a player makes the folder.
    /// </summary>
    [Test]
    public void Beside_AProgramWithNoModsFolder_FindsNoPacksAndRefusesNothing()
    {
        var installed = InstalledMods.Beside(_folder.Path);

        Assert.Multiple(() =>
        {
            Assert.That(installed.Packs, Is.Empty);
            Assert.That(installed.Refused, Is.Empty);
        });
    }

    /// <summary>A player who made the folder and put nothing in it yet plays the game as it shipped.</summary>
    [Test]
    public void Beside_AnEmptyModsFolder_FindsNoPacksAndRefusesNothing()
    {
        Directory.CreateDirectory(_folder.PathOf(InstalledMods.FolderName));

        var installed = InstalledMods.Beside(_folder.Path);

        Assert.Multiple(() =>
        {
            Assert.That(installed.Packs, Is.Empty);
            Assert.That(installed.Refused, Is.Empty);
        });
    }

    /// <summary>
    /// A mod that is one pack: the folder the player dropped in holds the manifest itself. The pack is named
    /// by the ID it declares, which is what a later fault about it names it by.
    /// </summary>
    [Test]
    public void Beside_AModFolderHoldingAManifest_FindsThatFolderUnderTheIdItDeclares()
    {
        WriteManifest("ASalvageMod/pack.json", AGameMod);

        var installed = InstalledMods.Beside(_folder.Path);

        Assert.Multiple(() =>
        {
            Assert.That(
                installed.Packs,
                Is.EqualTo(new[]
                {
                    new InstalledPack(ModFolderOf("ASalvageMod"), "amod"),
                }));
            Assert.That(installed.Refused, Is.Empty);
        });
    }

    /// <summary>
    /// A mod of several packs, which is every mod that adds a screen: the half the simulation ticks and the
    /// half that draws are packs of their own, installed side by side in the mod's own folder. The bug this
    /// catches is a search one level deep, which would find neither.
    /// </summary>
    [Test]
    public void Beside_AModFolderOfSeveralPacks_FindsEachOfThemInTheOrderTheirFoldersSortIn()
    {
        WriteManifest("ASalvageMod/screens/pack.json", AGameMod.Replace("amod", "amod.screens", StringComparison.Ordinal));
        WriteManifest("ASalvageMod/pack/pack.json", AGameMod);

        var installed = InstalledMods.Beside(_folder.Path);

        Assert.Multiple(() =>
        {
            Assert.That(
                installed.Packs,
                Is.EqualTo(new[]
                {
                    new InstalledPack(ModFolderOf("ASalvageMod/pack"), "amod"),
                    new InstalledPack(ModFolderOf("ASalvageMod/screens"), "amod.screens"),
                }));
            Assert.That(installed.Refused, Is.Empty);
        });
    }

    /// <summary>
    /// Several mods load in the order their folders sort in, whatever order the file system hands them back
    /// in, so that two machines with the same mods installed load them the same way. The folders here are
    /// made in the reverse of that order.
    /// </summary>
    [Test]
    public void Beside_SeveralMods_FindsThemInTheOrderTheirFoldersSortIn()
    {
        WriteManifest("zeppelins/pack.json", AGameMod.Replace("amod", "zeppelins", StringComparison.Ordinal));
        WriteManifest("Salvage/pack.json", AGameMod.Replace("amod", "salvage", StringComparison.Ordinal));
        WriteManifest("apples/pack.json", AGameMod.Replace("amod", "apples", StringComparison.Ordinal));

        var installed = InstalledMods.Beside(_folder.Path);

        // Ordinal, so an upper-case name sorts before every lower-case one: the point is that the order is
        // the same on every machine, not that it reads alphabetically to an English speaker.
        Assert.That(installed.Packs.Select(pack => pack.Id), Is.EqualTo(InTheOrderTheirFoldersSortIn));
    }

    /// <summary>
    /// A mod whose own folder holds a manifest is that one pack: its folders below are its content, not
    /// packs of its own. The bug this catches is a mod of one pack read twice, once as itself and once as
    /// whatever lies under it.
    /// </summary>
    [Test]
    public void Beside_AModThatIsOnePackWithFoldersUnderIt_FindsThePackAndNothingUnderIt()
    {
        WriteManifest("ASalvageMod/pack.json", AGameMod);
        _folder.Write($"{InstalledMods.FolderName}/ASalvageMod/defs/goods.json", "{}");

        var installed = InstalledMods.Beside(_folder.Path);

        Assert.That(
            installed.Packs,
            Is.EqualTo(new[] { new InstalledPack(ModFolderOf("ASalvageMod"), "amod") }));
    }

    /// <summary>
    /// A mod the engine cannot read is left out and says why, naming the folder the player put it in: the
    /// game plays on without it. The bug this catches is one half-written manifest stopping a game from
    /// starting at all, which on a player's machine is a game that does nothing when it is double-clicked.
    /// </summary>
    [Test]
    public void Beside_AModWhoseManifestCannotBeRead_LeavesItOutAndNamesTheFolderItIsIn()
    {
        WriteManifest("ASalvageMod/pack.json", AGameMod);
        WriteManifest("BrokenMod/pack.json", "{ \"id\": ");

        var installed = InstalledMods.Beside(_folder.Path);

        Assert.Multiple(() =>
        {
            Assert.That(
                installed.Packs,
                Is.EqualTo(new[] { new InstalledPack(ModFolderOf("ASalvageMod"), "amod") }));
            Assert.That(installed.Refused.Single().Where.Pack, Is.EqualTo("BrokenMod"));
            Assert.That(installed.Refused.Single().Message, Is.Not.Empty);
        });
    }

    /// <summary>
    /// A folder under the mods folder with no manifest anywhere in it: a mod the player unpacked one folder
    /// too deep, or something that is not a mod at all. Named rather than passed over in silence
    /// (.claude/rules/moddability.md), and the game plays on.
    /// </summary>
    [Test]
    public void Beside_AFolderThatIsNoPack_LeavesItOutAndNamesIt()
    {
        _folder.Write($"{InstalledMods.FolderName}/NotAMod/readme.txt", "hello");

        var installed = InstalledMods.Beside(_folder.Path);

        Assert.Multiple(() =>
        {
            Assert.That(installed.Packs, Is.Empty);
            Assert.That(installed.Refused.Single().Where.Pack, Is.EqualTo("NotAMod"));
            Assert.That(installed.Refused.Single().Message, Does.Contain(PackManifest.FileName));
        });
    }

    /// <summary>
    /// The mistake a player is likeliest to make: the downloaded archive dropped in without being unpacked.
    /// A mod is a folder, so the file is named rather than read as a pack.
    /// </summary>
    [Test]
    public void Beside_AFileInTheModsFolder_LeavesItOutAndNamesIt()
    {
        _folder.Write($"{InstalledMods.FolderName}/ASalvageMod.zip", "not really an archive");

        var installed = InstalledMods.Beside(_folder.Path);

        Assert.Multiple(() =>
        {
            Assert.That(installed.Packs, Is.Empty);
            Assert.That(installed.Refused.Single().Where.Pack, Is.EqualTo("ASalvageMod.zip"));
        });
    }

    private string ModFolderOf(string underTheModsFolder) =>
        _folder.PathOf($"{InstalledMods.FolderName}/{underTheModsFolder}");

    private void WriteManifest(string underTheModsFolder, string manifest) =>
        _folder.Write($"{InstalledMods.FolderName}/{underTheModsFolder}", manifest);
}
