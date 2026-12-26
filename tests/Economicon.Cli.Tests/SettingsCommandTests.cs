// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Platform;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// <c>econ settings</c>: the four things an agent does to a player's settings without a window - list them,
/// read one, change one and put one back to its default - over a folder of the test's own, never the
/// player's real one (work/window-settings/goal.md, *Agents can see and set them*).
/// </summary>
public class SettingsCommandTests
{
    // Design section 9: 0 ok, 2 a usage error, 4 nothing of that name.
    private const int Ok = 0;
    private const int UsageError = 2;
    private const int NothingOfThatName = 4;

    private const string Driver = "economicon:gpu-driver";
    private const string Scale = "economicon:interface-scale";
    private const string Mode = "economicon:window-mode";

    private static readonly string[] TheWindowModes = ["windowed", "borderless-fullscreen", "maximized"];
    private static readonly string[] TheThreeSettings = [Driver, Scale, Mode];

    // The drivers this system offers, behind the option that stands for no choice of the player's own.
    private static string[] TheDriverOptions => [GpuDriverSetting.TheSystemsOwnPick, .. App.GpuDrivers];

    private SettingsFolder _own = null!;
    private string _folder = null!;

    [SetUp]
    public void MakeAFolderOfItsOwn()
    {
        _own = SettingsFolder.Create();
        _folder = _own.Path;
    }

    [TearDown]
    public void RemoveThatFolder() => _own.Dispose();

    [Test]
    public void SettingsList_OverAFolderWithNoFile_AnswersEverySettingAtItsDefault()
    {
        using var answer = JsonDocument.Parse(Json(["settings", "list"]));

        var listed = answer.RootElement.GetProperty("settings"u8);
        Assert.Multiple(() =>
        {
            Assert.That(answer.RootElement.GetProperty("folder"u8).GetString(), Is.EqualTo(_folder));
            Assert.That(answer.RootElement.GetProperty("total"u8).GetInt32(), Is.EqualTo(3));
            Assert.That(Ids(listed), Is.EqualTo(TheThreeSettings), "sorted by ID");
            Assert.That(
                listed[0].GetProperty("chosenOption"u8).GetString(),
                Is.EqualTo(GpuDriverSetting.TheSystemsOwnPick));
            Assert.That(
                listed[0].GetProperty("options"u8).EnumerateArray().Select(static option => option.GetString()),
                Is.EqualTo(TheDriverOptions),
                "every driver this system offers is an option, so an agent sees them without a window");
            Assert.That(
                listed[0].GetProperty("takesEffect"u8).GetString(),
                Is.EqualTo("AtTheNextStart"),
                "the driver is taken when the device is created, which a running game is past");
            Assert.That(
                listed[1].GetProperty("value"u8).GetInt64(),
                Is.EqualTo(EngineSettings.InterfaceScaleWhenUnchanged));
            Assert.That(
                listed[1].GetProperty("minimum"u8).GetInt64(),
                Is.EqualTo(EngineSettings.SmallestInterfaceScale));
            Assert.That(
                listed[1].GetProperty("maximum"u8).GetInt64(),
                Is.EqualTo(EngineSettings.LargestInterfaceScale));
            Assert.That(listed[1].GetProperty("kind"u8).GetString(), Is.EqualTo("Whole"));
            Assert.That(listed[2].GetProperty("chosenOption"u8).GetString(), Is.EqualTo("windowed"));
            Assert.That(
                listed[2].GetProperty("options"u8).EnumerateArray().Select(static option => option.GetString()),
                Is.EqualTo(TheWindowModes));
        });
    }

    // The point of the verb: what one call changed, the next call reads back out of the file.
    [Test]
    public void SettingsSet_ThenRead_AnswersWhatWasSetAndSaysWhenItTakesEffect()
    {
        using var set = JsonDocument.Parse(Json(["settings", "set", "--id", Scale, "--value", "150"]));
        using var read = JsonDocument.Parse(Json(["settings", "read", "--id", Scale]));

        Assert.Multiple(() =>
        {
            Assert.That(TheSetting(set).GetProperty("value"u8).GetInt64(), Is.EqualTo(150));
            Assert.That(TheSetting(set).GetProperty("takesEffect"u8).GetString(), Is.EqualTo("AtOnce"));
            Assert.That(set.RootElement.GetProperty("saved"u8).GetBoolean(), Is.True);
            Assert.That(
                TheSetting(read).GetProperty("value"u8).GetInt64(),
                Is.EqualTo(150),
                "the file the set wrote is read back");
            Assert.That(
                read.RootElement.GetProperty("saved"u8).GetBoolean(), Is.False, "reading writes nothing");
        });
    }

