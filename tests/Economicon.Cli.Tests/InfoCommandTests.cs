// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

public class InfoCommandTests
{
    // Design section 9: 0 ok, 2 usage error.
    private const int UsageError = 2;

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
            "assemblies":[{"name":"Economicon.Core","tier":"L"},{"name":"Economicon.Sim","tier":"L"},{"name":"econ","tier":null}]}
            """;
        var expected = engine + Assemblies + output.NewLine;
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.Zero);
            Assert.That(output.ToString(), Is.EqualTo(expected));
            Assert.That(error.ToString(), Is.Empty);
        });
    }

    [Test]
    public void Info_WithoutJson_ExitsZero_AndWritesTextForAPerson()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(["info"], output, error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.Zero);
            Assert.That(output.ToString(), Does.StartWith(EngineInfo.Name).And.Not.Contain("{"));
            Assert.That(error.ToString(), Is.Empty);
        });
    }

    [Test]
    public void NoArguments_ExitsZero_AndWritesWhatInfoWrites()
    {
        using var info = new StringWriter();
        using var output = new StringWriter();
        using var error = new StringWriter();
        Program.Run(["info"], info, error);

        var exitCode = Program.Run([], output, error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.Zero);
            Assert.That(output.ToString(), Is.EqualTo(info.ToString()).And.Not.Empty);
            Assert.That(error.ToString(), Is.Empty);
        });
    }

    [TestCase("info", "--jsno")]
    [TestCase("info", "--json", "extra")]
    public void Info_WithAnArgumentItDoesNotKnow_ExitsTwo_AndNamesIt(params string[] args)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(args, output, error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(error.ToString(), Does.Contain(args[^1]));
            Assert.That(output.ToString(), Is.Empty);
        });
    }

    [Test]
    public void UnknownVerb_ExitsTwo_AndNamesItOnStandardError()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(["frobnicate"], output, error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(error.ToString(), Does.Contain("frobnicate"));
            Assert.That(output.ToString(), Is.Empty);
        });
    }
}
