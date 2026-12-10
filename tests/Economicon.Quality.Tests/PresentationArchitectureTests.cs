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
    [TestCase("src/Economicon.Cli/Economicon.Cli.csproj")]
    [TestCase("benchmarks/Economicon.Benchmarks/Economicon.Benchmarks.csproj")]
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

        // Economicon.Platform and Economicon.Core are reached only through Economicon.Render, which draws on
        // the one's GPU device and writes to the other's structured log; the allocation helper directly.
        Assert.That(reached, Is.EquivalentTo([.. PresentationAssemblies, "Economicon.Core", "Economicon.Testing"]));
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