    [Test]
    public void SettingsSet_OnAChoice_TakesTheOptionByTheNameItWasDeclaredWith()
    {
        using var set = JsonDocument.Parse(Json(["settings", "set", "--id", Mode, "--value", "maximized"]));

        Assert.Multiple(() =>
        {
            Assert.That(TheSetting(set).GetProperty("chosenOption"u8).GetString(), Is.EqualTo("maximized"));
            Assert.That(
                TheSetting(set).GetProperty("value"u8).GetInt64(),
                Is.EqualTo(2),
                "the option's place in the list it was declared with");
        });
    }

    // The graphics driver: the one setting here that no window is needed for and that only the next start can
    // act on, so a player who cannot see a picture at all can still choose a driver from the command line.
    [Test]
    public void SettingsSet_OnTheGraphicsDriver_WritesItToThePlayersFileAndReadsItBackAtTheNextStart()
    {
        var driver = App.GpuDrivers[0];

        using var set = JsonDocument.Parse(Json(["settings", "set", "--id", Driver, "--value", driver]));
        using var read = JsonDocument.Parse(Json(["settings", "read", "--id", Driver]));

        Assert.Multiple(() =>
        {
            Assert.That(TheSetting(set).GetProperty("chosenOption"u8).GetString(), Is.EqualTo(driver));
            Assert.That(TheSetting(set).GetProperty("takesEffect"u8).GetString(), Is.EqualTo("AtTheNextStart"));
            Assert.That(set.RootElement.GetProperty("saved"u8).GetBoolean(), Is.True);
            Assert.That(
                File.ReadAllText(Path.Combine(_folder, SettingsFile.Name)),
                Does.Contain(driver),
                "the choice is in the player's own file, which is what the next start reads");
            Assert.That(TheSetting(read).GetProperty("chosenOption"u8).GetString(), Is.EqualTo(driver));
        });
    }

    [Test]
    public void SettingsReset_OnTheGraphicsDriver_PutsItBackToTheSystemsOwnPick()
    {
        _ = Json(["settings", "set", "--id", Driver, "--value", App.GpuDrivers[0]]);

        using var reset = JsonDocument.Parse(Json(["settings", "reset", "--id", Driver]));

        Assert.That(
            TheSetting(reset).GetProperty("chosenOption"u8).GetString(),
            Is.EqualTo(GpuDriverSetting.TheSystemsOwnPick));
    }

    [Test]
    public void SettingsReset_AfterASet_PutsTheSettingBackToItsDefaultInTheFile()
    {
        _ = Json(["settings", "set", "--id", Scale, "--value", "150"]);

        using var reset = JsonDocument.Parse(Json(["settings", "reset", "--id", Scale]));
        using var read = JsonDocument.Parse(Json(["settings", "read", "--id", Scale]));

        Assert.Multiple(() =>
        {
            Assert.That(
                TheSetting(reset).GetProperty("value"u8).GetInt64(),
                Is.EqualTo(EngineSettings.InterfaceScaleWhenUnchanged));
            Assert.That(
                TheSetting(read).GetProperty("value"u8).GetInt64(),
                Is.EqualTo(EngineSettings.InterfaceScaleWhenUnchanged));
        });
    }

