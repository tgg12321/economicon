// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Economicon.Content;

namespace Economicon.Mods;

/// <summary>
/// What loading one assembly out of a pack produced: the assembly and the bytes it was loaded from, or the
/// refusal that says why neither is there.
/// </summary>
/// <param name="Assembly">The loaded assembly, or <see langword="null"/> when the load was refused.</param>
/// <param name="Bytes">
/// The bytes the assembly was loaded from, exactly as the pack read them, so a caller can hash what actually
/// ran rather than re-reading a file that may have changed since. Empty when the load was refused.
/// </param>
/// <param name="Error">The refusal, or <see langword="null"/> when the assembly loaded.</param>
public readonly record struct PackAssemblyResult(
    Assembly? Assembly,
    ReadOnlyMemory<byte> Bytes,
    ContentError? Error)
{
    public bool Ok => Error is null;

    /// <summary>
    /// The type the loaded assembly declares under <paramref name="name"/>, or <see langword="null"/> when it
    /// declares none or the load was refused.
    /// </summary>
    // Every look into a mod's assembly goes through the loader, so no caller of the loader needs trimming
    // annotations of its own: the loaded members are declared reachable here, in the one project that is
    // marked for it (work/m6-mod-loader/progress.md, T1).
    [return: DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)]
    [UnconditionalSuppressMessage(
        "Trimming",
        "IL2026:RequiresUnreferencedCode",
        Justification = "A mod's assembly is loaded at run time from a pack, so no trimmer ever saw its "
            + "types; the only trimmed build the engine ships refuses mod code outright (PackCode.Load).")]
    [UnconditionalSuppressMessage(
        "Trimming",
        "IL2073:MissingDynamicallyAccessedMembers",
        Justification = "Same: the type comes from an assembly outside any trimmer's view, so there is "
            + "nothing for the trimmer to keep and nothing it could have removed.")]
    public Type? TypeNamed(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return Assembly?.GetType(name, throwOnError: false);
    }
}
