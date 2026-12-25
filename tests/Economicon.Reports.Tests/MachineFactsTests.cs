// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Reports.Tests;

/// <summary>
/// The machine a crash report names. Each fact is read on its own, because a machine that cannot answer one
/// of them - a system without the counter, a processor that reports no name - must cost that line of the
/// report and not the report.
/// </summary>
public class MachineFactsTests
{
    [Test]
    public void OfThisMachine_OnThePcTheTestsRunOn_AnswersTheSystemTheProcessorAndTheMemory()
    {
        var machine = MachineFacts.OfThisMachine();

        Assert.Multiple(() =>
        {
            Assert.That(machine.System, Is.Not.Null.And.Not.Empty);
            Assert.That(machine.Processor, Is.Not.Null.And.Not.Empty);
            Assert.That(machine.Memory, Is.Not.Null.And.Not.Empty);
        });
    }

    // The graphics device is created long after the guard is installed and only the host knows it, so the
    // machine a report names holds whatever the host published and nothing where it published none.
    [Test]
    public void OfThisMachine_BeforeAnyGraphicsDeviceIsMade_LeavesTheDeviceAndDriverNotKnown()
    {
        var machine = MachineFacts.OfThisMachine();

        Assert.Multiple(() =>
        {
            Assert.That(machine.GraphicsDevice, Is.Null);
            Assert.That(machine.GraphicsDriver, Is.Null);
        });
    }

    [Test]
    public void Of_WhereTheSystemCannotAnswerAFact_LeavesThatFactNotKnownAndKeepsTheRest()
    {
        var machine = MachineFacts.Of(
            system: () => "Windows the Fourth",
            processor: () => throw new PlatformNotSupportedException("no counter here"),
            memory: () => "64 GiB");

        Assert.Multiple(() =>
        {
            Assert.That(machine.System, Is.EqualTo("Windows the Fourth"));
            Assert.That(machine.Processor, Is.Null);
            Assert.That(machine.Memory, Is.EqualTo("64 GiB"));
        });
    }

    [Test]
    public void Of_WhereTheSystemAnswersNothingAtAllForAFact_LeavesItNotKnown()
    {
        var machine = MachineFacts.Of(system: () => null, processor: () => "  ", memory: () => "64 GiB");

        Assert.Multiple(() =>
        {
            Assert.That(machine.System, Is.Null);
            Assert.That(machine.Processor, Is.Null);
            Assert.That(machine.Memory, Is.EqualTo("64 GiB"));
        });
    }
}
