// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The four settings requests a control client sends over a live run: list them, read one, change one and
/// put one back to its default. They answer the same settings <c>econ settings</c> does, in the same words,
/// so an agent driving a run never has to leave the control API to see or change one
/// (work/window-settings/goal.md, *Agents can see and set them*).
/// </summary>
public class ServedSettingsTests
{
    private const int Ok = 0;

    // Nothing here splits its work, so the served world is given the one thread that calls it.
    private const string OneThread = "1";

    private const string Scale = "economicon:interface-scale";
    private const string Mode = "economicon:window-mode";

    private const string DiagLoad = """
        {
          "formatVersion": 2,
          "name": "test:diag-load",
          "modules": [{ "id": "diag:load", "version": "1.0.0" }],
          "seed": 7,
          "ticks": 3
        }
        """;

    private static readonly DateTimeOffset Now = new(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);

    private RunsFolder _runs = null!;

    [SetUp]
    public void MakeTheRunsFolder() => _runs = RunsFolder.Create();

    [TearDown]
    public void RemoveTheRunsFolder() => _runs.Dispose();

    [Test]
    public void Settings_OverAServedRun_AnswersEverySettingSortedByIdWithWhatItWasDeclaredWith()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(DiagLoad));
        using var client = ControlCaller.ConnectTo(serving.Folder);

        using var answer = JsonDocument.Parse(client.Call(ServedMethods.Settings.Name));

        var listed = TheResultIn(answer).GetProperty("settings"u8);
        Assert.Multiple(() =>
        {
            Assert.That(TheResultIn(answer).GetProperty("total"u8).GetInt32(), Is.EqualTo(2));
            Assert.That(listed[0].GetProperty("id"u8).GetString(), Is.EqualTo(Scale));
            Assert.That(listed[1].GetProperty("id"u8).GetString(), Is.EqualTo(Mode));
            Assert.That(listed[1].GetProperty("chosenOption"u8).GetString(), Is.EqualTo("windowed"));
        });
    }

    // What a set is for: the next read over the same run answers what was set, and the answer says when the
    // change reaches whoever declared it.
    [Test]
    public void SetSetting_OverAServedRun_ChangesWhatTheNextReadAnswers()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(DiagLoad));
        using var client = ControlCaller.ConnectTo(serving.Folder);

        using var set = JsonDocument.Parse(
            client.Call(ServedMethods.SetSetting.Name, arguments: TheSetOf(Mode, "maximized")));
        using var read = JsonDocument.Parse(
            client.Call(ServedMethods.ReadSetting.Name, id: 2, arguments: TheSettingNamed(Scale)));
        using var readMode = JsonDocument.Parse(
            client.Call(ServedMethods.ReadSetting.Name, id: 3, arguments: TheSettingNamed(Mode)));

        Assert.Multiple(() =>
        {
            Assert.That(
                TheSettingIn(set).GetProperty("chosenOption"u8).GetString(), Is.EqualTo("maximized"));
            Assert.That(TheSettingIn(set).GetProperty("takesEffect"u8).GetString(), Is.EqualTo("AtOnce"));
            Assert.That(
                TheSettingIn(readMode).GetProperty("chosenOption"u8).GetString(), Is.EqualTo("maximized"));
            Assert.That(
                TheSettingIn(read).GetProperty("id"u8).GetString(),
                Is.EqualTo(Scale),
                "the setting that was not set is answered as it stands");
        });
    }

    [Test]
    public void ResetSetting_AfterASet_PutsTheSettingBackToTheDefaultItWasDeclaredWith()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(DiagLoad));
        using var client = ControlCaller.ConnectTo(serving.Folder);

        _ = client.Call(ServedMethods.SetSetting.Name, arguments: TheSetOf(Scale, "150"));
        using var reset = JsonDocument.Parse(
            client.Call(ServedMethods.ResetSetting.Name, id: 2, arguments: TheSettingNamed(Scale)));

        Assert.That(TheSettingIn(reset).GetProperty("value"u8).GetInt64(), Is.EqualTo(100));
    }

    // A request is external data: a setting nothing declared, and a value the setting cannot take, are both
    // refused to the client that asked, in the engine's own words, and change nothing.
    [TestCase("economicon:nothing-declares-this", "1", "no setting of this run")]
    [TestCase(Scale, "301", "outside its range")]
    [TestCase(Mode, "fullscreen", "not one of its options")]
    [TestCase(Scale, "ninety", "is a whole number")]
    public void SetSetting_OfWhatTheRegistryWouldRefuse_IsRefusedSayingWhichSettingAndWhatWasWrong(
        string id, string value, string says)
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(DiagLoad));
        using var client = ControlCaller.ConnectTo(serving.Folder);

        using var refused = JsonDocument.Parse(
            client.Call(ServedMethods.SetSetting.Name, arguments: TheSetOf(id, value)));
        using var listed = JsonDocument.Parse(client.Call(ServedMethods.Settings.Name, id: 2));

        var message = refused.RootElement.GetProperty("error"u8).GetProperty("message"u8).GetString()!;
        Assert.Multiple(() =>
        {
            Assert.That(message, Does.Contain(id));
            Assert.That(message, Does.Contain(says));
            Assert.That(
                TheResultIn(listed).GetProperty("settings"u8)[0].GetProperty("value"u8).GetInt64(),
                Is.EqualTo(100),
                "a refused set changes nothing");
        });
    }

    [TestCase("economicon:nothing-declares-this")]
    public void ReadSetting_OfASettingNothingDeclared_IsRefusedAndNamesWhatThereIs(string id)
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(DiagLoad));
        using var client = ControlCaller.ConnectTo(serving.Folder);

        using var refused = JsonDocument.Parse(
            client.Call(ServedMethods.ReadSetting.Name, arguments: TheSettingNamed(id)));

        var message = refused.RootElement.GetProperty("error"u8).GetProperty("message"u8).GetString()!;
        Assert.That(message, Does.Contain(id));
        Assert.That(message, Does.Contain(Scale));
    }

    // The served method list is how an agent learns what it can ask for: a method the host answers that the
    // list does not name cannot be found, and one the list names that nothing answers is a lie.
    [Test]
    public void TheServedMethodList_NamesTheFourSettingsMethods()
    {
        using var output = new StringWriter();

        var exitCode = Program.Run(["call", "--runs", _runs.Path], output, TextWriter.Null, new FakeClock(Now));

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(Ok));
            Assert.That(output.ToString(), Does.Contain(ServedMethods.Settings.Name));
            Assert.That(output.ToString(), Does.Contain(ServedMethods.ReadSetting.Name));
            Assert.That(output.ToString(), Does.Contain(ServedMethods.SetSetting.Name));
            Assert.That(output.ToString(), Does.Contain(ServedMethods.ResetSetting.Name));
        });
    }

    private static JsonElement TheResultIn(JsonDocument answer) => answer.RootElement.GetProperty("result"u8);

    private static JsonElement TheSettingIn(JsonDocument answer) =>
        TheResultIn(answer).GetProperty("setting"u8);

    private static string TheSettingNamed(string id) =>
        $$"""{"setting":"{{id}}"}""";

    private static string TheSetOf(string id, string value) =>
        $$"""{"setting":"{{id}}","value":"{{value}}"}""";

    private Serving StartServing(string scenario) => Serving.Start(
        ["serve", scenario, "--runs", _runs.Path, "--threads", OneThread],
        _runs,
        new FakeClock(Now),
        ModuleCatalog.OfTheEngine);
}
