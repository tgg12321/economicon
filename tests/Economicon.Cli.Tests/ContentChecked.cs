// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;
using NUnit.Framework;
using SampleBasePack;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// <c>econ content validate</c> over sample packs as the golden tests run it: the base pack's module handed
/// in for its def types and rule values, and one mod's module in the catalog, which is how both reach a run
/// until the mod loader exists (M6). The catalog is one fixed module rather than the engine's own, so what
/// the goldens freeze is decided by the packs and that module alone, not by how many synthetic modules the
/// engine happens to ship; the modules whose def types are checked against are handed in beside it, because
/// that one module registers none.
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
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = Program.Run(
            arguments,
            output,
            error,
            [new SampleModule(), new EngineDefsModule()],
            new ModuleCatalog(() => new WorkshopModule()));
        TestContext.Out.WriteLine($"econ {string.Join(' ', arguments)} -> {exitCode}");
        TestContext.Out.WriteLine(output.ToString());
        return (exitCode, output.ToString().ReplaceLineEndings("\n"));
    }
}
