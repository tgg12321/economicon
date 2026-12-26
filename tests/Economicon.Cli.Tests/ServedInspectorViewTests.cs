// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;
using SampleBasePack;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// Reading the inspector views of the world a serve is holding, which is how an agent sees what the tools'
/// inspector shows (.claude/rules/visibility.md): one call lists every view its modules registered, the
/// engine's own and the stand-in mod's alike, and another answers the rows of one, written by the module
/// that registered it. No engine file names the mod: the scenario does.
/// </summary>
public class ServedInspectorViewTests
{
    private const int Ok = 0;

    private const int EngineError = 3;

    // Nothing here splits its work, so the served world is given the one thread that calls it.
    private const string OneThread = "1";

    private static readonly DateTimeOffset Now = new(2026, 12, 25, 9, 0, 0, TimeSpan.Zero);

    // The widgets the mod's view writes a row for, in the order it lists them.
    private static readonly string[] TheWidgetsListed =
        [WidgetPack.FirstWidget.ToString(), WidgetPack.SecondWidget.ToString()];

    // The views the world's modules registered, in the ordinal ID order one answer lists them in.
    private static readonly string[] EveryView = [Tunables.View, CatalogueModule.View];

    private RunsFolder _runs = null!;

    [SetUp]
    public void MakeTheRunsFolder() => _runs = RunsFolder.Create();

    [TearDown]
    public void RemoveTheRunsFolder() => _runs.Dispose();

    [Test]
    public void Query_OfTheViewsOfTheRunningWorld_ListsTheEnginesAndTheModsAlike()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(TheCatalogueWorld));

        var queried = TheBinary(TheQueryOf(StateQuery.ViewsForm), out var answered, out var refused);
        var exitCode = StopAndWaitFor(serving);

        Assert.Multiple(() =>
        {
            Assert.That(queried, Is.EqualTo(Ok), refused);
            Assert.That(exitCode, Is.EqualTo(Ok), serving.Problems);
            Assert.That(TheViewsIn(answered), Is.EqualTo(EveryView));
            Assert.That(answered, Does.Contain(CatalogueModule.ViewTitle));
        });
    }

    [Test]
    public void Query_OfAModsOwnView_AnswersTheRowsTheModWrote()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(TheCatalogueWorld));

        var queried = TheBinary(
            TheQueryOf("view/" + CatalogueModule.View), out var answered, out var refused);
        var exitCode = StopAndWaitFor(serving);

        Assert.Multiple(() =>
        {
            Assert.That(queried, Is.EqualTo(Ok), refused);
            Assert.That(exitCode, Is.EqualTo(Ok), serving.Problems);
            Assert.That(TheLabelsIn(answered), Is.EqualTo(TheWidgetsListed));
            Assert.That(answered, Does.Contain("on order"));
        });
    }

    [Test]
    public void Query_OfAViewTheRunningWorldDoesNotHold_IsRefusedWithWhatItHolds()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(TheCatalogueWorld));

        var queried = TheBinary(TheQueryOf("view/testmod:nothing"), out var answered, out var refused);
        var stillThere = TheBinary(TheQueryOf(StateQuery.ViewsForm), out _, out var alsoRefused);
        var exitCode = StopAndWaitFor(serving);

        Assert.Multiple(() =>
        {
            Assert.That(queried, Is.EqualTo(EngineError), answered);
            Assert.That(refused, Does.Contain("testmod:nothing").And.Contain(CatalogueModule.View));
            Assert.That(stillThere, Is.EqualTo(Ok), alsoRefused);
            Assert.That(exitCode, Is.EqualTo(Ok), serving.Problems);
        });
    }

    // A reader finds the two view forms the same way it finds any other: in the listing this binary prints
    // of what a served world answers and what each method takes.
    [Test]
    public void Call_WithNoMethod_SaysTheQueryItReadsCanNameTheViewsOrOneOfThem()
    {
        var listed = TheBinary(["call", "--json"], out var printed, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(listed, Is.EqualTo(Ok), error);
            Assert.That(
                TheDescriptionOfTheQueryArgument(printed),
                Does.Contain(StateQuery.ViewsForm).And.Contain(StateQuery.ViewForm));
        });
    }

    private static string[] TheViewsIn(string answered) => NamesIn(answered, "views", "view");

    private static string[] TheLabelsIn(string answered) => NamesIn(answered, "rows", "label");

    private static string[] NamesIn(string answered, string list, string name)
    {
        using var answer = JsonDocument.Parse(TheStateIn(answered));

        return [.. answer.RootElement.GetProperty(list).EnumerateArray()
            .Select(entry => entry.GetProperty(name).GetString()!)];
    }

    // The state of the answer inside the host's response: a call answers the tick it read at and the state
    // the world's own writer wrote at that boundary.
    private static string TheStateIn(string answered)
    {
        using var response = JsonDocument.Parse(answered);

        return response.RootElement.GetProperty("result").GetProperty("state").GetRawText();
    }

    private static string TheDescriptionOfTheQueryArgument(string listed)
    {
        using var methods = JsonDocument.Parse(listed);

        return methods.RootElement.GetProperty("methods")
            .EnumerateArray()
            .First(method => Named(method, ServedMethods.Query.Name))
            .GetProperty("takes")
            .EnumerateArray()
            .First(argument => Named(argument, ServedArguments.StateToQuery.Name))
            .GetProperty("means")
            .GetString()!;
    }

    private static bool Named(JsonElement listed, string name) =>
        string.Equals(listed.GetProperty("name").GetString(), name, StringComparison.Ordinal);

    private string[] TheQueryOf(string query) => ["call", "world:query", "--query", query, "--runs", _runs.Path];

    private int StopAndWaitFor(Serving serving)
    {
        var stopped = TheBinary(["call", "host:stop", "--runs", _runs.Path], out _, out var error);
        Assert.That(stopped, Is.EqualTo(Ok), error);

        return serving.WaitForItToEnd();
    }

    private Serving StartServing(string scenario) => Serving.Start(
        ["serve", scenario, "--runs", _runs.Path, "--threads", OneThread], _runs, new FakeClock(Now), TheModules);

    private static int TheBinary(string[] args, out string output, out string error)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(args, written, problems, new FakeClock(Now), TheModules);
        output = written.ToString();
        error = problems.ToString();

        return exitCode;
    }

    // The stand-in mod's own module beside the engine's, as a game's composition code lists them: the mod
    // brings the catalogue, its listing store, its tunable and its view.
    private static ModuleCatalog TheModules =>
        new(() => new SampleModule(), () => new CatalogueModule(), () => new EngineDefsModule());

    private static string TheCatalogueWorld =>
        $$"""
        {
          "formatVersion": 3,
          "name": "test:served-views",
          "packs": [{{Named(BasePack.Folder)}}],
          "modules": [
            { "id": "sample:base", "version": "1.0.0" },
            { "id": "{{CatalogueModule.Named}}", "version": "1.0.0" },
            { "id": "engine:defs", "version": "1.0.0" }
          ],
          "seed": 5,
          "ticks": 2,
          "assertions": []
        }
        """;

    private static string Named(string pack) =>
        FormattableString.Invariant($"\"{pack.Replace('\\', '/')}\"");
}
