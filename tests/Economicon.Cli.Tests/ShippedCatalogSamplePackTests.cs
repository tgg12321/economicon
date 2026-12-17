// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Cli.Tests;

/// <summary>
/// The sample base pack through the binary the engine ships, with nothing handed in beside it: a scenario
/// naming the pack builds a world, the run keeps that world, and <c>econ inspect</c> prints a def of it by
/// <c>pack:name</c> (goal.md, "How the owner will check it", item 5). The pack's def types reach all of this
/// through its module in <see cref="ModuleCatalog.OfTheEngine"/>, which is the only way a def type enters a
/// run until the mod loader reads a pack's own assembly.
/// </summary>
public class ShippedCatalogSamplePackTests
{
    private const int Ok = 0;

    // Nothing here splits its work, so the run is given the one thread that calls it.
    private const string OneThread = "1";

    private const string TheSnapshot = "world.snapshot";

    // The def of the sample base pack that holds one of every kind of field, a reference to another def of
    // the pack among them.
    private const string TheThing = "def/sample:thing-002";

    private static readonly DateTimeOffset Now = new(2026, 12, 17, 11, 0, 0, TimeSpan.Zero);

    private RunsFolder _runs = null!;

    [SetUp]
    public void MakeTheRunsFolder() => _runs = RunsFolder.Create();

    [TearDown]
    public void RemoveTheRunsFolder() => _runs.Dispose();

    // The bug this catches: a shipped binary that cannot read the pack it ships beside, which would leave
    // the owner's own check of a def by name answered with a content fault instead of the def.
    [Test]
    public void Inspect_OfADefOfTheSamplePack_ThroughTheShippedBinary_PrintsItsFields()
    {
        using var scenarios = ScenarioFolder.Create();
        var ran = TheBinary(
            ["run", scenarios.Write(TheScenarioOfTheSamplePack), "--runs", _runs.Path, "--threads", OneThread, "--snapshot"],
            out _,
            out var failed);

        var inspected = TheBinary(
            ["inspect", ThePathOf(TheSnapshot), TheThing, "--json", "--pack", BasePack.Folder],
            out var printed,
            out var refused);

        using var answer = JsonDocument.Parse(printed);
        Assert.Multiple(() =>
        {
            Assert.That(ran, Is.EqualTo(Ok), failed);
            Assert.That(inspected, Is.EqualTo(Ok), refused);
            Assert.That(answer.RootElement.GetProperty("def").GetString(), Is.EqualTo("sample:thing-002"));
            Assert.That(TheFieldAt(answer.RootElement, 0).GetProperty("path").GetString(), Is.EqualTo("count"));
            Assert.That(TheFieldAt(answer.RootElement, 0).GetProperty("value").GetString(), Is.EqualTo("2"));
            Assert.That(
                TheFieldAt(answer.RootElement, 4).GetProperty("value").GetString(),
                Is.EqualTo("sample:thing-001"),
                "a reference printed as the name of the def it points at");
        });
    }

    private static JsonElement TheFieldAt(JsonElement answer, int at) => answer.GetProperty("fields")[at];

    private static string TheScenarioOfTheSamplePack =>
        $$"""
        {
          "formatVersion": 3,
          "name": "test:shipped-sample-pack",
          "packs": ["{{BasePack.Folder.Replace('\\', '/')}}"],
          "modules": [
            { "id": "sample:base", "version": "1.0.0" },
            { "id": "engine:defs", "version": "1.0.0" }
          ],
          "seed": 5,
          "ticks": 4,
          "assertions": []
        }
        """;

    private string ThePathOf(string file) => Path.Combine(_runs.Runs()[0], file);

    private static int TheBinary(string[] arguments, out string output, out string error)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(
            arguments, written, problems, new FakeClock(Now), ModuleCatalog.OfTheEngine);
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }
}
