// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Cli.Tests;

/// <summary>
/// What <c>econ content validate</c> prints for the sample base pack with the sample data mod loaded after
/// it, frozen in golden files beside the base pack's own (work/m3-fingerprint/goal.md, "Visible in the
/// content check"). Both pack sets are recorded because the difference between them is the point of the
/// output: a second pack in the list, and another fingerprint.
/// </summary>
public class SampleDataModValidateGoldenTests
{
    [Test]
    public void ContentValidate_TheSampleBasePackAndTheDataMod_PrintsTheTextOfTheGoldenFile()
    {
        var run = ContentChecked.TextOf(BasePack.Folder, SampleDataModValidateTests.Folder);

        Assert.That(run.ExitCode, Is.Zero);
        Golden.Verify(run.Output, "SampleDataMod.Validate");
    }

    [Test]
    public void ContentValidate_TheSampleBasePackAndTheDataModAsJson_PrintsTheTextOfTheGoldenFile()
    {
        var run = ContentChecked.JsonOf(BasePack.Folder, SampleDataModValidateTests.Folder);

        Assert.That(run.ExitCode, Is.Zero);
        Golden.Verify(run.Output, "SampleDataMod.ValidateJson");
    }
}
