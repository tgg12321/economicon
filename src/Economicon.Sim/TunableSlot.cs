// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// One tunable of a world being built, whatever its value's type: what the module declared, and the row of
/// <see cref="Tunables.Store"/> the value lives in once every module has registered and the rows are in
/// ordinal ID order. The numbers are the <see cref="long"/> bits of the value's type, which is how the one
/// column of the store holds both types.
/// </summary>
internal sealed class TunableSlot
{
    internal required NamespacedId Id { get; init; }

    /// <summary>The module that registered it, which is what a load error about a shared ID names.</summary>
    internal required NamespacedId Module { get; init; }

    internal required TunableValueType Type { get; init; }

    internal required long Minimum { get; init; }

    internal required long Maximum { get; init; }

    internal required long Default { get; init; }

    /// <summary>
    /// The row of the tunables store the value lives in, set when the world's rows are put in ID order.
    /// </summary>
    internal int Row { get; set; }
}
