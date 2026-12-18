// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// What <c>econ help --json</c> says against what the binary actually dispatches, read out of the binary
/// itself rather than copied into the test: the subcommands a verb branches on, the options and exit codes a
/// verb's own usage advertises, and the format versions the writers carry. Every comparison fails in both
/// directions, so help cannot go stale behind the binary and cannot promise what the binary has not
/// (.claude/rules/visibility.md).
/// </summary>
public class HelpAgreesWithTheBinaryTests
{
    // The option no verb has: handed it, every verb answers with its own usage (HelpCommandTests).
    private const string NoVerbHasThisOption = "--no-verb-has-this-option";

    // How a writer in src/ declares the version of the file it writes.
    private const string FormatConstant = "public const int Format =";

    /// <summary>
    /// The subcommands <c>econ content</c> branches on are the whole of <see cref="ContentVerb"/>, and
    /// help's own <c>takes</c> line names exactly those: a subcommand added to the enum and not to the table
    /// fails here, and so does a word help offers that the parser would reject.
    /// </summary>
    [Test]
    public void Help_NamesEverySubcommandTheContentVerbBranchesOn()
    {
        TheBinary(["help", "--json"], out var output, out _);

        var dispatched = Enum.GetNames<ContentVerb>().Select(name => name.ToLowerInvariant()).Order(StringComparer.Ordinal);
        Assert.That(SubcommandsOf(TheVerbNamed(output, "content")), Is.EqualTo(dispatched));
    }

    /// <summary>
    /// For every verb, the options help lists are the options the verb's own usage writes. The usage of most
    /// verbs is the table's own line, so they agree by construction; the three verbs that write their usage
    /// by hand (<c>bench</c>, <c>content</c>, <c>hash-trail</c>) are really compared here, in both
    /// directions.
    /// </summary>
    [Test]
    [TestCaseSource(nameof(EveryVerb))]
    public void Help_NamesEveryOptionTheVerbsOwnUsageWrites(string verb)
    {
        TheBinary([verb, NoVerbHasThisOption], out var said, out var complaint);
        TheBinary(["help", "--json"], out var output, out _);

        Assert.That(OptionsIn(complaint + said), Is.EqualTo(OptionNamesOf(TheVerbNamed(output, verb))));
    }

    /// <summary>
    /// A verb that advertises its exit codes in its own usage advertises the same ones help does. The codes
    /// a verb can really leave behind are proven by the tests that reach each one; this one catches the two
    /// lists of them drifting apart.
    /// </summary>
    [Test]
    [TestCaseSource(nameof(EveryVerb))]
    public void Help_NamesEveryExitCodeTheVerbsOwnUsageWrites(string verb)
    {
        TheBinary([verb, NoVerbHasThisOption], out var said, out var complaint);
        TheBinary(["help", "--json"], out var output, out _);

        var advertised = ExitCodesIn(complaint + said);
        Assert.That(
            advertised,
            advertised.Length == 0 ? Is.Empty : Is.EqualTo(ExitCodesOf(TheVerbNamed(output, verb)).Order()));
    }

    /// <summary>
    /// Every file the engine writes declares its format version as a constant beside its writer, and help
    /// advertises exactly one format per such writer: a writer added with no format entry, or an entry for a
    /// file nothing writes any more, leaves the two counts apart. Which version each entry advertises is
    /// pinned against the constant itself by <c>HelpCommandTests</c>.
    /// </summary>
    [Test]
    public void Help_AdvertisesOneFormatForEveryWriterTheEngineHas()
    {
        TheBinary(["help", "--json"], out var output, out _);

        Assert.That(FormatsOf(output), Has.Length.EqualTo(TheWritersThatDeclareAFormat()));
    }

