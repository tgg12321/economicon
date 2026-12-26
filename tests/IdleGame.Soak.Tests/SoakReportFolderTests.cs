// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace IdleGame.Soak.Tests;

/// <summary>
/// Where a soak leaves what it found. A nightly job uploads one folder whether the soak passed or failed, so
/// the soak has to be able to write into a folder the job names rather than only onto the output it is
/// piped from: a report a shell redirect made is the only file such a job could ever hand back, and a seed
/// that broke a rule leaves its failure bundle beside the report in that same folder.
/// </summary>
[TestFixture]
internal sealed class SoakReportFolderTests
{
    private string _folder = string.Empty;

    [SetUp]
    public void MakeAFolderOfItsOwn() =>
        _folder = Directory.CreateTempSubdirectory("soak-report-folder").FullName;

    [TearDown]
    public void TakeTheFolderAway() => Directory.Delete(_folder, recursive: true);

    [Test]
    public void Run_GivenAFolderToReportInto_WritesTheReportThereAndNotOntoTheOutput()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exit = Program.Run(
            ["--seeds", "1", "--ticks", "20", "--bots", "greedy", "--reports", _folder], output, error);

        var report = Path.Combine(_folder, SoakArguments.ReportFile);
        Assert.Multiple(() =>
        {
            Assert.That(exit, Is.EqualTo(0));
            Assert.That(error.ToString(), Is.Empty);
            Assert.That(output.ToString(), Is.Empty, "the report went onto the output as well");
            Assert.That(File.Exists(report), Is.True, $"no {SoakArguments.ReportFile} in the folder");
        });

        using var read = JsonDocument.Parse(File.ReadAllText(report));
        Assert.That(read.RootElement.GetProperty("seeds").GetArrayLength(), Is.EqualTo(1));
    }

    [Test]
    public void Run_GivenNoFolder_WritesTheReportOntoTheOutputAsBefore()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exit = Program.Run(["--seeds", "1", "--ticks", "20", "--bots", "greedy"], output, error);

        Assert.Multiple(() =>
        {
            Assert.That(exit, Is.EqualTo(0));
            Assert.That(output.ToString(), Does.StartWith("{"));
        });
    }

    // A soak that names a folder is a job's soak, and a job's folder is one nobody has made yet: the run
    // creates it rather than refusing, so the workflow needs no step of its own to make it.
    [Test]
    public void Run_GivenAFolderThatIsNotThereYet_MakesIt()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var folder = Path.Combine(_folder, "not", "there", "yet");

        var exit = Program.Run(
            ["--seeds", "1", "--ticks", "20", "--bots", "greedy", "--reports", folder], output, error);

        Assert.Multiple(() =>
        {
            Assert.That(exit, Is.EqualTo(0));
            Assert.That(File.Exists(Path.Combine(folder, SoakArguments.ReportFile)), Is.True);
        });
    }

    // A soak whose world cannot be built writes no report at all, so the folder it was given stays empty
    // rather than holding a file a reader would take for a soak that played.
    [Test]
    public void Run_GivenAFolderAndALineThatIsWrong_WritesNothingIntoIt()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exit = Program.Run(["--ticks", "0", "--reports", _folder], output, error);

        Assert.Multiple(() =>
        {
            Assert.That(exit, Is.EqualTo(2));
            Assert.That(Directory.GetFileSystemEntries(_folder), Is.Empty);
        });
    }

    [Test]
    public void Parse_GivenNoFolderToReportInto_ReportsOntoTheOutput()
    {
        var arguments = SoakArguments.Parse([], out var error);

        Assert.Multiple(() =>
        {
            Assert.That(error, Is.Empty);
            Assert.That(arguments!.Reports, Is.Null);
        });
    }

    [Test]
    public void Parse_GivenAnEmptyFolderToReportInto_IsRefused()
    {
        var arguments = SoakArguments.Parse(["--reports", "  "], out var error);

        Assert.Multiple(() =>
        {
            Assert.That(arguments, Is.Null);
            Assert.That(error, Does.Contain("--reports").And.Contain(SoakArguments.Usage));
        });
    }
}
