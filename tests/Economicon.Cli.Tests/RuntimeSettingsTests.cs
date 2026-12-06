// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

public class RuntimeSettingsTests
{
    // With quick JIT for loops the runtime starts a method that loops in unoptimized code and compiles it
    // again while it runs (on-stack replacement), on the thread that is running it. With tiered PGO that
    // happens a second time some 0.3 s into the process, and the tick it lands in took 6 to 8 ms against a
    // 2 ms budget (progress.md of m0-diagnostics, T8). Without it such a method is compiled once, when first
    // called.
    [Test]
    public void Econ_CompilesAMethodThatLoopsOnce_WhenItIsFirstCalled()
    {
        // econ.runtimeconfig.json is beside these tests because the project references Economicon.Cli.
        using var settings = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "econ.runtimeconfig.json")));

        var properties = settings.RootElement.GetProperty("runtimeOptions").GetProperty("configProperties");
        Assert.That(
            properties.TryGetProperty("System.Runtime.TieredCompilation.QuickJitForLoops", out var quickJitForLoops)
                && quickJitForLoops.ValueKind == JsonValueKind.False,
            Is.True,
            properties.GetRawText());
    }
}
