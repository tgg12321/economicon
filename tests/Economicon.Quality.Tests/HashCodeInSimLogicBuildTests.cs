// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// ECON0104 reaches a real build through the shared settings, not only the in-memory compilations of
/// Economicon.Analyzers.Tests: a project that sets a tier gets the rule from quality/Economicon.props without
/// naming it, which is what a game or a mod does.
/// </summary>
[Category("Slow")]
public class HashCodeInSimLogicBuildTests
{
    // The hash of a string, which the framework documents as differing between two runs of the same program.
    // The repo's existing MA0021 fires on this source as well, and its advice - hash through an explicit
    // StringComparer - is reported by ECON0104 too: a comparer's hash of a string carries the same per-process
    // seed. So the build is asserted to hold ECON0104, not to hold it alone.
    private const string HashesAString = """
        // SPDX-License-Identifier: AGPL-3.0-only

        namespace Scratch;

        /// <summary>Buckets goods by the hash of their name, which simulation logic must not do.</summary>
        public static class Fixture
        {
            public static int Bucket(string good) => good.GetHashCode();
        }

        """;

    [Test]
    public async Task Build_OfATierLProjectThatHashesAString_FailsWithECON0104()
    {
        using var folder = ScratchFolder.Create();
        var project = FixtureProject.Write(folder, simTier: "L", HashesAString);

        var build = await DotnetBuild.RunAsync(project, FixtureProject.BuildTimeout);

        Assert.Multiple(() =>
        {
            Assert.That(build.ExitCode, Is.Not.Zero, build.Output);
            Assert.That(build.Errors.Select(error => error.Code), Has.Member("ECON0104"), build.Output);
            Assert.That(
                build.Errors.Select(error => error.Message),
                Has.Some.Contains("The hash code of a string is taken"));
        });
    }
}
