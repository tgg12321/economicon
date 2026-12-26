// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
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
        // build's, so it may hold nothing about the runtime or the time, and of the machine only what both
        // builds read alike on it: the logical processors this run may use and the job threads econ hands a
        // scheduler by default (work/m1-jobs/goal.md, *Done when*, "Visible").
        var engine = $$"""
            {"engine":"{{EngineInfo.Name}}","contractVersion":{{EngineInfo.ContractVersion}},"simulationVersion":{{EngineInfo.SimulationVersion}},
            """;
        var assemblies = $$"""
            "assemblies":[{"name":"Economicon.Core","tier":"L"},{"name":"Economicon.Sim","tier":"L"},{"name":"Economicon.Platform","tier":null,"presentation":true},{"name":"Economicon.UI","tier":null,"presentation":true},{"name":"Economicon.Host","tier":null,"presentation":true},{"name":"Economicon.Audio","tier":null,"presentation":true},{"name":"econ","tier":null}],"logicalProcessors":{{Environment.ProcessorCount}},"jobThreads":{{JobThreads.Default}}}
            """;
        var expected = engine + assemblies + "\n";
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.Zero);
            Assert.That(output.ToString(), Is.EqualTo(expected));
            Assert.That(error.ToString(), Is.Empty);
        });
    }

    // Design section 3 keeps presentation apart from the headless engine, so a reader of this JSON - an agent,
    // a game's build script - has to be able to tell which assemblies are which without a list of its own
    // (work/m4-text/goal.md, *Listed by econ*).
    [Test]
    public void InfoJson_ParsedBack_NamesEconomiconUiAsAPresentationAssemblyWithNoSimTier()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        Program.Run(["info", "--json"], output, error);

        var described = JsonSerializer.Deserialize(
            output.ToString(), EconJsonContext.Default.EngineDescription);

        Assert.That(
            described!.Assemblies,
            Has.Exactly(1).EqualTo(new EngineAssembly("Economicon.UI", null) { Presentation = true }));
        Assert.That(
            described.Assemblies,
            Has.Exactly(1).EqualTo(new EngineAssembly("Economicon.Host", null) { Presentation = true }));
    }

    [Test]
    public void InfoJson_ParsedBack_NamesTheSimulationAssembliesAsNoPresentation()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        Program.Run(["info", "--json"], output, error);

        var described = JsonSerializer.Deserialize(
            output.ToString(), EconJsonContext.Default.EngineDescription);

        Assert.That(
            described!.Assemblies,
            Has.Exactly(1).EqualTo(new EngineAssembly("Economicon.Sim", SimTier.L)));
    }

    // The M0 gap this goal closes (work/m0-build-guarantees/summary.md): the line ended with the newline the
    // platform chose, so Windows wrote two bytes where Linux wrote one and the output of two machines could
    // not be compared. The writer here is set to the Windows newline and the line still ends in one byte, so
    // nothing but this program decides those bytes.
    [Test]
    public void InfoJson_ThroughAWriterWhoseNewLineIsTheWindowsOne_EndsWithALineFeedAlone()
    {
        using var output = new StringWriter { NewLine = "\r\n" };
        using var error = new StringWriter();

        Program.Run(["info", "--json"], output, error);

        Assert.That(output.ToString(), Does.EndWith("}\n").And.Not.Contain("\r"));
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
            Assert.That(output.ToString(), Does.Contain($"Job threads by default: {JobThreads.Default}"));
            Assert.That(
                output.ToString(),
                Does.Contain($"Simulation version: {EngineInfo.SimulationVersion}"));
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
    // --driver names the graphics driver --gpu asks for first, so on its own it asks for nothing: it would
    // otherwise be taken for a line that reports a driver and quietly describe the build instead.
    [TestCase("info", "--driver", "vulkan")]
    [TestCase("info", "--gpu", "--driver")]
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
