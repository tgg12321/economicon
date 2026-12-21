// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Xml.Linq;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The macOS build server draws only from a program's main thread, where no test runs, so its gate is given a
/// solution filter that leaves the tests that need a GPU device out (work/m4-gpu-spike, question 3). These
/// hold the filter to exactly that, and a gate started by a test to the same filter.
/// </summary>
public class GateSolutionTests
{
    private const string MacGateFilter = ".github/macos-gate.slnf";

    private static readonly string[] TestsThatNeedAGpuDevice =
    [
        "tests/Economicon.Platform.Tests/Economicon.Platform.Tests.csproj",
        "tests/Economicon.Host.Tests/Economicon.Host.Tests.csproj",
        "tests/Economicon.Render.Tests/Economicon.Render.Tests.csproj",
        "tests/Economicon.RenderSmoke.Tests/Economicon.RenderSmoke.Tests.csproj",
        "tests/Economicon.Cli.Rendering.Tests/Economicon.Cli.Rendering.Tests.csproj",
        "tests/Economicon.UI.Rendering.Tests/Economicon.UI.Rendering.Tests.csproj",
        "tests/TestMod.Presentation.Tests/TestMod.Presentation.Tests.csproj",
    ];

    [Test]
    public void MacGateFilter_HoldsEveryProjectOfTheSolution_ButTheTestsThatNeedAGpuDevice()
    {
        var solution = XDocument.Load(Path.Combine(Worktree.Root, "Economicon.slnx"))
            .Descendants("Project")
            .Select(project => project.Attribute("Path")?.Value);

        Assert.That(ProjectsOfTheMacGateFilter(), Is.EquivalentTo(solution.Except(TestsThatNeedAGpuDevice, StringComparer.Ordinal)));
    }

    [Test]
    public void MacGateFilter_FiltersTheSolutionAtTheRepoRoot()
    {
        using var filter = JsonDocument.Parse(File.ReadAllText(Path.Combine(Worktree.Root, MacGateFilter)));

        var solution = filter.RootElement.GetProperty("solution").GetProperty("path").GetString();

        Assert.That(solution, Is.EqualTo("../Economicon.slnx"));
    }

    [TestCase(null)]
    [TestCase("")]
    public void CheckArguments_WithNoSolutionNamed_RunTheGateOnTheSolutionItFinds(string? solution)
    {
        var arguments = GateSolution.CheckArguments("/copy", solution);

        Assert.That(arguments, Is.EqualTo(["-NoProfile", "-File", Path.Combine("/copy", "scripts/check.ps1")]));
    }

    [Test]
    public void CheckArguments_WithASolutionNamed_RunTheGateOnThatFileFromTheFolderTheGateRunsIn()
    {
        var arguments = GateSolution.CheckArguments("/copy", MacGateFilter);

        Assert.That(arguments, Is.EqualTo(
        [
            "-NoProfile", "-File", Path.Combine("/copy", "scripts/check.ps1"), "-Solution", MacGateFilter,
        ]));
    }

    private static List<string?> ProjectsOfTheMacGateFilter()
    {
        using var filter = JsonDocument.Parse(File.ReadAllText(Path.Combine(Worktree.Root, MacGateFilter)));
        return [.. filter.RootElement.GetProperty("solution").GetProperty("projects").EnumerateArray()
            .Select(project => project.GetString())];
    }
}
