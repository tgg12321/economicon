// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

[Category("Slow")]
public class TypedLogCallTests
{
    // A typed log call takes integers and strings. Nothing else in this file breaks a rule.
    private const string LogsAFraction = """
        // SPDX-License-Identifier: AGPL-3.0-only

        using Economicon.Core;
        using Microsoft.Extensions.Logging;

        namespace Scratch;

        /// <summary>Hands a typed log call a value that is neither an integer nor a string.</summary>
        public static class Fixture
        {
            public static void LogPrice(JsonLinesLogger logger)
            {
                ArgumentNullException.ThrowIfNull(logger);

                logger.Write(LogLevel.Information, "Price is {Price}", 1.5);
            }
        }

        """;

    private static readonly string[] OnlyTheConversionError = ["CS1503"];

    [Test]
    public async Task Build_OfATypedLogCallWithAValueThatIsNeitherIntegerNorString_FailsNamingTheValuesType()
    {
        using var folder = ScratchFolder.Create();
        var project = FixtureProject.Write(folder, simTier: null, LogsAFraction);

        var build = await DotnetBuild.RunAsync(project, FixtureProject.BuildTimeout);

        Assert.Multiple(() =>
        {
            Assert.That(build.ExitCode, Is.Not.Zero, build.Output);
            Assert.That(build.Errors.Select(error => error.Code), Is.EqualTo(OnlyTheConversionError), build.Output);
            Assert.That(
                build.Errors.Select(error => error.Message),
                Has.All.Contains("cannot convert from 'double' to 'Economicon.Core.LogValue'"));
        });
    }
}
