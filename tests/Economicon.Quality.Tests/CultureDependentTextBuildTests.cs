// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// ECON0105 reaches a real build through the shared settings, not only the in-memory compilations of
/// Economicon.Analyzers.Tests: a project that sets a tier gets the rule from quality/Economicon.props without
/// naming it, which is what a game or a mod does.
/// </summary>
[Category("Slow")]
public class CultureDependentTextBuildTests
{
    // A number written and text searched by the machine's language. The repo's existing analyzers also ask
    // for a format provider on the first of them, so the build is asserted to hold ECON0105, not to hold it
    // alone.
    private const string WritesANumberByTheMachinesLanguage = """
        // SPDX-License-Identifier: AGPL-3.0-only

        namespace Scratch;

        /// <summary>Writes and searches text by the machine's language, which a mod must not.</summary>
        public static class Fixture
        {
            public static string Show(long amount) => amount.ToString();

            public static bool Owned(string text) => text.StartsWith("base");
        }

        """;

    [Test]
    public async Task Build_OfATierLProjectThatWritesANumberByTheMachinesLanguage_FailsWithECON0105()
    {
        using var folder = ScratchFolder.Create();
        var project = FixtureProject.Write(folder, simTier: "L", WritesANumberByTheMachinesLanguage);

        var build = await DotnetBuild.RunAsync(project, FixtureProject.BuildTimeout);

        Assert.Multiple(() =>
        {
            Assert.That(build.ExitCode, Is.Not.Zero, build.Output);
            Assert.That(build.Errors.Select(error => error.Code), Has.Member("ECON0105"), build.Output);
            Assert.That(
                build.Errors.Select(error => error.Message),
                Has.Some.Contains("'long.ToString()' is called without a culture"));
            Assert.That(
                build.Errors.Select(error => error.Message),
                Has.Some.Contains("'string.StartsWith(string)' compares text by a language's rules"));
        });
    }
}
