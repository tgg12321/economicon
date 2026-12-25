// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Runtime.Versioning;
using System.Text;
using Economicon.Core;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Platform.Tests;

/// <summary>
/// The settings file: what a run writes into the player's folder, what the next run reads back out of it,
/// and what each kind of damaged file leaves a setting standing at
/// (work/window-settings/plan.json, T2).
/// </summary>
internal sealed class SettingsFileTests
{
    private static readonly NamespacedId Scale = new("engine:interface-scale");
    private static readonly NamespacedId WindowMode = new("engine:window-mode");

    // A mod's two settings, which nothing declares until the mod's module registers.
    private static readonly NamespacedId Colours = new("testmod:colours");
    private static readonly NamespacedId Palette = new("testmod:palette");

    private static readonly ImmutableArray<string> WindowModes = ["windowed", "borderless", "maximized"];

    private string _folderPath = null!;
    private PlayerFolder _folder = null!;
    private MemoryStream _lines = null!;
    private JsonLinesLog _log = null!;
    private JsonLinesLogger _logger = null!;

    private string FilePath => _folder.File(SettingsFile.Name);

    [SetUp]
    public void SetUp()
    {
        // Not created: the first save makes the player's folder, which a test proves.
        _folderPath = Path.Combine(
            Path.GetTempPath(), FormattableString.Invariant($"economicon-settings-file-{Guid.NewGuid():N}"));
        _folder = PlayerFolder.At(_folderPath);
        _lines = new MemoryStream();
        _log = new JsonLinesLog(_lines, world: 0, LogLevel.Information);
        _logger = _log.CreateLogger("economicon.settings");
    }

    [TearDown]
    public void TearDown()
    {
        _log.Dispose();
        _lines.Dispose();
        if (Directory.Exists(_folderPath))
        {
            Directory.Delete(_folderPath, recursive: true);
        }
    }

    [Test]
    public void Save_AWholeAndAChoiceSetThroughTheApi_AreReadBackByAFreshRegistry()
    {
        var first = new PlayerSettings();
        _ = first.DeclareWhole(Scale, minimum: 100, maximum: 200, @default: 125);
        _ = first.DeclareChoice(WindowMode, WindowModes, @default: "windowed");
        using (var file = new SettingsFile(_folder, first, _logger))
        {
            first.SetWhole(Scale, 150);
            first.SetChoice(WindowMode, "borderless");
            file.SaveAnyChange();
            file.WaitForTheSave();
        }

        var (scale, mode) = ReadBack();

        Assert.Multiple(() =>
        {
            Assert.That(scale.Value, Is.EqualTo(150));
            Assert.That(mode.Chosen, Is.EqualTo("borderless"));
        });
    }

    [Test]
    public void Save_AChange_WritesTheFormatVersionItWasWrittenAt()
    {
        SaveSettings(set => set.SetWhole(Scale, 150));

        Assert.That(
            File.ReadAllText(FilePath).ReplaceLineEndings("\n"),
            Is.EqualTo(
                """
                {
                  "formatVersion": 1,
                  "settings": {
                    "engine:interface-scale": 150,
                    "engine:window-mode": "windowed"
                  }
                }
                """.ReplaceLineEndings("\n")));
    }

    [Test]
    public void Declare_AfterTheFileWasRead_PutsWhatTheFileWasHoldingIntoEachSettingAsItIsDeclared()
    {
        WriteTheFile(
            """{"formatVersion": 1, "settings": {"testmod:colours": 3, "testmod:palette": "warm"}}""");
        var settings = Declared();
        using var file = new SettingsFile(_folder, settings, _logger);

        var colours = settings.DeclareWhole(Colours, 1, 8, 1);
        var palette = settings.DeclareChoice(Palette, ["cold", "warm"], @default: "cold");

        Assert.Multiple(() =>
        {
            Assert.That(colours.Value, Is.EqualTo(3), "the mod reads the player's own value, not the default");
            Assert.That(palette.Chosen, Is.EqualTo("warm"));
        });
    }

