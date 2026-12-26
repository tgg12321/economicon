// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The data mod the sample's own run lets a modder edit while it draws, read by <c>econ content validate</c>
/// beside the pack the tools arrive in: it loads clean as it ships, and a broken edit of it is reported
/// against that mod's own pack, file and line, not against the pack whose widget it patches, so a modder
/// editing it live sees where his own mistake is (work/m5-mod-dev-mode/plan.json, T7).
/// </summary>
public class ContentValidateSampleToolsModTests
{
    // Design section 9: 0 no faults, 1 content faults.
    private const int Ok = 0;

    private const int ContentFaults = 1;

    /// <summary>The mod as the sample ships it, beside the tests.</summary>
    private const string TheMod = "SampleToolsModPack";

    /// <summary>The file it patches the tools' console heading in.</summary>
    private const string TheFileItPatchesIn = "defs/tools.json";

    /// <summary>
    /// A saved mistake of the kind an editor makes: a number where the heading's words belong. Written over
    /// the mod's own file, so the fault has nowhere to point but this mod.
    /// </summary>
    private const string TheBrokenEdit = """
        [
          {
            "type": "engine:widget",
            "id": "economicon.devtools:console-heading",
            "patch": { "text": 7 }
          }
        ]
        """;

    /// <summary>Which line of that edit the number stands on.</summary>
    private const int TheLineTheNumberIsOn = 5;

    [Test]
    public void ContentValidate_TheToolsPackAndTheSamplesModOverIt_LoadWithNoFault()
    {
        var (exitCode, written, error) = Validate(ShippedBesideTheTests(TheMod));

        using var report = JsonDocument.Parse(written);
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(Ok), error);
            Assert.That(report.RootElement.GetProperty("ok").GetBoolean(), Is.True);
            Assert.That(Faults(report.RootElement), Is.Empty, "and nothing to report");
        });
    }

    [Test]
    public void ContentValidate_ABrokenEditOfThatMod_NamesThatModsOwnPackFileAndLine()
    {
        var edited = Edited(TheBrokenEdit);

        var (exitCode, written, _) = Validate(edited);

        using var report = JsonDocument.Parse(written);
        var fault = Faults(report.RootElement).Single(each => each.Kind is "wrong-field-type");
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(ContentFaults));
            Assert.That(fault.Pack, Is.EqualTo("sample.tools.mod"));
            Assert.That(fault.File, Is.EqualTo(TheFileItPatchesIn));
            Assert.That(fault.Line, Is.EqualTo(TheLineTheNumberIsOn));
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

    private static string ShippedBesideTheTests(string pack) =>
        Path.Combine(AppContext.BaseDirectory, "samplepacks", pack);

    /// <summary>That mod with one file of it written again, where a run of this test may write.</summary>
    private static string Edited(string defs)
    {
        var folder = Path.Combine(Path.GetTempPath(), $"economicon-sample-tools-mod-{Guid.NewGuid():N}");
        var shipped = ShippedBesideTheTests(TheMod);
        foreach (var file in Directory.EnumerateFiles(shipped, "*", SearchOption.AllDirectories))
        {
            var beside = Path.Combine(folder, Path.GetRelativePath(shipped, file));
            _ = Directory.CreateDirectory(Path.GetDirectoryName(beside)!);
            File.Copy(file, beside);
        }

        File.WriteAllText(Path.Combine(folder, TheFileItPatchesIn.Replace('/', Path.DirectorySeparatorChar)), defs);
        return folder;
    }

    // The mod beside the pack the tools arrive in, which is where the widget it patches is declared.
    private static (int ExitCode, string Output, string Error) Validate(string mod)
    {
        string[] arguments =
        [
            "content",
            "validate",
            Path.Combine(AppContext.BaseDirectory, "packs", "economicon.devtools"),
            mod,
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
