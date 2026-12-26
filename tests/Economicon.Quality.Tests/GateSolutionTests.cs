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
    private const string CliGateFilter = ".github/gate-cli.slnf";
    private const string ValuesGateFilter = ".github/gate-values.slnf";
    private const string RestGateFilter = ".github/gate-rest.slnf";

    private static readonly string[] TestsThatNeedAGpuDevice =
    [
        "tests/Economicon.Platform.Tests/Economicon.Platform.Tests.csproj",
        "tests/Economicon.Host.Tests/Economicon.Host.Tests.csproj",
        "tests/Economicon.Render.Tests/Economicon.Render.Tests.csproj",
        "tests/Economicon.RenderSmoke.Tests/Economicon.RenderSmoke.Tests.csproj",
        "tests/Economicon.Cli.Rendering.Tests/Economicon.Cli.Rendering.Tests.csproj",
        "tests/Economicon.UI.Rendering.Tests/Economicon.UI.Rendering.Tests.csproj",
        "tests/Economicon.DevTools.Tests/Economicon.DevTools.Tests.csproj",
        "tests/Economicon.Moments.Tests/Economicon.Moments.Tests.csproj",
        "tests/TestMod.Presentation.Tests/TestMod.Presentation.Tests.csproj",
        "tests/SampleScene.Control.Tests/SampleScene.Control.Tests.csproj",
        "tests/IdleGame.Rendering.Tests/IdleGame.Rendering.Tests.csproj",
        "tests/SampleScene.Run.WithoutTheTools.Tests/SampleScene.Run.WithoutTheTools.Tests.csproj",
        "tests/SampleScene.Run.WithTheModeOff.Tests/SampleScene.Run.WithTheModeOff.Tests.csproj",
    ];

    [Test]
    public void MacGateFilter_HoldsEveryProjectOfTheSolution_ButTheTestsThatNeedAGpuDevice()
    {
        var solution = ProjectsOfTheSolution();

        Assert.That(ProjectsOf(MacGateFilter), Is.EquivalentTo(solution.Except(TestsThatNeedAGpuDevice, StringComparer.Ordinal)));
    }

    // A test project in no filter would run on no Windows or Linux machine with every job green; one in two of them
    // is paid for twice. The projects under test are in all three, so each part builds with nothing left out.
    [Test]
    public void SplitGateFilters_TogetherHoldEveryProjectOfTheSolution_AndNoTestProjectTwice()
    {
        var solution = ProjectsOfTheSolution();
        List<string?>[] parts = [ProjectsOf(CliGateFilter), ProjectsOf(ValuesGateFilter), ProjectsOf(RestGateFilter)];

        Assert.Multiple(() =>
        {
            Assert.That(parts.SelectMany(part => part).Distinct(StringComparer.Ordinal), Is.EquivalentTo(solution));
            Assert.That(parts.SelectMany(part => part).Where(IsATestProject), Is.Unique);
            Assert.That(parts, Has.All.Matches<List<string?>>(part => part is not null && part.Exists(IsATestProject)));
        });
    }

    [TestCase(MacGateFilter)]
    [TestCase(CliGateFilter)]
    [TestCase(ValuesGateFilter)]
    [TestCase(RestGateFilter)]
    public void GateFilter_FiltersTheSolutionAtTheRepoRoot(string file)
    {
        using var filter = JsonDocument.Parse(File.ReadAllText(Path.Combine(Worktree.Root, file)));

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

    private static bool IsATestProject(string? project) =>
        project is not null && project.StartsWith("tests/", StringComparison.Ordinal);

    private static List<string?> ProjectsOfTheSolution() =>
    [
        .. XDocument.Load(Path.Combine(Worktree.Root, "Economicon.slnx"))
            .Descendants("Project")
            .Select(project => project.Attribute("Path")?.Value),
    ];

    private static List<string?> ProjectsOf(string file)
    {
        using var filter = JsonDocument.Parse(File.ReadAllText(Path.Combine(Worktree.Root, file)));
        return [.. filter.RootElement.GetProperty("solution").GetProperty("projects").EnumerateArray()
            .Select(project => project.GetString())];
    }
}
