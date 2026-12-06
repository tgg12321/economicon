// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.Text;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The four facts a baseline is stored under. The reads a machine answers differently (CPUID on x86, sysctl
/// on an ARM64 Mac) are handed in, so every case is tested on every runner.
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
        var machine = Machine.Of("x64", "windows", 32, AProcessorReporting(brandString), null);

        Assert.That(machine, Is.EqualTo(new Machine(ThisPcsCpu, "x64", "windows", 32)));
    }

    // Intel and AMD specify the brand string as zero-terminated, "however this is not always the case"
    // (CPUID, in T8's record): a name of exactly 48 bytes has no zero to cut at.
    [Test]
    public void Of_ABrandStringFillingEveryByteOfTheLeaves_ReadsAllOfIt()
    {
        const string fortyEightBytes = "Imaginary 48-Byte Processor Brand String Padless";

        var machine = Machine.Of("x64", "linux", 16, AProcessorReporting(fortyEightBytes), null);

        Assert.That(machine.Cpu, Is.EqualTo(fortyEightBytes));
    }

    [Test]
    public void Of_WhatSysctlPrintsOnAnArm64Mac_ReadsItsModel()
    {
        var machine = Machine.Of("arm64", "macos", 3, null, () => " Apple M1 Pro");

        Assert.That(machine, Is.EqualTo(new Machine("Apple M1 Pro", "arm64", "macos", 3)));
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
