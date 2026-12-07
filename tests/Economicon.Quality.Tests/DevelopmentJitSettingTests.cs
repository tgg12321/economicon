// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// What a development run of any program on the engine really gets from the JIT. With tiered compilation on,
/// a method that loops starts in unoptimized code and is compiled again while it runs, on the thread that is
/// running it (on-stack replacement is synchronous), and the tick it lands in took 6 to 8 ms against a 2 ms
/// budget (work/m0-diagnostics/progress.md, T8). The engine's shared settings are the only place that reaches
/// every program a game, a mod or the engine builds, so the setting belongs there and not in each project.
/// </summary>
[Category("Slow")]
public class DevelopmentJitSettingTests
{
    private const string AProgram = """
        // SPDX-License-Identifier: AGPL-3.0-only

        namespace Scratch;

        /// <summary>A program, so the SDK writes the runtime settings out beside it.</summary>
        public static class Fixture
        {
            public static int Main() => 0;
        }

        """;

    [Test]
    public async Task Build_OfAProgramWithTheEnginesSettings_TurnsTieredCompilationOff()
    {
        using var folder = ScratchFolder.Create();
        var project = FixtureProject.Write(folder, simTier: null, AProgram, referencesCore: false, executable: true);

        var build = await DotnetBuild.RunAsync(project, FixtureProject.BuildTimeout);

        Assert.That(build.ExitCode, Is.Zero, build.Output);
        using var settings = JsonDocument.Parse(File.ReadAllText(FixtureProject.RuntimeConfigPath(folder)));
        var properties = settings.RootElement.GetProperty("runtimeOptions").GetProperty("configProperties");
        Assert.That(
            properties.TryGetProperty("System.Runtime.TieredCompilation", out var tieredCompilation)
                && tieredCompilation.ValueKind == JsonValueKind.False,
            Is.True,
            properties.GetRawText());
    }
}
