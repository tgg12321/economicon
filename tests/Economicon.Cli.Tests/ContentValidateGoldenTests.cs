// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Cli.Tests;

/// <summary>
/// What <c>econ content validate</c> prints for the sample base pack, frozen in golden files: the fingerprint
/// in the text output and the fingerprint with its three parts in the <c>--json</c> output
/// (work/m3-fingerprint/goal.md, "Visible in the content check"). A change to either file is a change to what
/// a modder, an agent or a tool comparing two machines reads, so it is meant to need the owner's eye.
/// </summary>
public class ContentValidateGoldenTests
{
    [Test]
    public void ContentValidate_TheSampleBasePack_PrintsTheTextOfTheGoldenFile()
    {
        var run = ContentChecked.TextOf(BasePack.Folder);

        Assert.That(run.ExitCode, Is.Zero);
        Golden.Verify(run.Output, "ContentValidate.SampleBasePack");
    }

    [Test]
    public void ContentValidate_TheSampleBasePackAsJson_PrintsTheTextOfTheGoldenFile()
    {
        var run = ContentChecked.JsonOf(BasePack.Folder);

        Assert.That(run.ExitCode, Is.Zero);
        Golden.Verify(run.Output, "ContentValidate.SampleBasePack.Json");
    }
}
