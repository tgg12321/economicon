// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.CompilerServices;

namespace TestMod.Throws;

/// <summary>
/// The mod's own code, as a crash report has to see it: a method that throws, and one that calls through to
/// whatever it is handed, so a stack can be made that passes through one mod's code on its way out of
/// another's.
/// </summary>
public static class Jams
{
    /// <summary>Throws from this mod's own code.</summary>
    // Never inlined: a frame the JIT folds into its caller is not in the stack trace, and the frame of this
    // mod's assembly is the whole point of the method.
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Now() => throw new InvalidOperationException("the till jammed");

    /// <summary>Calls <paramref name="work"/>, leaving this mod's own frame under whatever it throws.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Through(Action work)
    {
        ArgumentNullException.ThrowIfNull(work);
        work();
    }
}
