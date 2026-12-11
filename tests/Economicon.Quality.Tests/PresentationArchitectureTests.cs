// SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The rules that keep presentation apart (design section 3): nothing headless reaches it, it is never a
/// simulation assembly, the libraries it adopts stay behind engine types, and it keeps no statics. A later
/// child adds its presentation project to <see cref="PresentationAssemblies"/> and is held to the same rules.
/// </summary>
public class PresentationArchitectureTests
{
    private static readonly string[] PresentationAssemblies =
        ["Economicon.Platform", "Economicon.Render", "Economicon.UI"];

    [TestCase("src/Economicon.Core/Economicon.Core.csproj")]
    [TestCase("src/Economicon.Content/Economicon.Content.csproj")]
    [TestCase("src/Economicon.Sim/Economicon.Sim.csproj")]
    [TestCase("src/Economicon.Testing/Economicon.Testing.csproj")]
    [TestCase("src/Economicon.Persistence/Economicon.Persistence.csproj")]
    [TestCase("src/Economicon.Net/Economicon.Net.csproj")]
    [TestCase("src/Economicon.Session/Economicon.Session.csproj")]
    [TestCase("testmods/TestMod/TestMod.csproj")]
    public void HeadlessProject_ReferencesNoPresentationProject_DirectlyOrThroughAnother(string project)
    {
        var reached = ProjectReferences.ReachedFrom(Path.Combine(Worktree.Root, project));

        Assert.That(reached.Intersect(PresentationAssemblies, StringComparer.Ordinal), Is.Empty);
    }

    // econ info names every engine assembly this build holds through a type it defines, presentation among
    // them, so the CLI - and the benchmark host that runs through it - cannot be free of presentation
    // altogether. What they may not reach is a project that opens a window or a GPU device: no verb of econ
    // draws. The task that draws text (work/m4-text/goal.md, *References*) puts Economicon.Render behind
    // Economicon.UI, and this case changes with it.
    [TestCase("src/Economicon.Cli/Economicon.Cli.csproj")]
    [TestCase("benchmarks/Economicon.Benchmarks/Economicon.Benchmarks.csproj")]
    public void AHost_OfThePresentationProjects_ReachesTheOneWhoseAssemblyEconInfoNamesAndNoOther(string project)
    {
        var reached = ProjectReferences.ReachedFrom(Path.Combine(Worktree.Root, project));

        Assert.That(reached.Intersect(PresentationAssemblies, StringComparer.Ordinal), Is.EqualTo(["Economicon.UI"]));
    }

    [Test]
    public void ProjectReferences_ReachedFromATestProject_IncludeWhatItsProjectReferencesInTurn()
    {
        var reached = ProjectReferences.ReachedFrom(
            Path.Combine(Worktree.Root, "tests/Economicon.Render.Tests/Economicon.Render.Tests.csproj"));

        // Economicon.Platform is reached only through Economicon.Render; the allocation helper directly.
        Assert.That(reached, Is.EquivalentTo(["Economicon.Platform", "Economicon.Render", "Economicon.Testing"]));
    }

    [TestCaseSource(nameof(PresentationAssemblies))]
    public void PresentationAssembly_CarriesNoSimTierStamp(string assembly)
    {
        var presentation = Assembly.Load(new AssemblyName(assembly));

        Assert.That(presentation.GetCustomAttribute<SimAssemblyAttribute>(), Is.Null);
    }

    [TestCaseSource(nameof(PresentationAssemblies))]
    public void PresentationAssembly_NamesNoAdoptedLibraryTypeInItsDeclaredPublicApi(string assembly)
    {
        var declared = PresentationAssembly.DeclaredPublicApi(assembly);

        Assert.That(declared, Has.None.Match(PresentationAssembly.AdoptedLibraryTypeName));
    }

    [TestCaseSource(nameof(PresentationAssemblies))]
    public void PresentationAssembly_HasNoStaticFieldOfItsOwn(string assembly)
    {
        Assert.That(PresentationAssembly.StaticFields(assembly), Is.Empty);
    }
}
