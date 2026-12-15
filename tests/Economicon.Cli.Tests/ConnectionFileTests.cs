// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// Withdrawing the connection file, which is the last thing <c>econ serve</c> does before it finishes its
/// run. A client reading the file holds it open for the moment the read takes, and Windows will not unlink a
/// file that is open, so the withdrawal waits that moment out; where the wait does not pass it gives up
/// rather than take the run's report down with it. Writing the file and reading it are tested through the
/// verbs that do both (ServeCommandTests, CallCommandTests).
/// </summary>
public class ConnectionFileTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 15, 18, 0, 0, TimeSpan.Zero);

    // Long enough that a withdrawal which gave up at once would be over well inside it, and a small part of
    // the patience, so a withdrawal still running after it is one that is waiting for the reader. A busy
    // machine only makes a withdrawal wait longer, never finish sooner, so the margin is one way.
    private static readonly TimeSpan LongerThanGivingUpAtOnce = TimeSpan.FromMilliseconds(200);

    // Far past the patience: a withdrawal still running after this is stuck, not waiting.
    private static readonly TimeSpan LongerThanThePatience = TimeSpan.FromSeconds(30);

    // An address of the shape a serve writes, naming a pipe nothing is listening on: these tests withdraw
    // the file, and never reach what it names.
    private const string NoListener = "pipe://economicon-no-such-serve";

    // Windows will not unlink a file while it is open, so a reader that keeps holding it is a file that
    // stays; Unix unlinks the name at once and lets the reader go on reading what it opened.
    private static bool AnOpenFileCannotBeUnlinkedHere => OperatingSystem.IsWindows();

    private RunsFolder _runs = null!;

    [SetUp]
    public void MakeTheRunsFolder() => _runs = RunsFolder.Create();

    [TearDown]
    public void RemoveTheRunsFolder() => _runs.Dispose();

    // The race the serve really loses: a client opened control.json a moment before the stop it sent was
    // answered, and the serve unlinks the file while that read is still going. A client holds the file so
    // that the unlink takes anyway, which is what keeps the withdrawal off the reader's clock (T16).
    [Test]
    public void Remove_WhileAClientHasTheFileOpenTheWayAClientReadsIt_TakesTheFileWithoutWaitingForIt()
    {
        var folder = RunFolder.New(_runs.Path, new FakeClock(Now));
        ConnectionFile.Write(folder, NoListener, ConnectionFile.NewToken());
        var path = folder.PathOf(ConnectionFile.Name);

        using var client = File.Open(
            path, FileMode.Open, FileAccess.Read, ConnectionFile.SharedSoTheServeCanWithdrawIt);
        ConnectionFile.Remove(folder);

        Assert.Multiple(() =>
        {
            Assert.That(File.Exists(path), Is.False, "the file is gone while the client still holds it");
            Assert.That(client.ReadByte(), Is.EqualTo('{'), "the client reads on through the withdrawal");
        });
    }

    // A reader that holds the file any other way -- an editor, a scanner, the owner reading it -- can still
    // keep Windows from unlinking it, and gets the moment the withdrawal waits.
    [Test]
    public void Remove_WhileAReaderHoldsTheFileOpen_WaitsForTheReader_AndTakesTheFileOnceItLetsGo()
    {
        var folder = RunFolder.New(_runs.Path, new FakeClock(Now));
        ConnectionFile.Write(folder, NoListener, ConnectionFile.NewToken());
        var path = folder.PathOf(ConnectionFile.Name);

        Task removing;
        bool stillWaitingForTheReader;
        using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            removing = Task.Run(() => ConnectionFile.Remove(folder));
            stillWaitingForTheReader = !removing.Wait(LongerThanGivingUpAtOnce);
        }

        Assert.Multiple(() =>
        {
            Assert.That(stillWaitingForTheReader, Is.EqualTo(AnOpenFileCannotBeUnlinkedHere));
            Assert.That(removing.Wait(LongerThanThePatience), Is.True, "the withdrawal ended");
            Assert.That(File.Exists(path), Is.False, "the file is gone once the reader has let go");
        });
    }

    // A reader that never lets go. The world has stopped either way, and a file left behind is not worth the
    // run's report, its replay and its exit code: a run folder is never reused (RunFolder), so nothing of a
    // later run ever meets this file.
    [Test]
    [Category("Slow")]
    public void Remove_WhileAReaderHoldsTheFileOpenThroughout_GivesUpWithoutThrowing()
    {
        var folder = RunFolder.New(_runs.Path, new FakeClock(Now));
        ConnectionFile.Write(folder, NoListener, ConnectionFile.NewToken());
        var path = folder.PathOf(ConnectionFile.Name);

        using var reader = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read);

        Assert.Multiple(() =>
        {
            Assert.That(() => ConnectionFile.Remove(folder), Throws.Nothing);
            Assert.That(File.Exists(path), Is.EqualTo(AnOpenFileCannotBeUnlinkedHere));
        });
    }
}