    [Test]
    public void Save_AfterTheSettingOfAKeptValueWasDeclared_WritesItsIdOnceWithWhatThePlayerSetThisRun()
    {
        WriteTheFile("""{"formatVersion": 1, "settings": {"testmod:colours": 3}}""");
        var settings = Declared();
        using (var file = new SettingsFile(_folder, settings, _logger))
        {
            _ = settings.DeclareWhole(Colours, 1, 8, 1);
            settings.SetWhole(Colours, 7);
            file.SaveAnyChange();
            file.WaitForTheSave();
        }

        var returned = new PlayerSettings();
        using var next = new SettingsFile(_folder, returned, _logger);
        var colours = returned.DeclareWhole(Colours, 1, 8, 1);

        Assert.Multiple(() =>
        {
            Assert.That(
                File.ReadAllText(FilePath).ReplaceLineEndings("\n"),
                Is.EqualTo(
                    """
                    {
                      "formatVersion": 1,
                      "settings": {
                        "engine:interface-scale": 125,
                        "engine:window-mode": "windowed",
                        "testmod:colours": 7
                      }
                    }
                    """.ReplaceLineEndings("\n")),
                "the ID the registry declares is written from the registry alone, once");
            Assert.That(colours.Value, Is.EqualTo(7), "what the player set that run is what the next run reads");
        });
    }

    [Test]
    public void Save_WithAModsSettingsStillDeclaredNowhere_WritesThemBackSoTheyAreThereWhenTheModReturns()
    {
        WriteTheFile(
            """{"formatVersion": 1, "settings": {"testmod:palette": "warm", "testmod:colours": 3}}""");
        var settings = Declared();
        using var file = new SettingsFile(_folder, settings, _logger);

        settings.SetWhole(Scale, 150);
        file.SaveAnyChange();
        file.WaitForTheSave();

        Assert.That(
            File.ReadAllText(FilePath).ReplaceLineEndings("\n"),
            Is.EqualTo(
                """
                {
                  "formatVersion": 1,
                  "settings": {
                    "engine:interface-scale": 150,
                    "engine:window-mode": "windowed",
                    "testmod:colours": 3,
                    "testmod:palette": "warm"
                  }
                }
                """.ReplaceLineEndings("\n")));
    }

    [Test]
    public void Declare_AKeptValueOfTheWrongKindForTheSetting_LeavesItAtItsDefaultAndSaysWhy()
    {
        WriteTheFile("""{"formatVersion": 1, "settings": {"testmod:colours": "lots"}}""");
        var settings = Declared();
        using var file = new SettingsFile(_folder, settings, _logger);

        var colours = settings.DeclareWhole(Colours, 1, 8, 1);

        Assert.Multiple(() =>
        {
            Assert.That(colours.Value, Is.EqualTo(1));
            Assert.That(Logged(), Does.Contain("is a whole number, but the file holds the text"));
        });
    }

    [Test]
    public void Save_AKeyThePlayerMovedAnActionOnto_WritesItBesideTheSettingsSortedByAction()
    {
        var settings = Declared();
        using var file = new SettingsFile(_folder, settings, _logger);
        new InputBindings(settings).Rebind(new NamespacedId("testmod:crouch"), Key.C);
        new InputBindings(settings).Rebind(new NamespacedId("engine:walk"), Key.K);

        file.SaveAnyChange();
        file.WaitForTheSave();

        Assert.That(
            File.ReadAllText(FilePath).ReplaceLineEndings("\n"),
            Is.EqualTo(
                """
                {
                  "formatVersion": 1,
                  "settings": {
                    "engine:interface-scale": 125,
                    "engine:window-mode": "windowed"
                  },
                  "bindings": {
                    "engine:walk": "K",
                    "testmod:crouch": "C"
                  }
                }
                """.ReplaceLineEndings("\n")));
    }

    [Test]
    public void Save_AfterAFileWithReboundKeysWasRead_WritesNothingBecauseThePlayerChangedNothing()
    {
        WriteTheFile(
            """{"formatVersion": 1, "settings": {"engine:interface-scale": 150}, "bindings": {"engine:walk": "K"}}""");
        var settings = Declared();
        using var file = new SettingsFile(_folder, settings, _logger);

        var handedOver = file.SaveAnyChange();

        Assert.Multiple(() =>
        {
            Assert.That(handedOver, Is.False, "reading a file is not a player's doing");
            Assert.That(file.SavesWritten, Is.Zero);
            Assert.That(Logged(), Is.Empty);
        });
    }

