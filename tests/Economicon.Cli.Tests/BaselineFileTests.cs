// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The committed baseline file: one entry per machine and scenario, read back by a later run. The tests parse
/// the file themselves, so the format is held by a test and not by a golden file.
/// </summary>
public class BaselineFileTests
{
    private const string FileName = "baselines.jsonl";

    private static readonly Machine ThisPc = new("AMD Ryzen 9 9950X3D 16-Core Processor", "x64", "windows", 32);

    [Test]
    public void Record_ABaselineForAMachineAndScenario_ReadsItBackEqual()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        var baseline = new ScenarioBaseline(54_600, 139_500, 532_000);

        BaselineFile.ReadFrom(path).Record(ThisPc, "economicon:diag-load", baseline);

        Assert.That(BaselineFile.ReadFrom(path).Of(ThisPc, "economicon:diag-load"), Is.EqualTo(baseline));
    }

    // A baseline is never re-recorded by an agent (goal.md): the owner re-records by removing the stored
    // entry and recording again, so no call writes over one.
    [Test]
    public void Record_AnEntryThatIsAlreadyStored_ThrowsNamingTheMachineAndScenarioAndChangesNoByte()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        BaselineFile.ReadFrom(path).Record(ThisPc, "economicon:diag-load", new ScenarioBaseline(54_600, 139_500, 532_000));
        var asRecorded = File.ReadAllBytes(path);

        var refused = Assert.Throws<InvalidOperationException>(() =>
            BaselineFile.ReadFrom(path).Record(ThisPc, "economicon:diag-load", new ScenarioBaseline(1, 2, 3)));

        Assert.Multiple(() =>
        {
            Assert.That(refused!.Message, Does.Contain("economicon:diag-load").And.Contains(ThisPc.ToString()));
            Assert.That(File.ReadAllBytes(path), Is.EqualTo(asRecorded));
        });
    }

    // Two entries for one machine and scenario would make the stored baseline whichever line came first.
    [Test]
    public void ReadFrom_AFileHoldingTwoEntriesForOneMachineAndScenario_ThrowsNamingTheFile()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        BaselineFile.ReadFrom(path).Record(ThisPc, "economicon:diag-load", new ScenarioBaseline(54_600, 139_500, 532_000));
        var entry = File.ReadAllText(path);
        File.WriteAllText(path, entry + entry);

        var unreadable = Assert.Throws<InvalidOperationException>(() => BaselineFile.ReadFrom(path));

        Assert.That(unreadable!.Message, Does.Contain(path).And.Contains("economicon:diag-load"));
    }
}
