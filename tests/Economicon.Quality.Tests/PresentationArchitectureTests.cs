// SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The rules that keep presentation apart (design section 3): nothing headless reaches it, it is never a
/// simulation assembly, the library it adopts stays behind engine types, and it keeps no statics. A later
/// child adds its presentation project to <see cref="PresentationAssemblies"/> and is held to the same rules.
/// </summary>
public class PresentationArchitectureTests
{
    private static readonly string[] PresentationAssemblies = ["Economicon.Platform", "Economicon.Render"];

    [TestCase("src/Economicon.Core/Economicon.Core.csproj")]
    [TestCase("src/Economicon.Sim/Economicon.Sim.csproj")]
    [TestCase("src/Economicon.Testing/Economicon.Testing.csproj")]
    public void HeadlessProject_ReferencesNoPresentationProject_DirectlyOrThroughAnother(string project)
    {
        var reached = ProjectReferences.ReachedFrom(Path.Combine(Worktree.Root, project));

        Assert.That(reached.Intersect(PresentationAssemblies, StringComparer.Ordinal), Is.Empty);
    }

    /// <summary>
    /// econ is the one program that reaches presentation: it runs the presentation bench suite, whose
    /// scenarios open a window and pump input (<c>PresentationSuite</c>). It still starts no SDL in a verb
    /// that does not render, which <c>SdlStaysUnloadedTests</c> shows by reading the loaded native modules.
    /// </summary>
    [Test]
    public void Econ_ReachesPresentation_ForThePresentationBenchSuiteItRuns()
    {
        var reached = ProjectReferences.ReachedFrom(
            Path.Combine(Worktree.Root, "src/Economicon.Cli/Economicon.Cli.csproj"));

        Assert.That(reached, Contains.Item("Economicon.Platform"));
    }

    /// <summary>
    /// The benchmark program reaches presentation only the way econ does, through econ: it runs the engine's
    /// own loads against BenchmarkDotNet and names no window, input or drawing itself.
    /// </summary>
    [Test]
    public void TheBenchmarkProgram_ReachesPresentationOnlyThroughEcon()
    {
        var project = Path.Combine(
            Worktree.Root, "benchmarks/Economicon.Benchmarks/Economicon.Benchmarks.csproj");

        Assert.That(
            ProjectReferences.DirectlyFrom(project).Intersect(PresentationAssemblies, StringComparer.Ordinal),
            Is.Empty);
    }

    /// <summary>
    /// Every project in the repo that stamps a determinism tier, found by reading the project files: a tier L
    /// or A assembly is simulation code, which never reaches presentation (design section 5). A project a
    /// later goal stamps is held to the rule without being listed here.
    /// </summary>
    [TestCaseSource(nameof(SimTierProjects))]
    public void SimTierProject_ReferencesNoPresentationProject_DirectlyOrThroughAnother(string project)
    {
        var reached = ProjectReferences.ReachedFrom(project);

        Assert.That(reached.Intersect(PresentationAssemblies, StringComparer.Ordinal), Is.Empty);
    }

    // Every project of the repo that stamps a tier, so the rule above needs no list of its own.
    private static IEnumerable<string> SimTierProjects() =>
        Directory.EnumerateFiles(Worktree.Root, "*.csproj", SearchOption.AllDirectories)
            .Where(project => File.ReadAllText(project).Contains("<EconomiconSimTier>", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal);

    [Test]
    public void ProjectReferences_ReachedFromATestProject_IncludeWhatItsProjectReferencesInTurn()
    {
        var reached = ProjectReferences.ReachedFrom(
            Path.Combine(Worktree.Root, "tests/Economicon.Render.Tests/Economicon.Render.Tests.csproj"));

        // Economicon.Platform is reached only through Economicon.Render, and Economicon.Core and
        // Economicon.Content only through Economicon.Platform, which logs through the one and loads its
        // input bindings through the other; the allocation helper directly.
        Assert.That(reached, Is.EquivalentTo(
            [.. PresentationAssemblies, "Economicon.Core", "Economicon.Content", "Economicon.Testing"]));
    }

    [TestCaseSource(nameof(PresentationAssemblies))]
    public void PresentationAssembly_CarriesNoSimTierStamp(string assembly)
    {
        var presentation = Assembly.Load(new AssemblyName(assembly));

        Assert.That(presentation.GetCustomAttribute<SimAssemblyAttribute>(), Is.Null);
    }

    [TestCaseSource(nameof(PresentationAssemblies))]
    public void PresentationAssembly_NamesNoSdlTypeInItsDeclaredPublicApi(string assembly)
    {
        var declared = PresentationAssembly.DeclaredPublicApi(assembly);

        Assert.That(declared, Has.None.Match(PresentationAssembly.SdlTypeName));
    }

    [TestCaseSource(nameof(PresentationAssemblies))]
    public void PresentationAssembly_HasNoStaticFieldOfItsOwn(string assembly)
    {
        Assert.That(PresentationAssembly.StaticFields(assembly), Is.Empty);
    }
}