    // A screenless tool declares no display, so the choice of screen a run with a window saved is written
    // back exactly as it stands: econ must never cost a player the monitor he picked.
    [Test]
    public void SettingsSet_OverAFileHoldingASettingThisToolDoesNotDeclare_LeavesThatSettingAsItStands()
    {
        var file = Path.Combine(_folder, SettingsFile.Name);
        File.WriteAllText(
            file,
            $$$"""
            {"formatVersion":{{{SettingsFile.Format}}},"settings":{"economicon:display":"Second screen at 2560,0"}}
            """);

        var exitCode = Program.Run(
            TheCommandLine(["settings", "set", "--id", Scale, "--value", "150"]), TextWriter.Null, TextWriter.Null);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(Ok));
            Assert.That(File.ReadAllText(file), Does.Contain("Second screen at 2560,0"));
            Assert.That(
                File.Exists(Path.Combine(_folder, SettingsFile.NameWhenItIsKeptAside)),
                Is.False,
                "nothing in the file was unreadable, so nothing was kept aside");
        });
    }

    [TestCase("read", "--id", "economicon:nothing-declares-this")]
    [TestCase("set", "--id", "economicon:nothing-declares-this", "--value", "1")]
    [TestCase("reset", "--id", "economicon:nothing-declares-this")]
    public void Settings_ForAnIdNothingDeclared_ExitsNothingOfThatNameAndNamesTheSettingAndWhatIsDeclared(
        params string[] asked)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(TheCommandLine(["settings", .. asked]), output, error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(NothingOfThatName));
            Assert.That(error.ToString(), Does.Contain("economicon:nothing-declares-this"));
            Assert.That(error.ToString(), Does.Contain(Scale), "and what it could have asked for");
            Assert.That(output.ToString(), Is.Empty);
        });
    }

    [TestCase(Scale, "301", "outside its range")]
    [TestCase(Mode, "fullscreen", "not one of its options")]
    [TestCase(Scale, "ninety", "a whole number")]
    public void Settings_ASetTheSettingCannotTake_ExitsUsageErrorAndSaysWhichSettingAndWhatWasWrong(
        string id, string value, string says)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(TheCommandLine(["settings", "set", "--id", id, "--value", value]), output, error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(error.ToString(), Does.Contain(id));
            Assert.That(error.ToString(), Does.Contain(says));
            Assert.That(
                error.ToString(),
                Does.Not.Contain("Parameter"),
                "a refusal is written for whoever asked, not for whoever wrote the API it came out of");
            Assert.That(
                File.Exists(Path.Combine(_folder, SettingsFile.Name)),
                Is.False,
                "a refused set writes no file");
        });
    }

    [TestCase("settings")]
    [TestCase("settings", "list", "--id", Mode)]
    [TestCase("settings", "read")]
    [TestCase("settings", "set", "--id", Mode)]
    [TestCase("settings", "set", "--value", "maximized")]
    [TestCase("settings", "reset")]
    [TestCase("settings", "sideways")]
    [TestCase("settings", "list", "--nonsense")]
    public void Settings_GivenACommandLineItDoesNotUnderstand_ExitsUsageErrorAndPrintsItsUsage(
        params string[] asked)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(TheCommandLine(asked), output, error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(error.ToString(), Does.Contain("econ settings"));
            Assert.That(output.ToString(), Is.Empty);
        });
    }

    // Neither folder named, or both: the verb has to be told exactly which folder it is working in, because
    // one of the two choices is the player's real one.
    [TestCase]
    [TestCase("--folder", "somewhere", "--game", "A Game")]
    public void Settings_WithoutExactlyOneFolderToWorkIn_ExitsUsageError(params string[] folders)
    {
        using var error = new StringWriter();

        var exitCode = Program.Run(["settings", "list", .. folders], TextWriter.Null, error);

        Assert.That(exitCode, Is.EqualTo(UsageError));
        Assert.That(error.ToString(), Does.Contain("econ settings"));
    }

    [Test]
    public void SettingsList_WithoutJson_WritesALineAPersonReadsForEverySetting()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(TheCommandLine(["settings", "list"]), output, error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(Ok));
            Assert.That(error.ToString(), Is.Empty);
            Assert.That(
                output.ToString(),
                Does.Contain(
                    "economicon:interface-scale: 100 (a whole number from 50 to 300, default 100, in force at once)"));
            Assert.That(
                output.ToString(),
                Does.Contain(
                    "economicon:window-mode: windowed (one of windowed, borderless-fullscreen, maximized, "
                    + "default windowed, in force at once)"));
            Assert.That(
                output.ToString(),
                Does.Contain(
                    $"economicon:gpu-driver: {GpuDriverSetting.TheSystemsOwnPick} (one of "
                    + $"{string.Join(", ", TheDriverOptions)}, default {GpuDriverSetting.TheSystemsOwnPick}, "
                    + "in force at the next start)"));
        });
    }

    [Test]
    public void Help_NamesTheSettingsVerbWithItsOptions()
    {
        using var output = new StringWriter();

        var exitCode = Program.Run(["help"], output, TextWriter.Null);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(Ok));
            Assert.That(output.ToString(), Does.Contain("econ settings list|read|set|reset"));
            Assert.That(output.ToString(), Does.Contain("--folder"));
            Assert.That(output.ToString(), Does.Contain("--game"));
        });
    }

    private static JsonElement TheSetting(JsonDocument answer) => answer.RootElement.GetProperty("setting"u8);

    private static IEnumerable<string?> Ids(JsonElement listed) =>
        listed.EnumerateArray().Select(static setting => setting.GetProperty("id"u8).GetString());

    private string[] TheCommandLine(string[] asked) => [.. asked, "--folder", _folder];

    // The JSON one call wrote, with the verb told to work in this test's own folder.
    private string Json(string[] asked)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run([.. TheCommandLine(asked), "--json"], output, error);

        Assert.That(exitCode, Is.EqualTo(Ok), error.ToString());
        return output.ToString();
    }
}
