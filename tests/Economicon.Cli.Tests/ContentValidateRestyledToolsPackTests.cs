// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// A data mod that restyles the engine's own in-game tools, read by <c>econ content validate</c> beside the
/// pack the tools arrive in: a restyle that holds loads clean, and one whose widget names a kind nothing
/// registers or whose style names a value the engine does not know ends the run with content faults, each
/// naming the pack, the file and the line the mod wrote it on, so a modder sees what to fix without a window
/// (work/m5-devtools-console/plan.json, T8).
/// </summary>
public class ContentValidateRestyledToolsPackTests
{
    // Design section 9: 0 no faults, 1 content faults.
    private const int Ok = 0;

    private const int ContentFaults = 1;

    /// <summary>A restyle that holds: one style of the tools' theme and the heading of each of their tools.</summary>
    private const string TheRestyle = "testpack-devtools-restyle-mod";

    /// <summary>A restyle whose added widget names a kind nothing registers.</summary>
    private const string TheUnknownKind = "testpack-devtools-unknown-kind-mod";

    /// <summary>A restyle whose patched style names a value the engine has not.</summary>
    private const string TheUnknownStyle = "testpack-devtools-unknown-style-mod";

    /// <summary>Where that kind stands in its own file, so a fault is held to pointing at the line itself.</summary>
    private const int TheLineTheKindIsWrittenOn = 8;

    /// <summary>And where that style value stands in its file.</summary>
    private const int TheLineTheValueIsWrittenOn = 7;

    [Test]
    public void ContentValidate_TheToolsPackAndTheModThatRestylesThem_LoadWithNoFault()
    {
        var (exitCode, written, error) = Validate(TheRestyle);

        using var report = JsonDocument.Parse(written);
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(Ok), error);
            Assert.That(report.RootElement.GetProperty("ok").GetBoolean(), Is.True);
            Assert.That(
                Faults(report.RootElement).Select(fault => fault.Kind), Is.Empty, "and nothing to report");
        });
    }

    [Test]
    public void ContentValidate_AModWhoseToolsWidgetNamesAKindNothingRegisters_ReportsItWithTheFileAndLine()
    {
        var (exitCode, written, _) = Validate(TheUnknownKind);

        using var report = JsonDocument.Parse(written);
        var fault = Faults(report.RootElement).Single(each => each.Kind is "unknown-widget-kind");
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(ContentFaults));
            Assert.That(fault.Pack, Is.EqualTo("testpack.devtools-unknown-kind"));
            Assert.That(fault.File, Is.EqualTo("defs/screens.json"));
            Assert.That(fault.Line, Is.EqualTo(TheLineTheKindIsWrittenOn));
        });
    }

    [Test]
    public void ContentValidate_AModWhoseToolsStyleNamesAValueTheEngineHasNot_ReportsItWithTheFileAndLine()
    {
        var (exitCode, written, _) = Validate(TheUnknownStyle);

        using var report = JsonDocument.Parse(written);
        var fault = Faults(report.RootElement).Single(each => each.Kind is "wrong-field-type");
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(ContentFaults));
            Assert.That(fault.Pack, Is.EqualTo("testpack.devtools-unknown-style"));
            Assert.That(fault.File, Is.EqualTo("defs/theme.json"));
            Assert.That(fault.Line, Is.EqualTo(TheLineTheValueIsWrittenOn));
        });
    }

    /// <summary>Every fault the run reported, as the pack, file and line it names and what it is about.</summary>
    private static (string Kind, string Pack, string File, int Line)[] Faults(JsonElement report) =>
    [
        .. report.GetProperty("errors").GetProperty("shown").EnumerateArray()
            .Select(fault => (
                fault.GetProperty("kind").GetString()!,
                fault.GetProperty("pack").GetString()!,
                fault.GetProperty("path").GetString()!,
                fault.GetProperty("line").GetInt32())),
    ];

    // The mod beside the pack the tools arrive in, which is where the defs it patches are declared: a mod
    // read without it is a mod patching defs no load has.
    private static (int ExitCode, string Output, string Error) Validate(string mod)
    {
        string[] arguments =
        [
            "content",
            "validate",
            Path.Combine(AppContext.BaseDirectory, "packs", "economicon.devtools"),
            Path.Combine(AppContext.BaseDirectory, "testpacks", mod),
            "--json",
        ];
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = Program.Run(arguments, output, error);
        TestContext.Out.WriteLine($"econ {string.Join(' ', arguments)} -> {exitCode}");
        TestContext.Out.WriteLine(output.ToString());
        return (exitCode, output.ToString(), error.ToString());
    }
}
