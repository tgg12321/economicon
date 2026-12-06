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
}
