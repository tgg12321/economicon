// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

[Category("Slow")]
public class UnknownSimTierTests
{
    // Nothing in this file breaks a rule: only the project's tier is wrong.
    private const string BreaksNoRule = """
        // SPDX-License-Identifier: AGPL-3.0-only

        namespace Scratch;

        /// <summary>Breaks no rule, so the only error is the tier the project names.</summary>
        public static class Fixture
        {
            public static int Twice(int value) => value * 2;
        }

        """;

    // The tier stamp is emitted as SimTier.<tier> (quality/Economicon.props), so the compiler rejects a tier
    // that is not a member of the enum.
    private static readonly string[] OnlyTheMissingEnumMemberError = ["CS0117"];

    [Test]
    public async Task Build_OfAProjectWithAnUnknownSimTier_FailsWithOnlyCS0117NamingSimTierAndTheValue()
    {
        using var folder = ScratchFolder.Create();
        var project = FixtureProject.Write(folder, simTier: "X", BreaksNoRule);

        var build = await DotnetBuild.RunAsync(project, FixtureProject.BuildTimeout);

        Assert.Multiple(() =>
        {
            Assert.That(build.ExitCode, Is.Not.Zero, build.Output);
            Assert.That(build.Errors.Select(error => error.Code), Is.EqualTo(OnlyTheMissingEnumMemberError), build.Output);
            Assert.That(build.Errors.Select(error => error.Message), Has.All.Contains("'SimTier'").And.All.Contains("'X'"));
        });
    }
}
