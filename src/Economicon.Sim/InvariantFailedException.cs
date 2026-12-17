// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The world broke one or more of the rules it is held to. Thrown by <see cref="World.Advance"/> at the end
/// of the tick that broke them, listing every rule that check found broken rather than only the first, so one
/// failure says everything the tick got wrong. A number a system or an invariant could not hold comes out of
/// the tick it happened on, as the engine's own rule <see cref="InvariantFailure.Overflow"/> broken.
/// </summary>
/// <param name="message">What was broken, naming every invariant and module involved.</param>
/// <param name="innerException">What the failure came out of, where it came out of something.</param>
public sealed class InvariantFailedException(string message, Exception? innerException = null)
    : Exception(message, innerException)
{
    internal InvariantFailedException(long tick, IReadOnlyList<InvariantFailure> failures)
        : this(Saying(tick, failures))
    {
        Tick = tick;

        // The world checks with one list it keeps and clears, so the failure takes its own copy of it.
        Failures = [.. failures];
    }

    // One overflow is one broken rule and the tick stops there, so a failure of this kind always carries
    // exactly one. The original exception is kept as the inner one, so the operation that overflowed keeps
    // its own stack (work/m2-invariants-bundles/progress.md, T1).
    private InvariantFailedException(
        string part, NamespacedId source, NamespacedId module, long tick, OverflowException overflowed)
        : this(
            string.Create(
                CultureInfo.InvariantCulture,
                $"{part} '{source}' of module '{module}' overflowed on tick {tick}, which breaks the "
                + $"world's rule '{InvariantFailure.Overflow}': {overflowed.Message}"),
            overflowed)
    {
        Tick = tick;
        Failures = [InvariantFailure.Overflowed(source, module, tick, overflowed.Message)];
    }

    /// <summary>The tick whose state broke the rules.</summary>
    public long Tick { get; }

    /// <summary>Every rule that check found broken, in the world's check order.</summary>
    public IReadOnlyList<InvariantFailure> Failures { get; } = [];

    /// <summary>A number one of the world's systems could not hold.</summary>
    internal static InvariantFailedException OverflowedIn(
        NamespacedId system, NamespacedId module, long tick, OverflowException overflowed) =>
        new("System", system, module, tick, overflowed);

    /// <summary>A number one of the world's invariants could not hold while it was checking its rule.</summary>
    internal static InvariantFailedException OverflowedChecking(
        NamespacedId invariant, NamespacedId module, long tick, OverflowException overflowed) =>
        new("Invariant", invariant, module, tick, overflowed);

    // Composed culture-invariantly, so what a host prints and a test reads is the same on every machine. Only
    // the invariants' own messages are passed through, word for word.
    private static string Saying(long tick, IReadOnlyList<InvariantFailure> failures)
    {
        var saying = new StringBuilder();
        saying.Append(
            CultureInfo.InvariantCulture, $"The world broke {failures.Count} of its rules on tick {tick}:");
        for (var i = 0; i < failures.Count; i++)
        {
            var failure = failures[i];
            saying.Append(CultureInfo.InvariantCulture, $" invariant '{failure.Invariant}' of module ")
                .Append(CultureInfo.InvariantCulture, $"'{failure.Module}' says \"{failure.Message}\"")
                .Append(i == failures.Count - 1 ? '.' : ';');
        }

        return saying.ToString();
    }
}
