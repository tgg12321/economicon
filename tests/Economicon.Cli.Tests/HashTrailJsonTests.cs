// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The summary <c>econ hash-trail engine --out &lt;file&gt; --json</c> prints: one entry per section, read back
/// from the bytes that landed in the file (questions.md, A15). The verb runs once for the whole fixture over
/// the whole input set, because every test here reads the same run - a trail written four times would cost
/// the slow tier four times as much and say no more.
/// </summary>
public class HashTrailJsonTests
{
    // The engine trail's sections, in the order the verb writes them (EngineTrail).
    private static readonly string[] EngineSections =
    [
        "engine:unfused", "engine:fixed64", "engine:dmath", "engine:rng-draws", "engine:float-math",
        "engine:kept-math", "engine:id-keys", "engine:entity-ids", "engine:core-load",
        "engine:pack-rules",
    ];

    // What a 64-bit fingerprint reads as wherever the trail writes one: the 16 hex digits of TrailRow.Hex.
    private static readonly Regex SixteenHexDigits =
        new("^[0-9a-f]{16}$", RegexOptions.None, TimeSpan.FromSeconds(1));

    private TrailFolder _folder = null!;

    private string _json = "";

    private JsonDocument _summary = null!;

    private long _linesInTheFile;

    [OneTimeSetUp]
    public void WriteTheTrail()
    {
        _folder = TrailFolder.Create();

        // A writer whose newline is a Windows console's: a summary that ended its line through the writer
        // rather than through the program would show it below.
        using var output = new StringWriter { NewLine = "\r\n" };
        using var error = new StringWriter();

        var exitCode = Program.Run(["hash-trail", "engine", "--out", _folder.Trail, "--json"], output, error);

        Assert.That(exitCode, Is.Zero, error.ToString());
        _json = output.ToString();
        _summary = JsonDocument.Parse(_json);
        _linesInTheFile = File.ReadAllBytes(_folder.Trail).Count((byte)'\n');
    }

    [OneTimeTearDown]
    public void RemoveTheTrail()
    {
        _summary.Dispose();
        _folder.Dispose();
    }

    [Test]
    [Category("Slow")]
    public void HashTrailJson_TheObjectItPrints_NamesTheTrailAndTheFileItWrote()
    {
        Assert.Multiple(() =>
        {
            Assert.That(_summary.RootElement.GetProperty("trail").GetString(), Is.EqualTo("engine"));
            Assert.That(_summary.RootElement.GetProperty("path").GetString(), Is.EqualTo(_folder.Trail));
        });
    }

    [Test]
    [Category("Slow")]
    public void HashTrailJson_TheSections_AreTheEnginesInTheOrderTheyWereWritten()
    {
        Assert.That(
            Sections().Select(section => section.GetProperty("section").GetString()), Is.EqualTo(EngineSections));
    }

    // Every line of the file is in exactly one section's count: the summary covers the whole trail and not a
    // part of it.
    [Test]
    [Category("Slow")]
    public void HashTrailJson_TheSectionLineCounts_AddUpToEveryLineOfTheFile()
    {
        Assert.That(Sections().Sum(section => section.GetProperty("lines").GetInt64()), Is.EqualTo(_linesInTheFile));
    }

    // Two sections of different bytes fold to different numbers, which is what makes the summary worth
    // printing: a number shared by every section would say nothing about which one moved.
    [Test]
    [Category("Slow")]
    public void HashTrailJson_EachSectionsFingerprint_IsSixteenHexDigitsOfItsOwn()
    {
        var fingerprints = Sections()
            .Select(section => section.GetProperty("fingerprint").GetString() ?? "")
            .ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(fingerprints, Is.All.Matches<string?>(digits => SixteenHexDigits.IsMatch(digits ?? "")));
            Assert.That(fingerprints, Is.Unique);
        });
    }

    // The M0 gap this goal closes: the line ends with the one byte the program writes, whatever the writer it
    // was handed would have ended it with (goal.md, *Done when*, **Line endings**).
    [Test]
    [Category("Slow")]
    public void HashTrailJson_ItsLine_EndsWithALineFeedAloneThroughAWriterThatWouldEndItWithTwo()
    {
        Assert.Multiple(() =>
        {
            Assert.That(_json, Does.Not.Contain("\r"));
            Assert.That(_json, Does.EndWith("}\n"));
        });
    }

    private JsonElement[] Sections() => _summary.RootElement.GetProperty("sections").EnumerateArray().ToArray();
}
