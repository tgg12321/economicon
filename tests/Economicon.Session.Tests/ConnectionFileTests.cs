// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using NUnit.Framework;

namespace Economicon.Session.Tests;

/// <summary>
/// Withdrawing the connection file, which is the last thing <c>econ serve</c> does before it finishes its
/// run. Windows will not unlink a file that is open, so a client holds the file sharing its deletion and the
/// withdrawal takes it however long that read runs; another program holding it any other way is given a
/// moment to let go, and if it never does the file stays rather than take the run's report down with it.
/// Writing the file and reading it are tested through the verbs that do both (ServeCommandTests,
/// CallCommandTests).
/// </summary>
internal sealed class ConnectionFileTests
{
    private const string RunId = "20261215-180000-abc123";

    // Half the withdrawal's patience: unlinking a file nothing holds is microseconds, and a withdrawal that
    // waits a program out takes the whole second, so no machine brings the two together. The only clock here
    // is the withdrawal's own, which load can lengthen and never shorten -- a margin on an observer's clock
    // is what left control.json behind on CI (progress.md T16).
    private static readonly TimeSpan LongerThanAnUnlinkTakes = TimeSpan.FromMilliseconds(500);

    // An address of the shape a serve writes, naming a pipe nothing is listening on: these tests withdraw
    // the file, and never reach what it names.
    private const string NoListener = "pipe://economicon-no-such-serve";

    // Windows will not unlink a file while it is open, so a reader that keeps holding it is a file that
    // stays; Unix unlinks the name at once and lets the reader go on reading what it opened.
    private static bool AnOpenFileCannotBeUnlinkedHere => OperatingSystem.IsWindows();

    private string _folder = null!;

    [SetUp]
    public void MakeTheRunFolder()
    {
        _folder = Path.Combine(Path.GetTempPath(), $"economicon-connection-file-{Guid.NewGuid():N}");
        _ = Directory.CreateDirectory(_folder);
    }

    [TearDown]
    public void RemoveTheRunFolder() => Directory.Delete(_folder, recursive: true);

    // The race the serve really loses: a client opened control.json a moment before the stop it sent was
    // answered, and the serve unlinks the file while that read is still going. A client holds the file so
    // that the unlink takes anyway, which is what keeps the withdrawal off the reader's clock (T16).
    [Test]
    public void Remove_WhileAClientHasTheFileOpenTheWayAClientReadsIt_TakesTheFileWithoutWaitingForIt()
    {
        ConnectionFile.Write(_folder, RunId, NoListener, ConnectionFile.NewToken());
        var path = Path.Combine(_folder, ConnectionFile.Name);

        using var client = File.Open(
            path, FileMode.Open, FileAccess.Read, ConnectionFile.SharedSoTheServeCanWithdrawIt);
        ConnectionFile.Remove(_folder);

        Assert.Multiple(() =>
        {
            Assert.That(File.Exists(path), Is.False, "the file is gone while the client still holds it");
            Assert.That(client.ReadByte(), Is.EqualTo('{'), "the client reads on through the withdrawal");
        });
    }

    // A program that holds the file any other way -- an editor, a scanner, the owner reading it -- can still
    // keep Windows from unlinking it. The withdrawal gives it the moment it waits and then leaves the file:
    // the world has stopped either way, and a file left behind is not worth the run's report, its replay and
    // its exit code. A run folder is never reused, so nothing of a later run meets this file.
    [Test]
    [Category("Slow")]
    public void Remove_WhileAnotherProgramHoldsTheFileOpen_WaitsItsMomentOut_AndThenLeavesTheFile()
    {
        ConnectionFile.Write(_folder, RunId, NoListener, ConnectionFile.NewToken());
        var path = Path.Combine(_folder, ConnectionFile.Name);
        using var program = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read);

        var withdrawal = Stopwatch.StartNew();
        Assert.That(() => ConnectionFile.Remove(_folder), Throws.Nothing);
        var waitedForTheProgram = withdrawal.Elapsed > LongerThanAnUnlinkTakes;

        Assert.Multiple(() =>
        {
            Assert.That(waitedForTheProgram, Is.EqualTo(AnOpenFileCannotBeUnlinkedHere), "the withdrawal waited");
            Assert.That(File.Exists(path), Is.EqualTo(AnOpenFileCannotBeUnlinkedHere));
        });
    }
}
