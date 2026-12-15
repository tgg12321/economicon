// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// An invariant threw instead of reporting what it found: a bug in the invariant, not a rule the world broke.
/// It escapes <see cref="World.Advance"/> as an engine error, naming the invariant and the module to go and
/// look at, so <see cref="InvariantFailedException"/> keeps meaning exactly "a rule this world was given is
/// broken" (work/m2-invariants-bundles/questions.md, A2).
/// </summary>
/// <param name="message">What happened, naming the invariant and its module.</param>
/// <param name="innerException">What the invariant threw.</param>
public sealed class InvariantThrewException(string message, Exception? innerException = null)
    : Exception(message, innerException)
{
    internal InvariantThrewException(NamespacedId invariant, NamespacedId module, long tick, Exception cause)
        : this(
            string.Create(
                CultureInfo.InvariantCulture,
                $"Invariant '{invariant}' of module '{module}' threw on tick {tick}: {cause.Message}"),
            cause)
    {
        Invariant = invariant;
        Module = module;
        Tick = tick;
    }

    /// <summary>The ID of the invariant that threw.</summary>
    public NamespacedId Invariant { get; }

    /// <summary>The ID of the module that registered the invariant.</summary>
    public NamespacedId Module { get; }

    /// <summary>The tick the invariant was checking.</summary>
    public long Tick { get; }
}
