// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

public class RuntimeSettingsTests
{
    // With tiered compilation the runtime starts a method in unoptimized code and compiles it again later,
    // and for a method that loops that second compile happens on the thread that is running it (on-stack
    // replacement): the tick it landed in took 6 to 8 ms against a 2 ms budget (progress.md of
    // m0-diagnostics, T8). Without tiering every method is compiled once, when first called. econ gets the
    // setting from the engine's shared settings (quality/Economicon.props), which every program on the engine
    // imports; this test holds it to the program the owner actually runs.
    [Test]
    public void Econ_CompilesAMethodThatLoopsOnce_WhenItIsFirstCalled()
    {
        // econ.runtimeconfig.json is beside these tests because the project references Economicon.Cli.
        using var settings = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "econ.runtimeconfig.json")));

        var properties = settings.RootElement.GetProperty("runtimeOptions").GetProperty("configProperties");
        Assert.That(
            properties.TryGetProperty("System.Runtime.TieredCompilation", out var tieredCompilation)
                && tieredCompilation.ValueKind == JsonValueKind.False,
            Is.True,
            properties.GetRawText());
    }
}
