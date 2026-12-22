// SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Mods;

/// <summary>
/// What loading one assembly out of a pack produced: the assembly, the bytes it was loaded from and the
/// modules it declares, or the refusal that says why none of them is there.
/// </summary>
/// <param name="Assembly">The loaded assembly, or <see langword="null"/> when the load was refused.</param>
/// <param name="Bytes">
/// The bytes the assembly was loaded from, exactly as the pack read them, so a caller can hash what actually
/// ran rather than re-reading a file that may have changed since. Empty when the load was refused.
/// </param>
/// <param name="Tier">
/// The determinism tier of the assembly's <see cref="SimAssemblyAttribute"/> stamp, which the build writes and
/// a manifest can never claim (design section 5). Null when the load was refused.
/// </param>
/// <param name="Modules">
/// One factory per module the assembly declares, in the order it declared them. Each call makes a new module,
/// so a caller can read a module's identity and still register a fresh one into a world.
/// </param>
/// <param name="Error">The refusal, or <see langword="null"/> when the assembly loaded.</param>
public readonly record struct PackAssemblyResult(
    Assembly? Assembly,
    ReadOnlyMemory<byte> Bytes,
    SimTier? Tier,
    IReadOnlyList<Func<IModule>> Modules,
    ContentError? Error)
{
    public bool Ok => Error is null;
}
