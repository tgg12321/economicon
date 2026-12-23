// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// Every scenario file this repository ships, over all of them at once. Each file also has its own run test
/// that pins its report; what no single one of those can show is that a change to how a claim names state
/// left every shipped file meaning exactly what it did - the same state, written the same way in a report.
/// </summary>
public class CommittedScenarioTests
{
    // The files themselves, not a count: a scenario added or renamed shows up here, and is then covered by
    // the claim test below.
    private static readonly string[] TheShippedScenarios =
    [
        "autosave-load.json",
        "core-load.json",
        "desync-component.json",
        "desync-off.json",
        "desync-table.json",
        "diag-load.json",
        "dispatch.json",
        "idle-mod.json",
        "idle-restart.json",
        "pack-and-mod.json",
        "pack-load.json",
        "pack-mod-load.json",
        "sample-scene-modded.json",
        "sample-scene.json",
        "stockroom.json",
        "turn-order.json",
    ];

    [Test]
    public void TheCommittedScenarios_AreTheOnesTheEngineAndTheTestModShip() =>
        Assert.That(
            NamesOf(EveryCommittedScenario()),
            Is.EqualTo(TheShippedScenarios),
            "a scenario was added, renamed or no longer published beside the binary");

    /// <summary>
    /// A claim of a shipped file names one field, and reads back as the text the file wrote: a report's
    /// <c>select</c> is that text, so a run of any of these files reports what it always did.
    /// </summary>
    [TestCaseSource(nameof(EveryCommittedScenario))]
    public void ClaimsOfACommittedScenario_NameOneFieldEach_AndReadBackAsTheirOwnText(string path)
    {
        var scenario = ScenarioFile.ReadFrom(path);

        var claims = QueriesOf(scenario);

        Assert.Multiple(() =>
        {
            Assert.That(TextsOf(claims), Is.EqualTo(SelectsWrittenIn(path)));
            Assert.That(ShapesOf(claims), Is.All.EqualTo(StateQueryShape.Field));
        });
    }

    private static string[] EveryCommittedScenario() =>
    [
        .. Directory
            .EnumerateFiles(AppContext.BaseDirectory, "*.json", SearchOption.AllDirectories)
            .Where(path => string.Equals(
                Path.GetFileName(Path.GetDirectoryName(path)), "scenarios", StringComparison.Ordinal))
            .OrderBy(path => path, StringComparer.Ordinal),
    ];

    private static string[] NamesOf(string[] paths) =>
        [.. paths.Select(Path.GetFileName).OrderBy(name => name, StringComparer.Ordinal)!];

    private static StateQuery[] QueriesOf(ScenarioFile scenario) =>
        [.. scenario.Assertions.Where(claim => claim.Select.HasValue).Select(claim => claim.Select!.Value)];

    private static string[] TextsOf(StateQuery[] queries) => [.. queries.Select(query => query.ToString())];

    private static StateQueryShape[] ShapesOf(StateQuery[] queries) => [.. queries.Select(query => query.Shape)];

    // What the file itself says, read without the scenario format, so the comparison is with the committed
    // text and not with what reading it produced.
    private static string[] SelectsWrittenIn(string path)
    {
        using var file = JsonDocument.Parse(File.ReadAllBytes(path));
        return !file.RootElement.TryGetProperty("assertions", out var assertions)
            ? []
            : [.. assertions.EnumerateArray()
                .Where(claim => claim.TryGetProperty("select", out _))
                .Select(claim => claim.GetProperty("select").GetString()!)];
    }
}
