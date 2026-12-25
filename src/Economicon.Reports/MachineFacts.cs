// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using System.Runtime.Intrinsics.Arm;
using System.Runtime.Intrinsics.X86;

namespace Economicon.Reports;

/// <summary>
/// The machine a run was on, which its crash report names: what matches a crash to the hardware and the
/// system it happened on. Each fact is none where the machine could not answer it, never a guess and never
/// a reason for the report to fail.
/// </summary>
/// <remarks>
/// Hardware and system facts only, as a benchmark baseline keeps (<c>Economicon.Cli.Machine</c>): a report
/// is a file the owner may send on, so nothing here is a user name, a home folder or the name of the PC.
/// Read where the guard is installed, while the process is still well, because reading it is the one part of
/// a report that asks the operating system questions and starts a program of its own on macOS.
/// </remarks>
public sealed record MachineFacts
{
    /// <summary>The operating system and its version, or none where the runtime describes none.</summary>
    public string? System { get; init; }

    /// <summary>The processor's model, the architecture this process runs as, and how many cores it sees.</summary>
    public string? Processor { get; init; }

    /// <summary>The memory this process could use at its most, which on a PC is what the machine has.</summary>
    public string? Memory { get; init; }

    /// <summary>
    /// The graphics device the run was drawing with, or none where it never made one. Only the host knows
    /// it, and only once the device is created, so it is published then rather than read here.
    /// </summary>
    public string? GraphicsDevice { get; init; }

    /// <summary>The driver behind that device, published with it and none for the same reason.</summary>
    public string? GraphicsDriver { get; init; }

    /// <summary>
    /// The machine this process is on. The graphics device and driver are left unknown: a host publishes
    /// them once it has made the device.
    /// </summary>
    public static MachineFacts OfThisMachine() =>
        Of(() => RuntimeInformation.OSDescription, ProcessorOfThisMachine, MemoryOfThisProcess);

    /// <summary>
    /// The machine the readers handed in describe, each read on its own: a fact whose reader answers nothing,
    /// answers only spaces or fails is recorded as not known, and the rest are recorded all the same.
    /// </summary>
    public static MachineFacts Of(Func<string?> system, Func<string?> processor, Func<string?> memory)
    {
        ArgumentNullException.ThrowIfNull(system);
        ArgumentNullException.ThrowIfNull(processor);
        ArgumentNullException.ThrowIfNull(memory);

        return new MachineFacts
        {
            System = Answered(system),
            Processor = Answered(processor),
            Memory = Answered(memory),
        };
    }

    // The line the report holds for this processor: its model, the architecture the process itself runs as
    // (an x64 process emulated on an ARM64 machine is a different run), and the cores it sees. Each read is
    // written out where its guard is, as Economicon.Cli.Machine does: the platform analyzer does not follow
    // a guard into a lambda made outside it.
    private static string? ProcessorOfThisMachine()
    {
        var (model, cameBack) = ModelOfThisProcessor();
        var architecture = RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant();
        return FormattableString.Invariant(
            $"{model ?? cameBack}, {architecture}, {Environment.ProcessorCount} logical processors");
    }

    private static (string? Model, string CameBack) ModelOfThisProcessor()
    {
        if (X86Base.IsSupported)
        {
            return CpuModel.FromCpuId(static leaf => X86Base.CpuId(leaf, 0));
        }

        if (OperatingSystem.IsMacOS())
        {
            return CpuModel.FromSysctlLine(CpuModel.PrintedBySysctl());
        }

        return OperatingSystem.IsLinux() && ArmBase.IsSupported
            ? CpuModel.FromLinuxArmIdRegister(CpuModel.PublishedByLinuxOnArm())
            : (null, "a processor that reports no model");
    }

    // What the runtime would let this process use at its most. On a PC with no limit set that is the memory
    // the machine has, and under a limit - a container, a job object - it is the limit, which is the number
    // that explains a run that ran out (https://learn.microsoft.com/en-us/dotnet/api/system.gcmemoryinfo).
    private static string MemoryOfThisProcess()
    {
        const long BytesPerMebibyte = 1024 * 1024;
        var available = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / BytesPerMebibyte;
        return FormattableString.Invariant($"{available:N0} MiB available to this process");
    }

    private static string? Answered(Func<string?> fact)
    {
        string? answer;
        try
        {
            answer = fact();
        }
        catch (Exception)
        {
            // The top of a report's own reading: a machine that cannot answer one fact - no such counter, a
            // program that is not there, a permission refused - costs that line of the report and not the
            // report, which is the last thing the process writes.
            return null;
        }

        return string.IsNullOrWhiteSpace(answer) ? null : answer;
    }
}
