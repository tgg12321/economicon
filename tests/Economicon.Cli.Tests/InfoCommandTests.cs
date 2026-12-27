// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

public class InfoCommandTests
{
    // Design section 9: 0 ok, 2 usage error.
    private const int UsageError = 2;

    /// <summary>The one assembly on the list that nothing compiles against: econ is run, not referenced.</summary>
    private const string TheProgram = "econ";

    private static readonly string[] TheFilesAnApiIsDeclaredIn =
        ["PublicAPI.Shipped.txt", "PublicAPI.Unshipped.txt"];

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
        var declared = """
            "publicApi":["PublicAPI.Shipped.txt","PublicAPI.Unshipped.txt"]
            """;
        var assemblies = $$"""
            "assemblies":[{"name":"Economicon.Core","tier":"L",{{declared}}},{"name":"Economicon.Sim","tier":"L",{{declared}}},{"name":"Economicon.Platform","tier":null,"presentation":true,{{declared}}},{"name":"Economicon.UI","tier":null,"presentation":true,{{declared}}},{"name":"Economicon.DevTools","tier":null,"presentation":true,{{declared}}},{"name":"Economicon.Host","tier":null,"presentation":true,{{declared}}},{"name":"Economicon.Audio","tier":null,"presentation":true,{{declared}}},{"name":"econ","tier":null}],"logicalProcessors":{{Environment.ProcessorCount}},"jobThreads":{{JobThreads.Default}}}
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
    // (work/m4-text/goal.md, *Listed by econ*). The interface and the development tools are the two the UI
    // milestone is accepted on by name (work/m5-game-ui-tools/goal.md, *Done when*, "Visibility").
    [TestCase("Economicon.UI")]
    [TestCase("Economicon.DevTools")]
    [TestCase("Economicon.Host")]
    public void InfoJson_ParsedBack_NamesThatAssemblyAsAPresentationOneWithNoSimTier(string assembly)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        Program.Run(["info", "--json"], output, error);

        var described = JsonSerializer.Deserialize(
            output.ToString(), EconJsonContext.Default.EngineDescription)!;

        var named = described.Assemblies.Single(
            each => string.Equals(each.Name, assembly, StringComparison.Ordinal));

        Assert.Multiple(() =>
        {
            Assert.That(named.Tier, Is.Null);
            Assert.That(named.Presentation, Is.True);
        });
    }

    /// <summary>
    /// Each assembly whose public surface a game or a mod compiles against says which files declare it
    /// (design section 12), so an agent reading this JSON can find that surface without being told where to
    /// look. econ itself is a program and declares none, which is why the field is left out rather than
    /// written empty.
    /// </summary>
    [Test]
    public void InfoJson_ParsedBack_GivesEveryLibraryItsDeclaredApiFilesAndTheProgramNone()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        Program.Run(["info", "--json"], output, error);

        var described = JsonSerializer.Deserialize(
            output.ToString(), EconJsonContext.Default.EngineDescription)!;

        Assert.Multiple(() =>
        {
            Assert.That(
                described.Assemblies.Where(assembly => assembly.PublicApi is not null)
                    .Select(assembly => assembly.Name),
                Is.EqualTo(
                    described.Assemblies.Select(assembly => assembly.Name)
                        .Where(name => !string.Equals(name, TheProgram, StringComparison.Ordinal))));
            Assert.That(
                described.Assemblies.Where(assembly => assembly.PublicApi is not null)
                    .Select(assembly => assembly.PublicApi),
                Has.All.EqualTo(TheFilesAnApiIsDeclaredIn));
        });
    }

    [Test]
    public void InfoJson_ParsedBack_NamesTheSimulationAssembliesAsNoPresentation()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        Program.Run(["info", "--json"], output, error);

        var described = JsonSerializer.Deserialize(
            output.ToString(), EconJsonContext.Default.EngineDescription)!;

        var sim = described.Assemblies.Single(
            each => string.Equals(each.Name, "Economicon.Sim", StringComparison.Ordinal));

        Assert.Multiple(() =>
        {
            Assert.That(sim.Tier, Is.EqualTo(SimTier.L));
            Assert.That(sim.Presentation, Is.False);
        });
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