    // An agent reads the format's documentation at the path help gives it, so the path has to be there.
    [Test]
    public void Help_PointsAtADocumentThatExistsForEveryFormat()
    {
        TheBinary(["help", "--json"], out var output, out _);

        var missing = FormatsOf(output)
            .Select(format => format.GetProperty("documented").GetString()!)
            .Where(path => !File.Exists(Path.Combine(TheRepository(), path)));
        Assert.That(missing, Is.Empty);
    }

    // How many writers in src/ declare the version of the file they write. Counted in the source rather
    // than by reflection: the engine is published ahead of time, where asking an assembly for its types is
    // barred, and some of these constants are declared from another constant rather than from a literal.
    private static int TheWritersThatDeclareAFormat() =>
        Directory.EnumerateFiles(Path.Combine(TheRepository(), "src"), "*.cs", SearchOption.AllDirectories)
            .SelectMany(File.ReadLines)
            .Count(line => line.Contains(FormatConstant, StringComparison.Ordinal));

    // The subcommands help offers for a verb, out of the alternation its takes line opens with.
    private static IEnumerable<string> SubcommandsOf(JsonElement verb) =>
        verb.GetProperty("takes").GetString()!.Split(' ')[0].Split('|').Order(StringComparer.Ordinal);

    // Every option named in what a verb wrote, less the word that provoked it.
    private static string[] OptionsIn(string usage) =>
    [
        .. usage.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .Select(word => word.Trim('[', ']', '(', ')', ',', '.', '\'', ';'))
            .Where(IsAnOptionName)
            .Where(word => !string.Equals(word, NoVerbHasThisOption, StringComparison.Ordinal))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal),
    ];

    // An option is two dashes and a name. A verb whose caller names the options itself writes a placeholder
    // for them instead (econ call --<argument>), which stands for no option in particular.
    private static bool IsAnOptionName(string word) =>
        word.StartsWith("--", StringComparison.Ordinal)
        && word.Length > 2
        && word[2..].All(letter => char.IsAsciiLetterLower(letter) || letter == '-');

    // The codes the "Exit codes:" line of a verb's usage advertises, if it writes one.
    private static int[] ExitCodesIn(string usage)
    {
        const string marker = "Exit codes:";
        var at = usage.IndexOf(marker, StringComparison.Ordinal);
        return at < 0
            ? []
            : [.. usage[(at + marker.Length)..]
                .Split([',', '\n'])
                .Select(part => part.Trim().Split(' ')[0])
                .Where(first => int.TryParse(first, CultureInfo.InvariantCulture, out _))
                .Select(first => int.Parse(first, CultureInfo.InvariantCulture))
                .Order()];
    }

    // The folder the repository's own files sit in, found from the test assembly's place inside it.
    private static string TheRepository()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !Directory.Exists(Path.Combine(folder.FullName, "docs", "formats")))
        {
            folder = folder.Parent;
        }

        return folder?.FullName ?? throw new DirectoryNotFoundException("No folder above the tests holds docs/formats.");
    }

    private static string[] EveryVerb() => [.. Verbs.All.Select(verb => verb.Name)];

    private static string[] OptionNamesOf(JsonElement verb) =>
    [
        .. verb.GetProperty("options").EnumerateArray()
            .Select(option => option.GetProperty("name").GetString()!)
            .Order(StringComparer.Ordinal),
    ];

    private static int[] ExitCodesOf(JsonElement verb) =>
        [.. verb.GetProperty("exitCodes").EnumerateArray().Select(code => code.GetProperty("code").GetInt32())];

    private static JsonElement TheVerbNamed(string json, string verb) =>
        JsonDocument.Parse(json).RootElement.GetProperty("verbs").EnumerateArray()
            .Single(entry => string.Equals(entry.GetProperty("name").GetString(), verb, StringComparison.Ordinal));

    private static JsonElement[] FormatsOf(string json) =>
        [.. JsonDocument.Parse(json).RootElement.GetProperty("formats").EnumerateArray()];

    private static int TheBinary(string[] args, out string output, out string error)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(args, written, problems);
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }
}
