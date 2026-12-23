// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.Text;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The four facts a baseline is stored under. The reads a machine answers differently (CPUID on x86, sysctl
/// on an ARM64 Mac, the published ID register on ARM64 Linux) are handed in, so every case is tested on every runner.
/// </summary>
public class MachineTests
{
    private const int HighestExtendedLeaf = unchecked((int)0x80000000);
    private const int FirstBrandLeaf = unchecked((int)0x80000002);
    private const int LastBrandLeaf = unchecked((int)0x80000004);
    private const int BrandStringBytes = 48;
    private const int BytesPerLeaf = 16;

    private const string ThisPcsCpu = "AMD Ryzen 9 9950X3D 16-Core Processor";

    // The padding each source adds (work/m1-measurement/progress.md, T8): CPUID on this PC pads the name to
    // 47 bytes with spaces and ends it with a zero, /proc/cpuinfo on the same PC puts one space in front, and
    // the brand string "frequently contains multiple leading, trailing or middle spaces".
    [TestCase("AMD Ryzen 9 9950X3D 16-Core Processor          ")]
    [TestCase(" AMD Ryzen 9 9950X3D 16-Core Processor")]
    [TestCase("AMD  Ryzen 9  9950X3D 16-Core Processor")]
    public void Of_TheBrandStringThisPcsProcessorReports_ReadsItsModelWithoutThePadding(string brandString)
    {
        var machine = Machine.Of("x64", "windows", 32, AProcessorReporting(brandString), null, null);

        Assert.That(machine, Is.EqualTo(new Machine(ThisPcsCpu, "x64", "windows", 32)));
    }

    // Intel and AMD specify the brand string as zero-terminated, "however this is not always the case"
    // (CPUID, in T8's record): a name of exactly 48 bytes has no zero to cut at.
    [Test]
    public void Of_ABrandStringFillingEveryByteOfTheLeaves_ReadsAllOfIt()
    {
        const string fortyEightBytes = "Imaginary 48-Byte Processor Brand String Padless";

        var machine = Machine.Of("x64", "linux", 16, AProcessorReporting(fortyEightBytes), null, null);

        Assert.That(machine.Cpu, Is.EqualTo(fortyEightBytes));
    }

    [Test]
    public void Of_WhatSysctlPrintsOnAnArm64Mac_ReadsItsModel()
    {
        var machine = Machine.Of("arm64", "macos", 3, null, () => " Apple M1 Pro", null);

        Assert.That(machine, Is.EqualTo(new Machine("Apple M1 Pro", "arm64", "macos", 3)));
    }

    // Nothing may guess a fact: a machine that cannot be read would otherwise share one baseline entry with
    // every other machine that cannot, which is the quiet wrong answer the identity exists to prevent (T8).
    [Test]
    public void Of_AProcessorWhoseLeavesStopBelowTheBrandString_ThrowsNamingTheCpuModel()
    {
        var cpuIdLeaf = AProcessorReporting(ThisPcsCpu, highestExtendedLeaf: unchecked((int)0x80000001));

        Assert.That(
            () => Machine.Of("x64", "linux", 4, cpuIdLeaf, null, null),
            Throws.InvalidOperationException.With.Message.EqualTo(
                "Cannot read the CPU model on linux x64: CPUID reports 0x80000001 as its highest extended "
                + "leaf, below the 0x80000004 the brand string needs."));
    }

    [Test]
    public void Of_ABrandStringOfNothingButPadding_ThrowsNamingTheCpuModel()
    {
        Assert.That(
            () => Machine.Of("x64", "windows", 32, AProcessorReporting("   "), null, null),
            Throws.InvalidOperationException.With.Message.EqualTo(
                "Cannot read the CPU model on windows x64: CPUID leaves 0x80000002 to 0x80000004 report '   '."));
    }

    [Test]
    public void Of_SysctlPrintingNoLine_ThrowsNamingTheCpuModel()
    {
        Assert.That(
            () => Machine.Of("arm64", "macos", 3, null, () => null, null),
            Throws.InvalidOperationException.With.Message.EqualTo(
                "Cannot read the CPU model on macos arm64: sysctl -n machdep.cpu.brand_string printed no line."));
    }

    // The file ends in a newline, which must not reach the one-line identity a baseline is stored under.
    [Test]
    public void Of_TheIdRegisterLinuxPublishesOnArm64_ReadsItAsTheModel()
    {
        var machine = Machine.Of("arm64", "linux", 4, null, null, () => "0x00000000410fd490\n");

        Assert.That(machine, Is.EqualTo(new Machine("ARM processor 0x00000000410fd490", "arm64", "linux", 4)));
    }

