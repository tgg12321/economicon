// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

public class InfoCommandTests
{
    [Test]
    public void InfoJson_ExitsZero_AndWritesTheEngineAndItsAssembliesAsOneJsonObject()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(["info", "--json"], output, error);

        // The whole line is compared: the NativeAOT job compares this output byte for byte with the JIT
        // build's, so it may hold nothing about the runtime, the machine or the time.
        var engine = $$"""
            {"engine":"{{EngineInfo.Name}}","contractVersion":{{EngineInfo.ContractVersion}},
            """;
        const string Assemblies = """
            "assemblies":[{"name":"Economicon.Core","tier":"L"},{"name":"econ","tier":null}]}
            """;
        var expected = engine + Assemblies + output.NewLine;
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.Zero);
            Assert.That(output.ToString(), Is.EqualTo(expected));
            Assert.That(error.ToString(), Is.Empty);
        });
    }
}
