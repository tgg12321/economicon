// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;

namespace Economicon.Reports;

/// <summary>
/// Which mods an error passed through, read off the error's own stack. Each frame is asked which assembly it
/// was built from, and a frame built from the assembly a mod's own code is in belongs to that mod.
/// </summary>
/// <remarks>
/// The assembly is compared as the run loaded it and not by name or by file: a pack's code is loaded into a
/// context of that pack's own (<c>Economicon.Mods.PackAssemblies</c>), so two packs shipping the same file
/// are two assemblies here and each is named as itself. A mod whose own code reaches a private library its
/// pack carries is still named by the frame below that library's, which is the call its own code made.
/// </remarks>
internal static class ModsInTheStack
{
    /// <summary>
    /// The mods behind <paramref name="error"/>, innermost first: the mod the error was raised in comes
    /// first, then each further mod the stack passed through on its way out, once each. Empty where no mod's
    /// code is in it.
    /// </summary>
    /// <remarks>
    /// The errors inside the error are walked before the error itself and the deepest one first, because the
    /// engine hands a failure on wrapped in what it was doing: the raise a reader is looking for is in the
    /// error at the bottom of that chain, not in the one at the top.
    /// </remarks>
    internal static ImmutableArray<ModInTheRun> Behind(Exception error, ImmutableArray<ModInTheRun> mods)
    {
        // IsDefaultOrEmpty, not Length: a run that handed over an array it never made must not take the
        // report down with it, as the pack list it publishes may not either (ReportJson).
        if (mods.IsDefaultOrEmpty)
        {
            return [];
        }

        var found = ImmutableArray.CreateBuilder<ModInTheRun>();
        Walk(error, mods, found, CrashManifest.InnerErrorDepth);
        return found.DrainToImmutable();
    }

    private static void Walk(
        Exception error,
        ImmutableArray<ModInTheRun> mods,
        ImmutableArray<ModInTheRun>.Builder found,
        int depth)
    {
        if (depth > 0)
        {
            foreach (var inside in InnerErrors.Of(error))
            {
                Walk(inside, mods, found, depth - 1);
            }
        }

        // fNeedFileInfo false: the file and line of a frame cost the debug symbols a read each and say
        // nothing about which mod the frame belongs to.
        foreach (var frame in new StackTrace(error, fNeedFileInfo: false).GetFrames())
        {
            if (ModOf(frame, mods) is { } mod && !found.Contains(mod))
            {
                found.Add(mod);
            }
        }
    }

    [UnconditionalSuppressMessage(
        "Trimming",
        "IL2026:RequiresUnreferencedCode",
        Justification = "The method behind a frame is the only way to the assembly it was built from, and "
            + "DiagnosticMethodInfo, which a trimmed build keeps, names the declaring type and not its "
            + "assembly. A trimmed build is the native one games ship as, and that build loads no pack's "
            + "code at all (RuntimeFeature.IsDynamicCodeSupported, in Economicon.Mods.PackCodeSet): it has "
            + "no mods to name, so a frame whose method the trimmer dropped costs such a run nothing. See "
            + "work/crash-reports/progress.md, T7.")]
    private static ModInTheRun? ModOf(StackFrame frame, ImmutableArray<ModInTheRun> mods)
    {
        if (frame.GetMethod()?.Module.Assembly is not { } assembly)
        {
            return null;
        }

        foreach (var mod in mods)
        {
            if (mod.Code.Assembly == assembly)
            {
                return mod;
            }
        }

        return null;
    }
}
