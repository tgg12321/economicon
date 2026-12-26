// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using Economicon.Sim;
using Economicon.Testing;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Cli.Tests;

/// <summary>
/// Reading a def of the world a serve is holding, which is how the content a reload put in use is seen
/// without the world being built again (goal.md, "Reach it through the control API"): the state query
/// answers out of the database the world is running on that tick, so the value it gives after a save is the
/// value the world's systems read, and a def the world does not hold is refused by name.
/// </summary>
public class ServedDefQueryTests
{
    private const int Ok = 0;

    private const int EngineError = 3;

    // Nothing here splits its work, so the served world is given the one thread that calls it.
    private const string OneThread = "1";

    // A def the base pack declares, and one no pack of the world declares.
    private const string TheThing = "def/sample:thing-001";
    private const string TheThingNoPackDeclares = "def/sample:thing-404";

    // Outside every page size a host answers at once, so the refusal has to name the range it does answer.
    private const string NoRowsAtAll = "0";

    private static readonly DateTimeOffset Now = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);

    private RunsFolder _runs = null!;

    [SetUp]
    public void MakeTheRunsFolder() => _runs = RunsFolder.Create();

    [TearDown]
    public void RemoveTheRunsFolder() => _runs.Dispose();

    [Test]
    public void Query_OfADefOfTheRunningWorld_AnswersTheFieldsItsGoldenHolds()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(TheSampleWorld));

        var queried = TheBinary(TheQueryOf(TheThing), out var answered, out var refused);
        var exitCode = StopAndWaitFor(serving);

        Assert.Multiple(() =>
        {
            Assert.That(queried, Is.EqualTo(Ok), refused);
            Assert.That(exitCode, Is.EqualTo(Ok), serving.Problems);
        });
        Golden.Verify(answered, "ServedDefJson");
    }

    [Test]
    public void Query_OfADefTheRunningWorldDoesNotHold_IsRefusedWithWhatItHolds()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(TheSampleWorld));

        var queried = TheBinary(TheQueryOf(TheThingNoPackDeclares), out var answered, out var refused);
        var exitCode = StopAndWaitFor(serving);

        Assert.Multiple(() =>
        {
            Assert.That(queried, Is.EqualTo(EngineError), answered);
            Assert.That(refused, Does.Contain("sample:thing-404"));
            Assert.That(exitCode, Is.EqualTo(Ok), serving.Problems);
        });
        Golden.Verify(answered, "ServedDefNotHeldJson");
    }

    // Bounded like every other list this host answers: a limit outside what it reads at once is refused with
    // the range, and the serve goes on answering.
    [Test]
    public void Query_ALimitOutsideWhatTheHostAnswers_IsRefusedWithItsRange()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(TheSampleWorld));

        var queried = TheBinary(
            [.. TheQueryOf(TheThing), "--limit", NoRowsAtAll], out _, out var refusedTheLimit);
        var stillThere = TheBinary(TheQueryOf(TheThing), out _, out var refused);
        var exitCode = StopAndWaitFor(serving);

        Assert.Multiple(() =>
        {
            Assert.That(queried, Is.EqualTo(EngineError), refusedTheLimit);
            Assert.That(refusedTheLimit, Does.Contain(NoRowsAtAll).And.Contain("1 to"));
            Assert.That(stillThere, Is.EqualTo(Ok), refused);
            Assert.That(exitCode, Is.EqualTo(Ok), serving.Problems);
        });
    }

    // A reader finds the def form the same way it finds any other: in the listing this binary prints of what
    // a served world answers and what each method takes.
    [Test]
    public void Call_WithNoMethod_SaysTheQueryItReadsCanNameADefOrTheIdTable()
    {
        var listed = TheBinary(["call", "--json"], out var printed, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(listed, Is.EqualTo(Ok), error);
            Assert.That(
                TheDescriptionOfTheQueryArgument(printed),
                Does.Contain(StateQuery.DefForm).And.Contain(StateQuery.IdsForm));
        });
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

    private static ModuleCatalog TheModules => new(() => new SampleModule(), () => new EngineDefsModule());

    // The base pack the engine ships, loaded the one way a pack is loaded.
    private static string TheSampleWorld =>
        $$"""
        {
          "formatVersion": 3,
          "name": "test:served-def",
          "packs": [{{Named(BasePack.Folder)}}],
          "modules": [
            { "id": "sample:base", "version": "1.0.0" },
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
