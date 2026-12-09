// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// All six determinism rules of design section 5 reach a real build together, through the shared settings
/// alone: one tier L project that breaks every one of them fails with all six IDs, and the same source in a
/// project that sets no tier builds clean, because the rules are simulation code's and nobody else's.
/// </summary>
[Category("Slow")]
public class EveryDeterminismRuleBuildTests
{
    // One breach per rule, in the order the IDs run: a double in tier L arithmetic (ECON0100), a dictionary
    // walked through (ECON0101), a static field that can be reassigned (ECON0102), an await (ECON0103), a
    // object hashed (ECON0104) and a culture named (ECON0105). Nothing here breaks any other rule of the
    // repo, which is what lets the same source build clean with no tier: an object is hashed rather than a
    // string because the repo's own MA0021 asks a string for an explicit comparer in every project, tier or
    // no tier, and then the clean build would not be clean for a reason that is not this test's.
    private const string BreaksEveryDeterminismRule = """
        // SPDX-License-Identifier: AGPL-3.0-only

        namespace Scratch;

        /// <summary>Breaks all six determinism rules, which a tier L build must not accept.</summary>
        public static class Fixture
        {
            private static long _settled;

            public static long Settle(long amount)
            {
                _settled += amount;

                return _settled;
            }

            public static double Scaled(long amount) => amount * 1.5;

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

            public static async Task<long> Later(long amount)
            {
                await Task.Yield();

                return amount;
            }

            public static int Hashed(object thing) => thing.GetHashCode();

            public static string Language() => System.Globalization.CultureInfo.CurrentCulture.Name;
        }

        """;

    private static readonly string[] AllSixRules =
        ["ECON0100", "ECON0101", "ECON0102", "ECON0103", "ECON0104", "ECON0105"];

    [Test]
    public async Task Build_OfATierLProjectThatBreaksEveryDeterminismRule_FailsWithAllSixIds()
    {
        using var folder = ScratchFolder.Create();
        var project = FixtureProject.Write(folder, simTier: "L", BreaksEveryDeterminismRule);

        var build = await DotnetBuild.RunAsync(project, FixtureProject.BuildTimeout);

        Assert.Multiple(() =>
        {
            Assert.That(build.ExitCode, Is.Not.Zero, build.Output);
            Assert.That(
                build.Errors.Select(error => error.Code).Distinct(StringComparer.Ordinal),
                Is.SupersetOf(AllSixRules),
                build.Output);
        });
    }

    [Test]
    public async Task Build_OfAProjectWithNoTierAndTheSameSource_Succeeds()
    {
        using var folder = ScratchFolder.Create();
        var project = FixtureProject.Write(folder, simTier: null, BreaksEveryDeterminismRule);

        var build = await DotnetBuild.RunAsync(project, FixtureProject.BuildTimeout);

        Assert.That(build.ExitCode, Is.Zero, build.Output);
    }
}
