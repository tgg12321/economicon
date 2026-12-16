// SPDX-License-Identifier: AGPL-3.0-only

using System.Xml.Linq;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// Decimal numbers reached the engine's stores as raw bits, matched by their type code, so no lockstep
/// assembly has to name a <c>float</c> or a <c>double</c> (work/m2-tier-a-stores/goal.md). This pins the
/// price of that: Economicon.Core and Economicon.Sim still build at tier L, with nothing in their sources or
/// in the settings every project builds under that turns ECON0100 off or down. That the rule still fails a
/// real build is <see cref="FloatingPointInTierLBuildTests"/>; this is that it still reaches these two.
/// </summary>
public class TierLEngineKeepsTheFloatingPointRuleTests
{
    // Every way a rule is taken off a file or a project: a pragma (which silences an analyzer error too, and
    // with no ID silences every rule), an attribute, or a project property. None of the four appears in
    // either project today; a comment that names ECON0100 to explain a type code is not one of them.
    private static readonly string[] WaysToSuppressARule =
        ["#pragma warning disable", "SuppressMessage", "<NoWarn", "<WarningsNotAsErrors"];

    // Where an analyzer setting lives: the two root files, and the shared folder every project imports
    // through them. A severity for ECON0100 or for the whole Determinism category would be in one of these.
    private static readonly string[] RootSettingsFiles = [".editorconfig", "Directory.Build.props"];

    private static readonly string[] WaysToChangeTheRule = ["ECON0100", "category-Determinism"];

    private static readonly string[] TheLockstepTier = ["L"];

    private const string SharedSettingsFolder = "quality";

    [TestCase("Economicon.Core")]
    [TestCase("Economicon.Sim")]
    public void ProjectFile_OfAnEngineProjectHoldingLockstepState_SetsTheLockstepTier(string project)
    {
        var file = XDocument.Load(Path.Combine(Worktree.Root, "src", project, $"{project}.csproj"));

        Assert.That(file.Descendants("EconomiconSimTier").Select(tier => tier.Value), Is.EqualTo(TheLockstepTier));
    }

    [TestCase("Economicon.Core")]
    [TestCase("Economicon.Sim")]
    public void Sources_OfAnEngineProjectHoldingLockstepState_SuppressNoRule(string project)
    {
        var sources = EngineSources.Of(project).Append($"src/{project}/{project}.csproj");

        var suppressions = LinesHolding(sources, WaysToSuppressARule);

        Assert.That(
            suppressions,
            Is.Empty,
            $"A rule is suppressed in {project}:{Environment.NewLine}{string.Join(Environment.NewLine, suppressions)}");
    }

    [Test]
    public void Settings_EveryProjectBuildsUnder_LeaveTheFloatingPointRuleAtItsOwnSeverity()
    {
        var changes = LinesHolding(SettingsFiles(), WaysToChangeTheRule);

        Assert.That(
            changes,
            Is.Empty,
            $"The floating-point rule is configured:{Environment.NewLine}{string.Join(Environment.NewLine, changes)}");
    }

    [Test]
    public void DeterminismRules_AreDescribedToTheCompiler_AsErrorsThatAreOnByDefault()
    {
        var describe = EngineSources.Text("src/Economicon.Analyzers/DeterminismRule.cs");

        Assert.That(describe, Does.Contain("DiagnosticSeverity.Error").And.Contain("isEnabledByDefault: true"));
    }

    private static IReadOnlyList<string> LinesHolding(IEnumerable<string> files, string[] wanted) =>
        [.. files
            .SelectMany(file => File.ReadLines(Path.Combine(Worktree.Root, file))
                .Select((text, index) => $"{file}:{index + 1}: {text.Trim()}")
                .Where(line => wanted.Any(want => line.Contains(want, StringComparison.Ordinal))))];

    private static IEnumerable<string> SettingsFiles() =>
        RootSettingsFiles.Concat(
            Directory.EnumerateFiles(Path.Combine(Worktree.Root, SharedSettingsFolder))
                .Select(file => $"{SharedSettingsFolder}/{Path.GetFileName(file)}")
                .Order(StringComparer.Ordinal));
}
