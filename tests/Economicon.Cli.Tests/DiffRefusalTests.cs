// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// What <c>econ diff</c> does with a snapshot it cannot read and a command line it does not understand:
/// either file missing, cut short, damaged, over the byte limit it was given or holding stores this binary
/// has no module for is an engine error whose message says which file and where reading stopped, and
/// anything wrong in the command line is a usage error that prints nothing.
/// </summary>
[TestFixture]
internal sealed class DiffRefusalTests
{
    private const int UsageError = 2;
    private const int EngineError = 3;
    private const int ChunkSizeBytes = 256;
    private const int FewTicks = 4;
    private const int WidgetsInspectedATick = 8;

    [TestCase(true, TestName = "Diff_WhoseFirstFileIsNotThere_ExitsThree_NamingThatFile")]
    [TestCase(false, TestName = "Diff_WhoseSecondFileIsNotThere_ExitsThree_NamingThatFile")]
    public void Diff_WhoseFileIsNotThere_ExitsThree_NamingThatFile(bool theMissingOneFirst)
    {
        using var folder = SnapshotFolder.Create();
        var there = TheSnapshotOfASmallWorld(folder);
        var missing = folder.PathOf("not-written.snapshot");
        string[] inOrder = theMissingOneFirst ? [missing, there] : [there, missing];

        var code = TheBinary(inOrder, out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(EngineError));
            Assert.That(error, Does.Contain(missing));
            Assert.That(output, Is.Empty);
        });
    }

    [Test]
    public void Diff_OfASnapshotCutShort_ExitsThree_SayingWhereReadingStopped()
    {
        using var folder = SnapshotFolder.Create();
        var whole = File.ReadAllBytes(TheSnapshotOfASmallWorld(folder));
        var path = folder.WriteBytes("cut-short.snapshot", whole.AsSpan(0, whole.Length / 2));

        var code = TheBinary([path, path], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(EngineError));
            Assert.That(error, Does.Contain(path));
            Assert.That(error, Does.Contain("byte"));
            Assert.That(output, Is.Empty);
        });
    }

    [Test]
    public void Diff_OfASnapshotWithAChangedByte_ExitsThree_SayingWhichChunkIsDamaged()
    {
        using var folder = SnapshotFolder.Create();
        var bytes = File.ReadAllBytes(TheSnapshotOfASmallWorld(folder));
        bytes[bytes.Length / 2] ^= 0xFF;
        var path = folder.WriteBytes("damaged.snapshot", bytes);

        var code = TheBinary([path, path], out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(EngineError));
            Assert.That(error, Does.Contain("chunk"));
        });
    }

    [Test]
    public void Diff_OverTheByteLimitGiven_ExitsThree_SayingWhatTheLimitWas()
    {
        using var folder = SnapshotFolder.Create();
        var path = TheSnapshotOfASmallWorld(folder);

        var code = TheBinary([path, path, "--max-bytes", "64"], out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(EngineError));
            Assert.That(error, Does.Contain("64"));
        });
    }

    [Test]
    public void Diff_OfASnapshotNoModuleOfThisBinaryRegisters_ExitsThree_NamingTheStores()
    {
        using var folder = SnapshotFolder.Create();
        var path = TheSnapshotOfASmallWorld(folder);

        var code = TheEngineOnItsOwn([path, path], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(EngineError));
            Assert.That(error, Does.Contain("testmod:"));
            Assert.That(output, Is.Empty);
        });
    }

    [TestCase(TestName = "Diff_WithNoFileAtAll_ExitsTwo_NamingItsUsage")]
    [TestCase("--json", TestName = "Diff_WithAnOptionWhereTheFilesShouldBe_ExitsTwo_NamingItsUsage")]
    public void Diff_WithNeitherFileGiven_ExitsTwo_NamingItsUsage(params string[] options)
    {
        var code = TheBinary(options, out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(UsageError));
            Assert.That(error, Does.Contain("<snapshot> <snapshot>"));
            Assert.That(output, Is.Empty);
        });
    }

    [Test]
    public void Diff_WithOnlyOneFileGiven_ExitsTwo_NamingItsUsage()
    {
        using var folder = SnapshotFolder.Create();

        var code = TheBinary([TheSnapshotOfASmallWorld(folder)], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(UsageError));
            Assert.That(error, Does.Contain("<snapshot> <snapshot>"));
            Assert.That(output, Is.Empty);
        });
    }

    [TestCase("--everything", TestName = "Diff_WithAnOptionItDoesNotKnow_ExitsTwo")]
    [TestCase("--limit", TestName = "Diff_WithALimitThatSaysNoCount_ExitsTwo")]
    [TestCase("--limit", "0", TestName = "Diff_WithALimitOfNone_ExitsTwo")]
    [TestCase("--limit", "1001", TestName = "Diff_WithALimitOverTheLargestPage_ExitsTwo")]
    [TestCase("--from", "many", TestName = "Diff_WithAStartThatIsNotACount_ExitsTwo")]
    [TestCase("--max-bytes", "-1", TestName = "Diff_WithAByteLimitBelowNone_ExitsTwo")]
    [TestCase("--entities", "0", TestName = "Diff_WithNoEntityIdsAllowed_ExitsTwo")]
    public void Diff_WithACommandLineItDoesNotUnderstand_ExitsTwo(params string[] options)
    {
        using var folder = SnapshotFolder.Create();
        var path = TheSnapshotOfASmallWorld(folder);

        var code = TheBinary([path, path, .. options], out var output, out var error);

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

    // The mod's modules are handed in, as the mod loader will hand them in: without them nothing registers
    // the stores the snapshot holds.
    private static int TheBinary(string[] args, out string output, out string error)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var code = Program.Run(
            ["diff", .. args],
            written,
            problems,
            TimeProvider.System,
            new ModuleCatalog(
                () => new DispatchModule(),
                () => new OrdersModule(),
                () => new FloorModule(),
                () => new StockroomModule(),
                () => new InspectionModule(WidgetsInspectedATick)));
        output = written.ToString();
        error = problems.ToString();
        return code;
    }

    // The binary as it ships, which has no module of the mod's: a snapshot of the mod's world holds stores
    // it cannot account for.
    private static int TheEngineOnItsOwn(string[] args, out string output, out string error)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var code = Program.Run(["diff", .. args], written, problems);
        output = written.ToString();
        error = problems.ToString();
        return code;
    }
}
