// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The engine's own in-game tools, read by <c>econ content validate</c> as any pack is: an agent sees the
/// screens the tools open and the theme they are drawn in, each with the pack, file and line it came from,
/// without a window and without a game behind them (.claude/rules/visibility.md).
/// </summary>
public class ContentValidateToolsPackTests
{
    // Design section 9: 0 no faults.
    private const int Ok = 0;

    /// <summary>The one screen the three tools share, with the pack that ships it.</summary>
    private static readonly string[] TheToolsScreen = ["economicon.devtools:tools economicon.devtools"];

    /// <summary>The theme file beside those layouts, with the same pack.</summary>
    private static readonly string[] TheToolsTheme = ["economicon.devtools:plain economicon.devtools"];

    /// <summary>The binding the tools open on, which is the only place a key of theirs is written down.</summary>
    private const string TheOpenBinding = "economicon.devtools:open-the-tools-on-f1";

    /// <summary>The file of the pack that binding is written in.</summary>
    private const string TheKeyFile = "defs/keys.json";

    /// <summary>What that binding says, read back as validate prints each field.</summary>
    private static readonly string[] TheActionTheDeviceAndTheKey =
    [
        "action=economicon.devtools:open-the-tools",
        "device=keyboard",
        "input=F1",
    ];

    [Test]
    public void ContentValidate_TheEnginesOwnToolsPack_ListsItsScreenAndItsThemeWithThePackTheyCameFrom()
    {
        var (exitCode, written, error) = Validate();

        Assert.That(exitCode, Is.EqualTo(Ok), error);
        var presentation = JsonDocument.Parse(written).RootElement.GetProperty("presentation");
        Assert.Multiple(() =>
        {
            Assert.That(
                Listed(presentation, "screens"),
                Is.EqualTo(TheToolsScreen),
                "the one screen the three tools share, under the pack that ships it");
            Assert.That(
                Listed(presentation, "themes"),
                Is.EqualTo(TheToolsTheme),
                "and the theme file beside its layouts");
        });
    }

    [Test]
    public void ContentValidate_TheEnginesOwnToolsPack_ListsTheKeyTheToolsOpenOnWithTheFileItWasWrittenIn()
    {
        var (exitCode, written, error) = Validate();

        Assert.That(exitCode, Is.EqualTo(Ok), error);
        var binding = JsonDocument.Parse(written).RootElement.GetProperty("engineDefs")
            .GetProperty("shown").EnumerateArray()
            .Single(each => string.Equals(
                each.GetProperty("type").GetString(), "engine:input-binding", StringComparison.Ordinal));
        Assert.Multiple(() =>
        {
            Assert.That(binding.GetProperty("id").GetString(), Is.EqualTo(TheOpenBinding));
            Assert.That(binding.GetProperty("file").GetString(), Is.EqualTo(TheKeyFile));
            Assert.That(
                Fields(binding),
                Is.EqualTo(TheActionTheDeviceAndTheKey),
                "the action, the device and the key, so an agent reads which key opens the tools");
        });
    }

    /// <summary>The action, the device and the key of that binding, in the order the file writes them.</summary>
    private static string[] Fields(JsonElement binding) =>
    [
        .. binding.GetProperty("fields").GetProperty("shown").EnumerateArray()
            .Select(each => $"{each.GetProperty("path").GetString()}={each.GetProperty("value").GetString()}"),
    ];

    private static string[] Listed(JsonElement presentation, string kind) =>
    [
        .. presentation.GetProperty(kind).GetProperty("shown").EnumerateArray()
            .Select(each => $"{each.GetProperty("id").GetString()} {each.GetProperty("pack").GetString()}"),
    ];

    private static (int ExitCode, string Output, string Error) Validate()
    {
        string[] arguments =
        [
            "content",
            "validate",
            Path.Combine(AppContext.BaseDirectory, "packs", "economicon.devtools"),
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