    [TestCase(null)]
    [TestCase("\n")]
    public void Of_LinuxOnArm64PublishingNoIdRegister_ThrowsNamingTheCpuModel(string? register)
    {
        Assert.That(
            () => Machine.Of("arm64", "linux", 4, null, null, () => register),
            Throws.InvalidOperationException.With.Message.EqualTo(
                "Cannot read the CPU model on linux arm64: "
                + "/sys/devices/system/cpu/cpu0/regs/identification/midr_el1 holds no ID register."));
    }

    // Windows on ARM64: no CPUID, sysctl or published register. A stated boundary with a clear message, not a
    // silent gap (T8); nothing in the repo or its CI runs there.
    [Test]
    public void Of_AMachineThatAnswersNoneOfTheThreeReads_ThrowsNamingTheCpuModel()
    {
        Assert.That(
            () => Machine.Of("arm64", "windows", 8, null, null, null),
            Throws.InvalidOperationException.With.Message.EqualTo(
                "Cannot read the CPU model on windows arm64: an x86 processor answers CPUID, macOS answers sysctl "
                + "and Linux on ARM64 publishes an ID register, and this machine is none of them."));
    }

    [Test]
    public void Of_AnOperatingSystemNoBaselineIsKeptFor_ThrowsNamingTheOperatingSystemFamily()
    {
        Assert.That(
            () => Machine.Of("x64", null, 32, AProcessorReporting(ThisPcsCpu), null, null),
            Throws.InvalidOperationException.With.Message.EqualTo(
                "Cannot read the operating system family on x64: a baseline is kept per windows, linux or "
                + "macos, and the runtime reports none of them."));
    }

    // The real read, the only test that touches this machine's own hardware: the x64 jobs run the
    // CPUID path, the macOS job the sysctl one and the ARM64 Linux job the ID register, so every path is read for real somewhere. The
    // identity read goes in each assertion's message, so a red job shows what came back (T8).
    [Test]
    public void OfThisProcess_OnThisMachine_HoldsTheFourFactsABaselineIsKeptUnder()
    {
        var machine = Machine.OfThisProcess();

        Assert.That(machine.Cpu, Is.Not.Empty, machine.ToString());
        Assert.That(machine.Architecture, Is.AnyOf("x64", "arm64"), machine.ToString());
        Assert.That(machine.Os, Is.AnyOf("windows", "linux", "macos"), machine.ToString());
        Assert.That(machine.LogicalProcessors, Is.GreaterThan(0), machine.ToString());
    }

    // A baseline is compared by the four facts, so a fact that reads differently in one process than in the
    // next would orphan every entry it wrote.
    [Test]
    public void OfThisProcess_TwoReadsInOneProcess_AreEqual()
    {
        var read = Machine.OfThisProcess();

        Assert.That(Machine.OfThisProcess(), Is.EqualTo(read), read.ToString());
    }

    // The baselines are committed to a public repository: whoever runs the benchmark must not be in them.
    [Test]
    public void OfThisProcess_OnThisMachine_HoldsNeitherTheMachineNorTheUserName()
    {
        var identity = Machine.OfThisProcess().ToString();

        Assert.That(identity, Does.Not.Contain(Environment.MachineName).IgnoreCase);
        Assert.That(identity, Does.Not.Contain(Environment.UserName).IgnoreCase);
    }

    [Test]
    public void ToString_AMachine_ReadsAsTheOneLineAReportShows()
    {
        var machine = new Machine(ThisPcsCpu, "x64", "windows", 32);

        Assert.That(machine.ToString(), Is.EqualTo($"{ThisPcsCpu}, x64, windows, 32 logical processors"));
    }

    private static Func<int, (int Eax, int Ebx, int Ecx, int Edx)> AProcessorReporting(string brandString) =>
        AProcessorReporting(brandString, LastBrandLeaf);

    /// <summary>
    /// A processor whose brand-string leaves report <paramref name="brandString"/>, zero-padded to the 48
    /// bytes the three leaves hold, and whose highest extended leaf is <paramref name="highestExtendedLeaf"/>.
    /// </summary>
    private static Func<int, (int Eax, int Ebx, int Ecx, int Edx)> AProcessorReporting(
        string brandString, int highestExtendedLeaf)
    {
        var brand = new byte[BrandStringBytes];
        Encoding.ASCII.GetBytes(brandString).CopyTo(brand, 0);
        return leaf => leaf == HighestExtendedLeaf
            ? (highestExtendedLeaf, 0, 0, 0)
            : (Register(brand, leaf, 0), Register(brand, leaf, 1), Register(brand, leaf, 2), Register(brand, leaf, 3));
    }

    private static int Register(byte[] brand, int leaf, int number) =>
        BinaryPrimitives.ReadInt32LittleEndian(brand.AsSpan(((leaf - FirstBrandLeaf) * BytesPerLeaf) + (number * sizeof(int))));
}
