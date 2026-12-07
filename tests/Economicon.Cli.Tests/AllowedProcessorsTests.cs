// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The processors a run was allowed to use, which the report says because the machine a baseline is stored
/// under cannot (work/bench-ab/goal.md, *Done when*, item 6): the agent job confines a run to one CCD of this
/// PC, and two runs of sixteen processors on different CCDs are not the same measurement.
/// </summary>
public class AllowedProcessorsTests
{
    [TestCase(0b1UL, "0 (mask 0x1)", TestName = "{m}(one processor)")]
    [TestCase(0b1000UL, "3 (mask 0x8)", TestName = "{m}(one processor that is not the first)")]
    [TestCase(0xFFFF0000UL, "16-31 (mask 0xFFFF0000)", TestName = "{m}(the agent job's half of this PC)")]
    [TestCase(0x0F0FUL, "0-3, 8-11 (mask 0xF0F)", TestName = "{m}(two runs of processors)")]
    [TestCase(0b10101UL, "0, 2, 4 (mask 0x15)", TestName = "{m}(every other processor)")]
    [TestCase(ulong.MaxValue, "0-63 (mask 0xFFFFFFFFFFFFFFFF)", TestName = "{m}(all 64 a mask can hold)")]
    [TestCase(1UL << 63, "63 (mask 0x8000000000000000)", TestName = "{m}(the highest processor a mask can hold)")]
    public void Describing_AMask_NamesEveryProcessorItAllowsAndTheMaskItself(ulong mask, string said)
    {
        Assert.That(AllowedProcessors.Describing(mask), Is.EqualTo(said));
    }

    // No process has an empty affinity mask, but a reader that printed nothing for one would read as a run
    // nobody confined. Said, not guessed.
    [Test]
    public void Describing_AMaskThatAllowsNoProcessor_SaysNone()
    {
        Assert.That(AllowedProcessors.Describing(0), Is.EqualTo("none (mask 0x0)"));
    }

    // .NET reads a process's affinity on Windows and on Linux and nowhere else, so what macOS answers is
    // stated here rather than guessed. Said in one assertion that holds on every operating system, and not by
    // gating the test to a platform: a test that skips anywhere is the owner's (scripts/check.ps1).
    [Test]
    public void OfThisProcess_OnThisMachine_IsTheProcessorsItMayUse_OrSaysThisPlatformCannotAnswer()
    {
        var expected = OperatingSystem.IsMacOS()
            ? AllowedProcessors.NotReadableHere
            : AllowedProcessors.Describing(MaskOfThisProcess());

        Assert.That(AllowedProcessors.OfThisProcess(), Is.EqualTo(expected));
    }

    // The same fact read straight from the runtime, so the test compares what econ printed with its source
    // and not with a second copy of the code that printed it.
    private static ulong MaskOfThisProcess()
    {
        if (!OperatingSystem.IsWindows() && !OperatingSystem.IsLinux())
        {
            return 0;
        }

        using var thisProcess = Process.GetCurrentProcess();
        return unchecked((ulong)thisProcess.ProcessorAffinity.ToInt64());
    }
}
