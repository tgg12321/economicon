// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

[Category("Slow")]
public class SimBannedCallTests
{
    // DateTime.Now is listed in quality/BannedSymbols.Sim.txt. Nothing else in this file breaks a rule.
    private const string ReadsTheWallClock = """
        // SPDX-License-Identifier: AGPL-3.0-only

        namespace Scratch;

        /// <summary>Reads the wall clock, which a simulation assembly must not do.</summary>
        public static class Fixture
        {
            public static DateTime ReadWallClock() => DateTime.Now;
        }

        """;

    // These builds take about 2 s; a minute means something is stuck.
    private static readonly TimeSpan BuildTimeout = TimeSpan.FromMinutes(1);

    private static readonly string[] OnlyTheBannedSymbolError = ["RS0030"];

    [Test]
    public async Task Build_OfATierLProjectCallingASimBannedSymbol_FailsWithOnlyRS0030NamingTheSymbol()
    {
        using var folder = ScratchFolder.Create();
        var project = FixtureProject.Write(folder, simTier: "L", ReadsTheWallClock);

        var build = await DotnetBuild.RunAsync(project, BuildTimeout);

        Assert.Multiple(() =>
        {
            Assert.That(build.ExitCode, Is.Not.Zero, build.Output);
            Assert.That(build.Errors.Select(error => error.Code), Is.EqualTo(OnlyTheBannedSymbolError), build.Output);
            Assert.That(build.Errors.Select(error => error.Message), Has.All.Contains("'DateTime.Now'"));
        });
    }

    [Test]
    public async Task Build_OfAProjectWithNoTierAndTheSameSource_Succeeds()
    {
        using var folder = ScratchFolder.Create();
        var project = FixtureProject.Write(folder, simTier: null, ReadsTheWallClock);

        var build = await DotnetBuild.RunAsync(project, BuildTimeout);

        Assert.Multiple(() =>
        {
            Assert.That(build.ExitCode, Is.Zero, build.Output);
            Assert.That(build.Errors, Is.Empty);
        });
    }
}
