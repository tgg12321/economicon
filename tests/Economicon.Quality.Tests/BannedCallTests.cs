// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

[Category("Slow")]
public class BannedCallTests
{
    // GC.Collect is listed in quality/BannedSymbols.txt. Nothing else in this file breaks a rule.
    private const string ForcesGarbageCollection = """
        // SPDX-License-Identifier: AGPL-3.0-only

        namespace Scratch;

        /// <summary>Forces a garbage collection, which no assembly may do.</summary>
        public static class Fixture
        {
            public static void ForceGarbageCollection() => GC.Collect();
        }

        """;

    private static readonly string[] OnlyTheBannedSymbolError = ["RS0030"];

    [TestCase("L")]
    [TestCase(null)]
    public async Task Build_OfAProjectCallingABannedSymbol_FailsWithOnlyRS0030NamingTheSymbol(string? simTier)
    {
        using var folder = ScratchFolder.Create();
        var project = FixtureProject.Write(folder, simTier, ForcesGarbageCollection);

        var build = await DotnetBuild.RunAsync(project, FixtureProject.BuildTimeout);

        Assert.Multiple(() =>
        {
            Assert.That(build.ExitCode, Is.Not.Zero, build.Output);
            Assert.That(build.Errors.Select(error => error.Code), Is.EqualTo(OnlyTheBannedSymbolError), build.Output);
            Assert.That(build.Errors.Select(error => error.Message), Has.All.Contains("'GC.Collect()'"));
        });
    }
}
