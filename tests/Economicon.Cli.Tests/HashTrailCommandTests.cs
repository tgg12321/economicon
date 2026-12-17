// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The verb <c>econ hash-trail</c>: what it writes, where, and what it leaves the shell. The trail itself is
/// written over the whole input set here, which is what CI compares, so these are slow-tier.
/// </summary>
public class HashTrailCommandTests
{
    // Design section 9: 0 ok, 2 a usage error, 3 an engine error.
    private const int UsageError = 2;
    private const int EngineError = 3;

    // The bound goal.md puts on the file: room for the section a later goal adds.
    private const int MostBytes = 1024 * 1024;

    [Test]
    [Category("Slow")]
    public void HashTrail_WithAnOutPath_ExitsZero_AndWritesTheTrailThere()
    {
        using var folder = TrailFolder.Create();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(["hash-trail", "engine", "--out", folder.Trail], output, error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.Zero, error.ToString());
            Assert.That(File.ReadAllBytes(folder.Trail), Is.Not.Empty);
            Assert.That(output.ToString(), Does.Contain(folder.Trail));
            Assert.That(error.ToString(), Is.Empty);
        });
    }

    [Test]
    [Category("Slow")]
    public void HashTrail_OverTheWholeInputSet_WritesNoCarriageReturnAndStaysInsideTheBound()
    {
        using var folder = TrailFolder.Create();

        Write(folder.Trail);

        var bytes = File.ReadAllBytes(folder.Trail);
        Assert.Multiple(() =>
        {
            Assert.That(bytes, Has.None.EqualTo((byte)'\r'));
            Assert.That(bytes[^1], Is.EqualTo((byte)'\n'));
            Assert.That(bytes, Has.Length.LessThanOrEqualTo(MostBytes));
        });
    }

    // Two runs of the verb in one process: the same bytes, which is what the comparison between two machines
    // needs before it can mean anything.
    [Test]
    [Category("Slow")]
    public void HashTrail_RunTwiceInOneProcess_WritesTheSameBytes()
    {
        using var folder = TrailFolder.Create();

        Write(folder.Trail);
        var first = File.ReadAllBytes(folder.Trail);
        Write(folder.Trail);

        Assert.That(File.ReadAllBytes(folder.Trail), Is.EqualTo(first));
    }

    [TestCase("hash-trail")]
    [TestCase("hash-trail", "engine")]
    [TestCase("hash-trail", "engine", "--out")]
    [TestCase("hash-trail", "engine", "--put", "trail.txt")]
    [TestCase("hash-trail", "engine", "--out", "trail.txt", "extra")]
    [TestCase("hash-trail", "--out", "trail.txt")]
    [TestCase("hash-trail", "core-load", "--out", "trail.txt")]
    [TestCase("hash-trail", "content")]
    [TestCase("hash-trail", "engine", "--json")]
    public void HashTrail_WithArgumentsItDoesNotKnow_ExitsTwo_AndSaysWhatItTakes(params string[] args)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(args, output, error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(error.ToString(), Does.Contain("econ hash-trail"));
            Assert.That(output.ToString(), Is.Empty);
        });
    }

    [Test]
    public void HashTrail_UsageText_StatesEveryExitCodeItLeaves()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        Program.Run(["hash-trail"], output, error);

        Assert.That(error.ToString(), Does.Contain("0").And.Contain("2").And.Contain("3"));
    }

    // A path under a folder that does not exist: the engine could not do what was asked, which is a 3 and not
    // a usage error, and the message says which path failed.
    [Test]
    public void HashTrail_WithAPathItCannotWrite_ExitsThree_AndNamesThePath()
    {
        using var folder = TrailFolder.Create();
        var unwritable = Path.Combine(folder.Path, "no-such-folder", "trail.txt");
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(["hash-trail", "engine", "--out", unwritable], output, error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(EngineError));
            Assert.That(error.ToString(), Does.Contain(unwritable));
            Assert.That(output.ToString(), Is.Empty);
        });
    }

    private static void Write(string path)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(["hash-trail", "engine", "--out", path], output, error);

        Assert.That(exitCode, Is.Zero, error.ToString());
    }
}
