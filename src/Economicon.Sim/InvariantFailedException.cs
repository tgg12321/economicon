// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;

namespace Economicon.Sim;

/// <summary>
/// The world broke one or more of the rules its modules gave it. Thrown by <see cref="World.Advance"/> at the
/// end of the tick that broke them, listing every rule that check found broken rather than only the first, so
/// one failure says everything the tick got wrong.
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

    /// <summary>The tick whose state broke the rules.</summary>
    public long Tick { get; }

    /// <summary>Every rule that check found broken, in the world's check order.</summary>
    public IReadOnlyList<InvariantFailure> Failures { get; } = [];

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
