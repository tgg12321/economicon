// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace Economicon.Cli;

/// <summary>
/// The processors a run was allowed to use, for the report to print. The machine a baseline is stored under
/// holds how many processors a run may use and not which ones (work/m1-measurement/questions.md, A12), and on
/// this PC which ones is what tells two confined runs apart: the agent job gives agents the processors that do
/// not share the game's L3 cache, and work on the other CCD costs a cache-hungry thread about 1 % where work
/// on the same CCD costs it about 7x (scripts/agent-job.ps1, header).
/// </summary>
public static class AllowedProcessors
{
    /// <summary>
    /// What the report says where the processors a process may use cannot be read. .NET reads a process's
    /// affinity on Windows and on Linux only: <c>Process.ProcessorAffinity</c> is declared supported on those
    /// two and on no other
    /// (https://learn.microsoft.com/en-us/dotnet/api/system.diagnostics.process.processoraffinity, read
    /// 2026-12-07).
    /// </summary>
    public const string NotReadableHere =
        "not readable here: .NET reads a process's affinity on windows and linux only";

    /// <summary>The processors this process may use, as the report prints them.</summary>
    public static string OfThisProcess()
    {
        if (!OperatingSystem.IsWindows() && !OperatingSystem.IsLinux())
        {
            return NotReadableHere;
        }

        using var thisProcess = Process.GetCurrentProcess();

        // The mask is as wide as a pointer and the numbers in it are group-relative, so on a machine of more
        // than one processor group (over 64 logical processors) it describes one group and the numbers are
        // that group's (https://learn.microsoft.com/en-us/windows/win32/procthread/processor-groups, read
        // 2026-12-07: "A logical processor is identified by its group number and its group-relative processor
        // number... Numeric processor numbers used by legacy functions are group-relative"). Nothing in this
        // repo measures on such a machine; the machine line beside this one prints the count the runtime
        // reports, which is what would not add up there.
        // Through nuint and not ToInt64: the mask is a bit pattern and not a number, and in a 32-bit process
        // ToInt64 would sign-extend a mask with its top bit set into 32 processors nobody allowed.
        return Describing(unchecked((nuint)thisProcess.ProcessorAffinity));
    }

    /// <summary>
    /// Every processor <paramref name="mask"/> allows, runs of them written as ranges, and the mask itself:
    /// the form <c>scripts/agent-job.ps1 -Show</c> prints, so the two can be read against each other.
    /// </summary>
    public static string Describing(ulong mask)
    {
        var processors = new StringBuilder();
        var processor = 0;
        while (processor < 64)
        {
            if ((mask & (1UL << processor)) == 0)
            {
                processor++;
                continue;
            }

            var first = processor;
            while (processor < 64 && (mask & (1UL << processor)) != 0)
            {
                processor++;
            }

            if (processors.Length > 0)
            {
                processors.Append(", ");
            }

            var last = processor - 1;
            if (first == last)
            {
                processors.Append(CultureInfo.InvariantCulture, $"{first}");
            }
            else
            {
                processors.Append(CultureInfo.InvariantCulture, $"{first}-{last}");
            }
        }

        if (processors.Length == 0)
        {
            processors.Append("none");
        }

        return processors.Append(CultureInfo.InvariantCulture, $" (mask 0x{mask:X})").ToString();
    }
}
