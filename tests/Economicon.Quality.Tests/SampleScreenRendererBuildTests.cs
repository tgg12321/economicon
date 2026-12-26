// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The sample screen's own interface code draws through the engine's interface library and never through a
/// renderer of its own (work/m5-sample-screen/goal.md, <i>Only engine UI</i>). What
/// <see cref="PresentationArchitectureTests"/> asserts of the project file is asserted here of a real build:
/// the assembly builds as it is written, and does not once a renderer call is added to its source. A game's
/// own screens are written this way, so the same call does not compile there either.
/// </summary>
/// <remarks>
/// Slow, not fast: it builds one project of a copy of the worktree, twice (.claude/rules/tests.md). Both
/// builds are of one copy, so the failure below is the added call's doing and not a copy that never built.
/// Not parallel either: of the 20 quality fixtures that start a build, this is the one that builds a cold
/// project chain twice over a copy of the whole worktree, and beside the others on 32 workers it waited past
/// its timeout where it takes 33 s on its own. The timeout judges a build that is stuck, not the share of a
/// loaded PC it got, so the fixture runs on its own instead (.claude/rules/tests.md, performance.md).
/// </remarks>
[Category("Slow")]
[NonParallelizable]
public class SampleScreenRendererBuildTests
{
    // One renderer call, as a game's interface code would be tempted to write it: a pass of the renderer's
    // own enumeration, named in full from the assembly that holds it.
    private const string ARendererCall = """
        // SPDX-License-Identifier: AGPL-3.0-only

        namespace SampleScreen.Presentation;

        /// <summary>A renderer call in the sample screen's own interface code, which must not build.</summary>
        internal static class Tempted
        {
            public static int Pass() => (int)Economicon.Render.RenderPass.Ui;
        }

        """;

    // The compiler's answer to a type whose assembly the project does not reference.
    private static readonly string[] NoSuchNamespace = ["CS0234"];

    private const string Presentation = "samples/SampleScreen.Presentation";

    [Test]
    public async Task Build_OfTheSampleScreensInterfaceCode_FailsOnlyOnceARendererCallIsAddedToIt()
    {
        using var copy = await RepoCopy.CreateFilesOnlyAsync();
        var project = copy.PathOf(Path.Combine(Presentation, "SampleScreen.Presentation.csproj"));

        var asWritten = await DotnetBuild.RunAsync(project, FixtureProject.BuildTimeout);
        File.WriteAllText(copy.PathOf(Path.Combine(Presentation, "Tempted.cs")), ARendererCall);
        var tempted = await DotnetBuild.RunAsync(project, FixtureProject.BuildTimeout);

        Assert.Multiple(() =>
        {
            Assert.That(asWritten.ExitCode, Is.Zero, asWritten.Output);
            Assert.That(tempted.ExitCode, Is.Not.Zero, tempted.Output);
            Assert.That(
                tempted.Errors.Select(error => error.Code).Distinct(StringComparer.Ordinal),
                Is.EqualTo(NoSuchNamespace),
                tempted.Output);
            Assert.That(tempted.Errors.Select(error => error.Message), Has.Some.Contains("Render"));
        });
    }
}