    [TestCase("""{"engine:walk": "NoSuchKey"}""", "no key the engine names")]
    [TestCase("""{"engine:walk": "42"}""", "no key the engine names")]
    [TestCase("""{"engine:walk": "W,K"}""", "no key the engine names")]
    [TestCase("""{"engine:walk": 42}""", "not a key's name")]
    [TestCase("""{"walk": "K"}""", "not the name of an action")]
    [TestCase(""""["engine:walk"]"""", "not a group of actions")]
    public void Read_AReboundKeyThisBuildCannotRead_LeavesThePacksBindingInForceAndSaysWhy(
        string bindings, string why)
    {
        WriteTheFile($$"""{"formatVersion": 1, "settings": {}, "bindings": {{bindings}}}""");
        var settings = Declared();
        using var file = new SettingsFile(_folder, settings, _logger);

        var table = new InputBindings(settings);

        Assert.Multiple(() =>
        {
            Assert.That(table.ResetBinding(new NamespacedId("engine:walk")), Is.False, "nothing was rebound");
            Assert.That(Logged(), Does.Contain(why));
            Assert.That(
                File.Exists(_folder.File(SettingsFile.NameWhenItIsKeptAside)),
                Is.True,
                "a file this build could not read whole is kept beside the live one");
        });
    }

    [Test]
    public void Save_APlayerFolderThatIsNotThereYet_CreatesIt()
    {
        Assert.That(Directory.Exists(_folderPath), Is.False, "the folder is made by the first write, not before");

        SaveSettings(set => set.SetWhole(Scale, 150));

        Assert.That(File.Exists(FilePath));
    }

    [Test]
    public void New_NoFileYet_LeavesEverySettingAtItsDefaultAndSaysNothing()
    {
        var (scale, mode) = ReadBack();

        Assert.Multiple(() =>
        {
            Assert.That(scale.Value, Is.EqualTo(125));
            Assert.That(mode.Chosen, Is.EqualTo("windowed"));
            Assert.That(Logged(), Is.Empty, "a player who has changed nothing has nothing to report");
        });
    }

    [Test]
    public void New_AFileThatIsNotJson_LeavesEverySettingAtItsDefaultAndSaysWhy()
    {
        WriteTheFile("{\"formatVersion\": 1, \"settings\": {\"engine:interface-scale\": 1");

        var (scale, mode) = ReadBack();

        Assert.Multiple(() =>
        {
            Assert.That(scale.Value, Is.EqualTo(125));
            Assert.That(mode.Chosen, Is.EqualTo("windowed"));
            Assert.That(Logged(), Does.Contain("Could not read the player settings file"));
        });
    }

    [Test]
    public void New_AFileFromANewerBuild_LeavesEverySettingAtItsDefaultAndSaysWhy()
    {
        WriteTheFile("""{"formatVersion": 2, "settings": {"engine:interface-scale": 150}}""");

        var (scale, _) = ReadBack();

        Assert.Multiple(() =>
        {
            Assert.That(scale.Value, Is.EqualTo(125));
            Assert.That(Logged(), Does.Contain("written at format version 2"));
        });
    }

    [Test]
    public void New_AValueOutsideTheSettingsRange_LeavesThatSettingAtItsDefaultAndReadsTheRest()
    {
        WriteTheFile(
            """{"formatVersion": 1, "settings": {"engine:interface-scale": 900, "engine:window-mode": "maximized"}}""");

        var (scale, mode) = ReadBack();

        Assert.Multiple(() =>
        {
            Assert.That(scale.Value, Is.EqualTo(125));
            Assert.That(mode.Chosen, Is.EqualTo("maximized"), "one bad setting never costs the others");
            Assert.That(Logged(), Does.Contain("engine:interface-scale"));
            Assert.That(Logged(), Does.Contain("outside its range 100 to 200"));
        });
    }

    [Test]
    public void New_AnOptionTheSettingDoesNotHave_LeavesThatSettingAtItsDefaultAndReadsTheRest()
    {
        WriteTheFile(
            """{"formatVersion": 1, "settings": {"engine:interface-scale": 150, "engine:window-mode": "exclusive"}}""");

        var (scale, mode) = ReadBack();

        Assert.Multiple(() =>
        {
            Assert.That(mode.Chosen, Is.EqualTo("windowed"));
            Assert.That(scale.Value, Is.EqualTo(150));
            Assert.That(Logged(), Does.Contain("engine:window-mode"));
            Assert.That(Logged(), Does.Contain("not one of its options"));
        });
    }

    [Test]
    public void New_AValueOfTheWrongKind_LeavesThatSettingAtItsDefaultAndSaysWhatItWanted()
    {
        WriteTheFile(
            """{"formatVersion": 1, "settings": {"engine:interface-scale": "big", "engine:window-mode": 2}}""");

        var (scale, mode) = ReadBack();

        Assert.Multiple(() =>
        {
            Assert.That(scale.Value, Is.EqualTo(125));
            Assert.That(mode.Chosen, Is.EqualTo("windowed"));
            Assert.That(Logged(), Does.Contain("is a whole number"));
            Assert.That(Logged(), Does.Contain("is a choice"));
        });
    }

    [Test]
    public void New_AFileItCouldNotReadWhole_KeepsTheFileBesideIt()
    {
        const string Bad =
            """{"formatVersion": 1, "settings": {"engine:interface-scale": 900, "engine:window-mode": "windowed"}}""";
        WriteTheFile(Bad);

        _ = ReadBack();

        Assert.Multiple(() =>
        {
            Assert.That(File.ReadAllText(_folder.File(SettingsFile.NameWhenItIsKeptAside)), Is.EqualTo(Bad));
            Assert.That(File.Exists(FilePath), "the file the game reads is left where it was");
        });
    }

    [Test]
    public void New_AFileItReadWhole_KeepsNothingAsideAndSaysNothing()
    {
        WriteTheFile(
            """{"formatVersion": 1, "settings": {"engine:interface-scale": 150, "engine:window-mode": "windowed"}}""");

        _ = ReadBack();

        Assert.Multiple(() =>
        {
            Assert.That(File.Exists(_folder.File(SettingsFile.NameWhenItIsKeptAside)), Is.False);
            Assert.That(Logged(), Is.Empty);
        });
    }

    [Test]
    public void New_AnIdNothingDeclared_ReadsTheRestAndSaysWhichIdItWas()
    {
        WriteTheFile(
            """{"formatVersion": 1, "settings": {"testmod:colours": 3, "engine:interface-scale": 150}}""");

        var (scale, _) = ReadBack();

        Assert.Multiple(() =>
        {
            Assert.That(scale.Value, Is.EqualTo(150));
            Assert.That(Logged(), Does.Contain("testmod:colours"));
            Assert.That(
                File.Exists(_folder.File(SettingsFile.NameWhenItIsKeptAside)),
                Is.False,
                "a setting whose mod is not loaded is not a damaged file");
        });
    }

    [Test]
    public void Save_WhenTheFileCannotBeReplaced_LeavesThePreviousFileWholeAndReadable()
    {
        SaveSettings(set => set.SetWhole(Scale, 150));
        var before = File.ReadAllText(FilePath);

        var settings = Declared();
        using (var file = new SettingsFile(_folder, settings, _logger))
        {
            // The rename that publishes a save fails, and the save must leave what is there whole rather
            // than half of the new file.
            using (NothingMayReplaceTheFile())
            {
                settings.SetWhole(Scale, 175);
                file.SaveAnyChange();
                Assert.Throws<IOException>(file.WaitForTheSave);
            }
        }

        Assert.Multiple(() =>
        {
            Assert.That(File.ReadAllText(FilePath), Is.EqualTo(before));
            Assert.That(
                File.ReadAllText(_folder.File(SettingsFile.NameWhileItIsWritten)),
                Does.Contain("175"),
                "the new file was written whole under a name of its own and never over the live one");
        });
        var (scale, _) = ReadBack();
        Assert.That(scale.Value, Is.EqualTo(150), "the run before this one is still the one in force");
    }

    [Test]
    public void SaveAnyChange_AfterASaveThatFailed_WritesTheNextChange()
    {
        SaveSettings(set => set.SetWhole(Scale, 150));
        var settings = Declared();
        using (var file = new SettingsFile(_folder, settings, _logger))
        {
            using (NothingMayReplaceTheFile())
            {
                settings.SetWhole(Scale, 175);
                file.SaveAnyChange();
                Assert.Throws<IOException>(file.WaitForTheSave);
            }

            // A disk that refused one save is no reason to stop saving for the rest of the run.
            settings.SetWhole(Scale, 190);
            Assert.That(file.SaveAnyChange(), Is.True);
            file.WaitForTheSave();
        }

        var (scale, _) = ReadBack();
        Assert.That(scale.Value, Is.EqualTo(190));
    }

    [Test]
    public void SaveAnyChange_AfterTheFileIsClosed_Refuses()
    {
        var settings = Declared();
        var file = new SettingsFile(_folder, settings, _logger);
        file.Dispose();
        settings.SetWhole(Scale, 150);

        Assert.Throws<ObjectDisposedException>(() => file.SaveAnyChange());
    }

    [Test]
    public void New_APartlyWrittenFileLeftByACrash_ReadsTheFileThatIsWhole()
    {
        WriteTheFile(
            """{"formatVersion": 1, "settings": {"engine:interface-scale": 150, "engine:window-mode": "windowed"}}""");
        File.WriteAllText(_folder.File(SettingsFile.NameWhileItIsWritten), "{\"formatVersion\": 1, \"settin");

        var (scale, _) = ReadBack();

        Assert.Multiple(() =>
        {
            Assert.That(scale.Value, Is.EqualTo(150));
            Assert.That(Logged(), Is.Empty, "a half-written file a crash left behind is no part of a read");
        });
    }

    [Test]
    public void SaveAnyChange_OnTheCallingThread_WritesTheFileOnAnotherThread()
    {
        var settings = Declared();
        using var file = new SettingsFile(_folder, settings, _logger);
        settings.SetWhole(Scale, 150);

        file.SaveAnyChange();
        file.WaitForTheSave();

        Assert.That(
            file.ThreadThatWroteTheLastSave,
            Is.Not.EqualTo(Environment.CurrentManagedThreadId),
            "a set may never wait for a file");
    }

    [Test]
    public void SaveAnyChange_SeveralChangesMadeTogether_WritesTheFileOnce()
    {
        var settings = Declared();
        using var file = new SettingsFile(_folder, settings, _logger);

        settings.SetWhole(Scale, 150);
        settings.SetChoice(WindowMode, "borderless");
        settings.SetWhole(Scale, 175);
        file.SaveAnyChange();
        file.WaitForTheSave();

        Assert.That(file.SavesWritten, Is.EqualTo(1));
    }

    [Test]
    public void SaveAnyChange_NothingSetSinceTheLastSave_WritesNothing()
    {
        var settings = Declared();
        using var file = new SettingsFile(_folder, settings, _logger);
        settings.SetWhole(Scale, 150);
        file.SaveAnyChange();
        file.WaitForTheSave();

        var again = file.SaveAnyChange();
        file.WaitForTheSave();

        Assert.Multiple(() =>
        {
            Assert.That(again, Is.False);
            Assert.That(file.SavesWritten, Is.EqualTo(1));
        });
    }

    // A registry with the two settings this fixture uses, declared as the engine declares them.
    private static PlayerSettings Declared()
    {
        var settings = new PlayerSettings();
        _ = settings.DeclareWhole(Scale, minimum: 100, maximum: 200, @default: 125);
        _ = settings.DeclareChoice(WindowMode, WindowModes, @default: "windowed");
        return settings;
    }

    // A run of its own over the same folder: what the next start of the game reads.
    private (WholeSetting Scale, ChoiceSetting Mode) ReadBack()
    {
        var settings = new PlayerSettings();
        var scale = settings.DeclareWhole(Scale, minimum: 100, maximum: 200, @default: 125);
        var mode = settings.DeclareChoice(WindowMode, WindowModes, @default: "windowed");
        using var file = new SettingsFile(_folder, settings, _logger);
        return (scale, mode);
    }

    private void SaveSettings(Action<PlayerSettings> change)
    {
        var settings = Declared();
        using var file = new SettingsFile(_folder, settings, _logger);
        change(settings);
        file.SaveAnyChange();
        file.WaitForTheSave();
    }

    // Until it is disposed, a new file can be written beside the live one and can not take its place. On
    // Windows another program holding the live file does that. Linux and macOS replace a file whoever holds
    // it, so there it is a folder that lets no name in it change: the new file's name is made beforehand, as
    // a save that was cut short leaves it, and can still be written to.
    private IDisposable NothingMayReplaceTheFile()
    {
        if (OperatingSystem.IsWindows())
        {
            return File.Open(FilePath, FileMode.Open, FileAccess.Read, FileShare.None);
        }

        File.WriteAllText(_folder.File(SettingsFile.NameWhileItIsWritten), string.Empty);
        return new FolderWhoseNamesAreFixed(_folderPath);
    }

    private void WriteTheFile(string text)
    {
        Directory.CreateDirectory(_folderPath);
        File.WriteAllText(FilePath, text);
    }

    private string Logged()
    {
        _log.Flush();
        return Encoding.UTF8.GetString(_lines.ToArray());
    }

    [UnsupportedOSPlatform("windows")]
    private sealed class FolderWhoseNamesAreFixed : IDisposable
    {
        private readonly string _path;
        private readonly UnixFileMode _before;

        internal FolderWhoseNamesAreFixed(string path)
        {
            _path = path;
            _before = File.GetUnixFileMode(path);
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        }

        public void Dispose() => File.SetUnixFileMode(_path, _before);
    }
}
