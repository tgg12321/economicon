// SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using Economicon.Core;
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

    [TestCase("src/Economicon.Core/Economicon.Core.csproj")]
    [TestCase("src/Economicon.Sim/Economicon.Sim.csproj")]
    [TestCase("src/Economicon.Testing/Economicon.Testing.csproj")]
    [TestCase("src/Economicon.Cli/Economicon.Cli.csproj")]
    [TestCase("benchmarks/Economicon.Benchmarks/Economicon.Benchmarks.csproj")]
    [TestCase("testmods/TestMod/TestMod.csproj")]
    public void HeadlessProject_ReferencesNoPresentationProject_DirectlyOrThroughAnother(string project)
    {
        var reached = ProjectReferences.ReachedFrom(Path.Combine(Worktree.Root, project));

        Assert.That(reached.Intersect(PresentationAssemblies, StringComparer.Ordinal), Is.Empty);
    }

    [Test]
    public void ProjectReferences_ReachedFromATestProject_IncludeWhatItsProjectReferencesInTurn()
    {
        var reached = ProjectReferences.ReachedFrom(
            Path.Combine(Worktree.Root, "tests/Economicon.Render.Tests/Economicon.Render.Tests.csproj"));

        // Economicon.Platform is reached only through Economicon.Render; the allocation helper directly.
        Assert.That(reached, Is.EquivalentTo(
        [
            "Economicon.Render",
            "Economicon.Platform",
            "Economicon.Testing",
        ]));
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
