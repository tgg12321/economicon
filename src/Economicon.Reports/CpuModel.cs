// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.Diagnostics;
using System.Text;

namespace Economicon.Reports;

/// <summary>
/// The CPU's model, as the processor itself reports it on x86 and as the system reports it on ARM64
/// (work/m1-measurement/progress.md, T8). Everything past the raw read is a pure function of what came back,
/// so a test on any machine can feed it what another machine answered.
/// </summary>
/// <remarks>
/// Here rather than beside the benchmark baselines that first needed it, because a crash report names the
/// processor too (work/crash-reports/progress.md, T3) and the engine keeps one answer to what this processor
/// is. It cannot live in Economicon.Core: that assembly simulates, and what machine a run is on may never
/// reach a simulation.
/// </remarks>
public static class CpuModel
{
    // CPUID's leaf 0x80000000 answers with the highest extended leaf the processor has, and the 48 bytes of
    // the brand string are the four registers of each of 0x80000002, 0x80000003 and 0x80000004.
    private const int HighestExtendedLeaf = unchecked((int)0x80000000);
    private const uint FirstBrandLeaf = 0x80000002;
    private const uint LastBrandLeaf = 0x80000004;
    private const int BrandLeaves = 3;
    private const int BytesPerLeaf = 16;

    private const string SysctlKey = "machdep.cpu.brand_string";

    // MIDR_EL1, which Linux gives every program to read (kernel documentation, "ARM64 CPU Feature Registers").
    private const string LinuxArmIdRegister = "/sys/devices/system/cpu/cpu0/regs/identification/midr_el1";

    /// <summary>
    /// The model from the processor's own brand string, and what came back for a message when it reports no
    /// name. <paramref name="leaf"/> answers a CPUID leaf with its four registers.
    /// </summary>
    public static (string? Model, string CameBack) FromCpuId(Func<int, (int Eax, int Ebx, int Ecx, int Edx)> leaf)
    {
        var highest = (uint)leaf(HighestExtendedLeaf).Eax;
        if (highest < LastBrandLeaf)
        {
            return (null, $"CPUID reports {Hexadecimal(highest)} as its highest extended leaf, below the "
                + $"{Hexadecimal(LastBrandLeaf)} the brand string needs");
        }

        Span<byte> brand = stackalloc byte[BrandLeaves * BytesPerLeaf];
        for (var number = 0; number < BrandLeaves; number++)
        {
            var (eax, ebx, ecx, edx) = leaf(unchecked((int)FirstBrandLeaf) + number);
            var registers = brand.Slice(number * BytesPerLeaf, BytesPerLeaf);
            BinaryPrimitives.WriteInt32LittleEndian(registers, eax);
            BinaryPrimitives.WriteInt32LittleEndian(registers[sizeof(int)..], ebx);
            BinaryPrimitives.WriteInt32LittleEndian(registers[(2 * sizeof(int))..], ecx);
            BinaryPrimitives.WriteInt32LittleEndian(registers[(3 * sizeof(int))..], edx);
        }

        // Intel and AMD specify the string as zero-terminated, "however this is not always the case" (CPUID,
        // in T8's record), so a name of all 48 bytes has nothing to cut at.
        var zero = brand.IndexOf((byte)0);
        var raw = Encoding.ASCII.GetString(zero < 0 ? brand : brand[..zero]);
        return (Normalised(raw), $"CPUID leaves {Hexadecimal(FirstBrandLeaf)} to {Hexadecimal(LastBrandLeaf)} report '{raw}'");
    }

    /// <summary>
    /// The model from the line <c>sysctl</c> printed, and what came back for a message when it printed none.
    /// </summary>
    public static (string? Model, string CameBack) FromSysctlLine(string? line) => line is null
        ? (null, $"sysctl -n {SysctlKey} printed no line")
        : (Normalised(line), $"sysctl -n {SysctlKey} printed '{line}'");

    /// <summary>The line <c>sysctl -n machdep.cpu.brand_string</c> prints on macOS, or none.</summary>
    // A program found on PATH, started once per run and before anything is measured: T8 chose it over a
    // native call into libSystem, whose signature can only be checked on a Mac, where a wrong one crashes.
    public static string? PrintedBySysctl()
    {
        ProcessStartInfo start = new("sysctl", ["-n", SysctlKey])
        {
            RedirectStandardOutput = true,
            UseShellExecute = false,
        };

        using var sysctl = Process.Start(start);
        if (sysctl is null)
        {
            return null;
        }

        var line = sysctl.StandardOutput.ReadLine();
        sysctl.WaitForExit();
        return sysctl.ExitCode == 0 ? line : null;
    }

    /// <summary>
    /// The model from the ID register Linux published, and what came back for a message when it published none.
    /// </summary>
    // An ARM processor has no name to report: the register's implementer, part and revision are its identity,
    // so the number is written as it is, never looked up in a list that would need every new part added.
    public static (string? Model, string CameBack) FromLinuxArmIdRegister(string? register) =>
        string.IsNullOrWhiteSpace(register)
            ? (null, $"{LinuxArmIdRegister} holds no ID register")
            : ($"ARM processor {register.Trim()}", $"{LinuxArmIdRegister} holds '{register}'");

    /// <summary>What Linux on ARM64 publishes of the first core's ID register, or none.</summary>
    public static string? PublishedByLinuxOnArm() =>
        File.Exists(LinuxArmIdRegister) ? File.ReadAllText(LinuxArmIdRegister) : null;

    // Each source pads the name its own way, and the brand string itself "frequently contains multiple
    // leading, trailing or middle spaces" (CPUID, in T8's record): with those gone, every source of the same
    // processor reads the same. A name of nothing but spaces is no name.
    private static string? Normalised(string raw)
    {
        var model = string.Join(' ', raw.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return model.Length == 0 ? null : model;
    }

    private static string Hexadecimal(uint leaf) => $"0x{leaf:x8}";
}
