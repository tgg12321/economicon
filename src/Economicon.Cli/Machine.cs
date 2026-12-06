// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using System.Runtime.Intrinsics.X86;

namespace Economicon.Cli;

/// <summary>
/// The machine a benchmark scenario was measured on: the four facts a baseline is stored under
/// (work/m1-measurement/progress.md, T8). Hardware and system facts only, never a host or a user name,
/// because the baselines are committed to a public repository.
/// </summary>
public sealed record Machine(string Cpu, string Architecture, string Os, int LogicalProcessors)
{
    /// <summary>The machine this process runs on.</summary>
    /// <exception cref="InvalidOperationException">A fact cannot be read here.</exception>
    public static Machine OfThisProcess()
    {
        // CPUID is the processor's own answer and reads the same under every OS; sysctl is for the one machine
        // that has no CPUID, an ARM64 Mac. Each read is written out where its guard is: the platform analyzer
        // does not follow a guard into a lambda made outside it (T8).
        Func<int, (int Eax, int Ebx, int Ecx, int Edx)>? cpuIdLeaf =
            X86Base.IsSupported ? static leaf => X86Base.CpuId(leaf, 0) : null;
        Func<string?>? macOsCpuBrandString = OperatingSystem.IsMacOS() ? CpuModel.PrintedBySysctl : null;

        return Of(ArchitectureName(), OsFamily(), Environment.ProcessorCount, cpuIdLeaf, macOsCpuBrandString);
    }

    /// <summary>
    /// The machine the facts handed in describe. <paramref name="os"/> is none when the runtime reports an
    /// operating system no baseline is kept for; <paramref name="cpuIdLeaf"/> answers a CPUID leaf with its
    /// four registers, and <paramref name="macOsCpuBrandString"/> the line <c>sysctl</c> printed, each none on
    /// a machine that cannot answer it.
    /// </summary>
    /// <exception cref="InvalidOperationException">A fact cannot be read from what the machine answered.</exception>
    public static Machine Of(
        string architecture,
        string? os,
        int logicalProcessors,
        Func<int, (int Eax, int Ebx, int Ecx, int Edx)>? cpuIdLeaf,
        Func<string?>? macOsCpuBrandString)
    {
        if (os is null)
        {
            throw new InvalidOperationException(
                $"Cannot read the operating system family on {architecture}: a baseline is kept per windows, "
                + "linux or macos, and the runtime reports none of them.");
        }

        var (model, cameBack) = Model(cpuIdLeaf, macOsCpuBrandString);
        if (model is null)
        {
            throw new InvalidOperationException($"Cannot read the CPU model on {os} {architecture}: {cameBack}.");
        }

        return new Machine(model, architecture, os, logicalProcessors);
    }

    /// <summary>The one line the report and the baseline file show, so a person reads which machine it is.</summary>
    public override string ToString() => $"{Cpu}, {Architecture}, {Os}, {LogicalProcessors} logical processors";

    private static (string? Model, string CameBack) Model(
        Func<int, (int Eax, int Ebx, int Ecx, int Edx)>? cpuIdLeaf, Func<string?>? macOsCpuBrandString)
    {
        if (cpuIdLeaf is not null)
        {
            return CpuModel.FromCpuId(cpuIdLeaf);
        }

        return macOsCpuBrandString is not null
            ? CpuModel.FromSysctlLine(macOsCpuBrandString())
            : (null, "an x86 processor answers CPUID and macOS answers sysctl, and this machine is neither");
    }

    // The name T8's record writes the architecture under: the runtime's own, in the lower case the identity
    // is written in. An x64 process under emulation on an ARM64 machine runs at another speed, so what the
    // process is, not what the machine is, is the fact a baseline is kept under.
    private static string ArchitectureName() => RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant();

    // A baseline is kept per operating system family: the same PC measures 5 to 12 % apart under Windows and
    // under Linux (T8), so these are two machines. None when the runtime reports another family.
    private static string? OsFamily()
    {
        if (OperatingSystem.IsWindows())
        {
            return "windows";
        }

        if (OperatingSystem.IsLinux())
        {
            return "linux";
        }

        return OperatingSystem.IsMacOS() ? "macos" : null;
    }
}
