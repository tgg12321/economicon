// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// ECON0101 reaches a real build through the shared settings, not only the in-memory compilations of
/// Economicon.Analyzers.Tests: a project that sets a tier gets the rule from quality/Economicon.props without
/// naming it, which is what a game or a mod does.
/// </summary>
[Category("Slow")]
public class UnorderedEnumerationBuildTests
{
    // A dictionary walked through, and its keys handed to a call that walks them: the two forms a mod is
    // most likely to write.
    // A dictionary walked through, and its keys handed to a call that walks them: the two forms a mod is
    // most likely to write. The dictionary is a local rather than a parameter so that the repo's existing
    // rules (MA0016, which asks a public signature for an abstraction) have nothing to say about the source
    // and the build fails for this rule alone.
    private const string WalksADictionary = """
        // SPDX-License-Identifier: AGPL-3.0-only

        namespace Scratch;

        /// <summary>Sums holdings in the order a hash table happens to hold them, which a mod must not.</summary>
        public static class Fixture
        {
            public static long Total()
            {
                var holdings = new Dictionary<long, long> { [1] = 2 };
                long total = 0;
                foreach (var holding in holdings)
                {
                    total += holding.Value;
                }

                return total;
            }

            public static long Longest()
            {
                var holdings = new Dictionary<long, long> { [1] = 2 };

                return holdings.Keys.Select(good => good + 1).First();
            }
        }

        """;

    [Test]
    public async Task Build_OfATierLProjectThatWalksADictionary_FailsWithECON0101()
    {
        using var folder = ScratchFolder.Create();
        var project = FixtureProject.Write(folder, simTier: "L", WalksADictionary);

        var build = await DotnetBuild.RunAsync(project, FixtureProject.BuildTimeout);

        Assert.Multiple(() =>
        {
            Assert.That(build.ExitCode, Is.Not.Zero, build.Output);
            Assert.That(build.Errors.Select(error => error.Code), Has.Member("ECON0101"), build.Output);
            Assert.That(
                build.Errors.Select(error => error.Message),
                Has.Some.Contains("A Dictionary<long, long> is enumerated"));
            Assert.That(
                build.Errors.Select(error => error.Message),
                Has.Some.Contains(
                    "The Keys collection of a Dictionary<long, long> is handed to 'Select' to be "
                    + "enumerated"));
        });
    }

    [Test]
    public async Task Build_OfAProjectWithNoTierAndTheSameSource_Succeeds()
    {
        using var folder = ScratchFolder.Create();
        var project = FixtureProject.Write(folder, simTier: null, WalksADictionary);

        var build = await DotnetBuild.RunAsync(project, FixtureProject.BuildTimeout);

        Assert.That(build.ExitCode, Is.Zero, build.Output);
    }
}
