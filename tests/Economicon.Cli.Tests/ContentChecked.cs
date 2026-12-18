// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;
using NUnit.Framework;
using SampleBasePack;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// <c>econ content validate</c> over sample packs as the golden tests run it: the base pack's def types and
/// rule values registered in-process and one mod's module in the catalog, which is how both reach a run until
/// the mod loader exists (M6). The catalog is one fixed module rather than the engine's own, so what the
/// goldens freeze is decided by the packs and that module alone, not by how many synthetic modules the engine
/// happens to ship; the values are handed in beside the def types rather than taken from that catalog, which
/// registers none of them.
/// </summary>
internal static class ContentChecked
{
    /// <summary>
    /// The verb's text output over <paramref name="sources"/>, in the line ends a golden file is read with.
    /// </summary>
    internal static (int ExitCode, string Output) TextOf(params string[] sources) => Ran([.. sources]);

    /// <summary>The verb's <c>--json</c> output over <paramref name="sources"/>.</summary>
    internal static (int ExitCode, string Output) JsonOf(params string[] sources) =>
        Ran([.. sources, "--json"]);

    private static (int ExitCode, string Output) Ran(string[] rest)
    {
        string[] arguments = ["content", "validate", .. rest];
        var registry = ModuleDefTypes.Of(new SampleModule(), new EngineDefsModule());
        var values = ModuleRuleValues.Of(new SampleModule(), new EngineDefsModule());
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = Program.Run(
            arguments, output, error, registry, new ModuleCatalog(() => new WorkshopModule()), values);
        TestContext.Out.WriteLine($"econ {string.Join(' ', arguments)} -> {exitCode}");
        TestContext.Out.WriteLine(output.ToString());
        return (exitCode, output.ToString().ReplaceLineEndings("\n"));
    }
}
