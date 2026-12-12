// SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Session;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The rules that keep presentation apart (design section 3): nothing headless reaches it, it is never a
/// simulation assembly, the library it adopts stays behind engine types, and it keeps no statics. They hold
/// for the stand-in mod's two halves as they do for the engine's: a later child adds its presentation
/// project to <see cref="PresentationProjects"/> and is held to the same rules.
/// </summary>
public class PresentationArchitectureTests
{
    // Each presentation project by its folder from the repo root, which is also the name of the assembly it
    // builds. testmods/TestMod.Presentation is the stand-in mod's own presentation side
    // (work/m4-publication/progress.md, T6).
    private static readonly string[] PresentationProjects =
    [
        "src/Economicon.Platform",
        "src/Economicon.Render",
        "testmods/TestMod.Presentation",
    ];

    private static readonly string[] PresentationAssemblies =
        [.. PresentationProjects.Select(project => project.Split('/')[^1])];

    // The engine's own presentation projects. The stand-in mod's presentation side is left out of the rule on
    // sim state alone: it reads the publications its own simulation side registers, so it references
    // Economicon.Sim by design (testmods/TestMod.Presentation/TestMod.Presentation.csproj).
    private static readonly string[] EnginePresentationAssemblies =
        [.. PresentationProjects.Where(project => project.StartsWith("src/", StringComparison.Ordinal))
            .Select(project => project.Split('/')[^1])];

    // The projects that hold a world's state, decide the order its commands apply in or carry them: input
    // reaches the sim only as a command through a session (principle 5, design section 4.7), so presentation
    // reaches none of them and nothing on its side of that seam can name the world or its stores.
    private static readonly string[] AssembliesThatWriteOrOrderSimState =
        ["Economicon.Sim", "Economicon.Session", "Economicon.Net", "Economicon.Persistence"];

    [TestCase("src/Economicon.Core/Economicon.Core.csproj")]
    [TestCase("src/Economicon.Sim/Economicon.Sim.csproj")]
    [TestCase("src/Economicon.Testing/Economicon.Testing.csproj")]
    [TestCase("testmods/TestMod/TestMod.csproj")]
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
        [
            "Economicon.Render",
            "Economicon.Platform",
            "Economicon.Core",
            "Economicon.Content",
            "Economicon.Testing",
        ]));
    }

    /// <summary>
    /// A presentation project reaches no project that writes or orders sim state, so a type of it cannot
    /// name the world or one of its stores however the code is written. What a bound action gives the sim is
    /// a command, and it crosses a seam the host wires (<see cref="CommandSubmission"/>).
    /// </summary>
    [TestCaseSource(nameof(EnginePresentationAssemblies))]
    public void PresentationProject_ReachesNoProjectThatWritesOrOrdersSimState(string assembly)
    {
        var reached = ProjectReferences.ReachedFrom(
            Path.Combine(Worktree.Root, $"src/{assembly}/{assembly}.csproj"));

        Assert.That(reached.Intersect(AssembliesThatWriteOrOrderSimState, StringComparer.Ordinal), Is.Empty);
    }

    /// <summary>
    /// What the submission presentation hands a command to takes is what the session's own submit takes
    /// after the player slot the host owns: a command type and the payload bytes. The glue can give the
    /// session a command and nothing else.
    /// </summary>
    [Test]
    public void TheSubmissionABoundActionsCommandCrosses_TakesWhatTheSessionsOwnSubmitTakes()
    {
        var crossed = typeof(CommandSubmission).GetMethod(nameof(CommandSubmission.Invoke))!.GetParameters();
        var submit = typeof(PlaySession).GetMethod(nameof(PlaySession.Submit))!.GetParameters();

        Assert.That(
            crossed.Select(parameter => parameter.ParameterType),
            Is.EqualTo(submit.Skip(1).Select(parameter => parameter.ParameterType)).AsCollection);
    }

    [TestCaseSource(nameof(PresentationAssemblies))]
    public void PresentationAssembly_CarriesNoSimTierStamp(string assembly)
    {
        var presentation = Assembly.Load(new AssemblyName(assembly));

        Assert.That(presentation.GetCustomAttribute<SimAssemblyAttribute>(), Is.Null);
    }

    [TestCaseSource(nameof(PresentationProjects))]
    public void PresentationAssembly_NamesNoSdlTypeInItsDeclaredPublicApi(string project)
    {
        var declared = PresentationAssembly.DeclaredPublicApi(project);

        Assert.That(declared, Has.None.Match(PresentationAssembly.SdlTypeName));
    }

    [TestCaseSource(nameof(PresentationAssemblies))]
    public void PresentationAssembly_HasNoStaticFieldOfItsOwn(string assembly)
    {
        Assert.That(PresentationAssembly.StaticFields(assembly), Is.Empty);
    }
}
