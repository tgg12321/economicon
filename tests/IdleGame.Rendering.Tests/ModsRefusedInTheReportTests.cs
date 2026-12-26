// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Content;
using IdleGame.Run;
using NUnit.Framework;

namespace IdleGame.Rendering.Tests;

/// <summary>
/// What a run that left a player's mod out says in the one line of JSON an agent and the start script read
/// (work/m7-release-build/goal.md, <i>Mods work in it</i>). The game is opened here as its own program opens
/// it, with the mods folder of a player's machine handed in, so the refusals are carried the whole way from
/// the load to the one line of JSON it writes rather than only to the list the load hands back.
/// </summary>
/// <remarks>Opening the game asks for a GPU device, so the fixture runs on its own.</remarks>
[TestFixture]
[NonParallelizable]
public class ModsRefusedInTheReportTests
{
    /// <summary>A window the game's own screens fit in, as the other runs of this project open one.</summary>
    private const int Width = 480;
    private const int Height = 700;

    private readonly SavesOfItsOwn _saves = new();

    private string _folder = null!;

    [SetUp]
    public void MakeAModsFolder()
    {
        _folder = Path.Combine(Path.GetTempPath(), $"economicon-idle-refused-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(_folder, InstalledMods.FolderName));
    }

    [TearDown]
    public void RemoveTheModsFolder() => Directory.Delete(_folder, recursive: true);

    [OneTimeTearDown]
    public void RemoveWhatTheRunsWrote() => _saves.Dispose();

    /// <summary>
    /// A player installed a mod that needs another mod he has not got: the game plays on without it, and the
    /// report it writes names the mod, the file and line the fault is in and what was wrong with it. The bug
    /// this catches is a run that leaves a mod out and tells nobody in what it writes - an agent and the
    /// start script read the mods a build refused from here and nowhere else (.claude/rules/visibility.md),
    /// and emptying the report's own list of them leaves every other test green.
    /// </summary>
    [Test]
    public void Report_OfARunWithAModNeedingOneThePlayerHasNot_NamesItInTheRefusedModsOfItsJson()
    {
        InstallAMod("ASalvageMod", "salvage", """["idle", "nothing.installed"]""");
        using var game = IdleGameRun.Open(
            ALine(), IdleGameRun.BesideTheProgram, InstalledMods.Beside(_folder));

        using var json = JsonDocument.Parse(game.Report().ToJson());

        var refused = json.RootElement.GetProperty("refusedMods")
            .EnumerateArray()
            .Select(mod => mod.GetString())
            .ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(refused, Has.Length.EqualTo(1), "one mod installed, one refusal reported");
            Assert.That(refused[0], Does.Contain("salvage"), "the mod the game is playing without");
            Assert.That(refused[0], Does.Contain("nothing.installed"), "what was wrong with it");
            Assert.That(refused[0], Does.Contain(PackManifest.FileName), "where the fault is");
            Assert.That(
                json.RootElement.GetProperty("packs").EnumerateArray().Select(pack => pack.GetString()),
                Does.Not.Contain("salvage"),
                "a mod the report calls refused is in no load");
        });
    }

    // A line that plays nothing and writes nowhere but into this test's own folders: the report is taken
    // from the opened game itself, which is where a mod is refused, and no frame is needed to read it.
    private IdleGameArguments ALine() =>
        new(IdleGameArguments.FewestTicks,
            IdleGameArguments.DefaultSeed,
            Width,
            Height,
            Report: null,
            _saves.Folder,
            AutosaveSeconds: 0,
            PlayerFolder: _saves.Player);

    // A mod of one pack, installed in the folder beside the program as a player installs one.
    private void InstallAMod(string folder, string id, string dependencies)
    {
        var mod = Path.Combine(_folder, InstalledMods.FolderName, folder);
        Directory.CreateDirectory(mod);
        File.WriteAllText(
            Path.Combine(mod, PackManifest.FileName),
            $$"""
            {
              "id": "{{id}}",
              "version": "1.0.0",
              "gameVersions": "(,)",
              "dependencies": {{dependencies}}
            }
            """);
    }
}
