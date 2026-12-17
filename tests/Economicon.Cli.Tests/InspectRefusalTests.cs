// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// What <c>econ inspect</c> does with a file it cannot read and a command line it does not understand: a
/// snapshot that is missing, cut short, damaged or larger than the limit it was given is an engine error
/// whose message says where reading stopped, and anything wrong in the command line is a usage error.
/// </summary>
[TestFixture]
internal sealed class InspectRefusalTests
{
    private const int UsageError = 2;
    private const int EngineError = 3;
    private const int ChunkSizeBytes = 256;
    private const int FewTicks = 4;

    [Test]
    public void Inspect_OfAFileThatIsNotThere_ExitsThree_NamingTheFile()
    {
        using var folder = SnapshotFolder.Create();
        var missing = folder.PathOf("not-written.snapshot");

        var code = TheBinary([missing], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(EngineError));
            Assert.That(error, Does.Contain(missing));
            Assert.That(output, Is.Empty);
        });
    }

    [Test]
    public void Inspect_OfASnapshotCutShort_ExitsThree_SayingWhereReadingStopped()
    {
        using var folder = SnapshotFolder.Create();
        var whole = File.ReadAllBytes(TheSnapshotOfASmallWorld(folder));
        var path = folder.WriteBytes("cut-short.snapshot", whole.AsSpan(0, whole.Length / 2));

        var code = TheBinary([path], out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(EngineError));
            Assert.That(error, Does.Contain("byte"));
        });
    }

    [Test]
    public void Inspect_OfASnapshotWithAChangedByte_ExitsThree_SayingWhichChunkIsDamaged()
    {
        using var folder = SnapshotFolder.Create();
        var bytes = File.ReadAllBytes(TheSnapshotOfASmallWorld(folder));
        bytes[bytes.Length / 2] ^= 0xFF;
        var path = folder.WriteBytes("damaged.snapshot", bytes);

        var code = TheBinary([path], out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(EngineError));
            Assert.That(error, Does.Contain("chunk"));
        });
    }

    [Test]
    public void Inspect_OfASnapshotOverTheByteLimitGiven_ExitsThree_SayingWhatTheLimitWas()
    {
        using var folder = SnapshotFolder.Create();
        var path = TheSnapshotOfASmallWorld(folder);

        var code = TheBinary([path, "--max-bytes", "64"], out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(EngineError));
            Assert.That(error, Does.Contain("64"));
        });
    }

    [Test]
    public void Inspect_WithNoFileAtAll_ExitsTwo_NamingItsUsage() => AssertNoFileIsAUsageError([]);

    [Test]
    public void Inspect_WithAnOptionWhereTheFileShouldBe_ExitsTwo_NamingItsUsage() =>
        AssertNoFileIsAUsageError(["--json"]);

    private static void AssertNoFileIsAUsageError(string[] options)
    {
        var code = TheBinary(options, out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(UsageError));
            Assert.That(error, Does.Contain("<snapshot>"));
            Assert.That(output, Is.Empty);
        });
    }

    [TestCase("--everything", TestName = "Inspect_WithAnOptionItDoesNotKnow_ExitsTwo")]
    [TestCase("--limit", TestName = "Inspect_WithALimitThatSaysNoCount_ExitsTwo")]
    [TestCase("--limit", "0", TestName = "Inspect_WithALimitOfNone_ExitsTwo")]
    [TestCase("--limit", "-1", TestName = "Inspect_WithALimitBelowNone_ExitsTwo")]
    [TestCase("--from", "many", TestName = "Inspect_WithAStartThatIsNotACount_ExitsTwo")]
    [TestCase("--max-bytes", "-1", TestName = "Inspect_WithAByteLimitBelowNone_ExitsTwo")]
    public void Inspect_WithACommandLineItDoesNotUnderstand_ExitsTwo(params string[] options)
    {
        using var folder = SnapshotFolder.Create();
        var path = TheSnapshotOfASmallWorld(folder);

        var code = TheBinary([path, .. options], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(UsageError));
            Assert.That(error, Does.Contain("Usage:"));
            Assert.That(output, Is.Empty);
        });
    }

    private static string TheSnapshotOfASmallWorld(SnapshotFolder folder)
    {
        using var run = new ModWorld();
        run.Advance(FewTicks);
        return folder.Write("world.snapshot", run.World, ChunkSizeBytes);
    }

    private static int TheBinary(string[] args, out string output, out string error)
    {
        var written = new StringWriter();
        var problems = new StringWriter();
        var code = Program.Run(["inspect", .. args], written, problems);
        output = written.ToString();
        error = problems.ToString();
        return code;
    }
}
