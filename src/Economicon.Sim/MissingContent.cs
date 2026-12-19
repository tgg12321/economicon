// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;

namespace Economicon.Sim;

/// <summary>
/// What a saved state needs and the content loaded here has not: the packs that are gone whole, and every
/// <c>pack:name</c> the saved state still refers to, with how many of its references name it. A load that
/// gives one of these restored nothing and left the world exactly as it was, so a game reads this, tells the
/// player which packs the save wants, and carries on with the world it has (design section 6).
/// </summary>
public sealed class MissingContent
{
    // The most packs or names the reason spells out before it says how many more there are: a refusal that
    // names what is missing without printing a whole content database (.claude/rules/visibility.md, output
    // is bounded). The lists themselves are whole, for a game that shows its own.
    private const int Spelled = 8;

    internal MissingContent(IReadOnlyList<string> packs, IReadOnlyList<MissingContentId> ids)
    {
        Packs = packs;
        Ids = ids;
        Reason = ReasonFor(packs, ids);
    }

    /// <summary>
    /// The packs the saved state needs and no pack loaded here stands in for: a pack is one of these when
    /// not one name the save held under it is content loaded here, in pack ID order. A pack that is loaded
    /// and no longer holds a def the save refers to is not here; that def is in <see cref="Ids"/>.
    /// </summary>
    public IReadOnlyList<string> Packs { get; }

    /// <summary>
    /// Every piece of content the saved state still refers to and the content loaded here has not, with the
    /// references to each counted apart for its stores and for its commands, in <c>pack:name</c> order.
    /// </summary>
    public IReadOnlyList<MissingContentId> Ids { get; }

    /// <summary>
    /// What is missing as one line, with the packs and the names counted and the first of each spelled out:
    /// what a refusal says and what a host logs.
    /// </summary>
    public string Reason { get; }

    private static string ReasonFor(IReadOnlyList<string> packs, IReadOnlyList<MissingContentId> ids)
    {
        var reason = new StringBuilder(
            "Restoring a world: its saved state refers to content the content loaded here has not. ");
        reason.Append(CultureInfo.InvariantCulture, $"Packs that are gone: {packs.Count}");
        Spell(reason, packs.Count, at => packs[at]);
        reason.Append(CultureInfo.InvariantCulture, $". Content that is gone: {ids.Count}");
        Spell(reason, ids.Count, at => FormattableString.Invariant($"{ids[at].Name} ({Counted(ids[at])})"));
        return reason.Append('.').ToString();
    }

    // How many references name one piece of missing content, the state's own and its waiting commands'
    // counted apart and a count of none left out: what a save holds reads differently from what its player
    // has just ordered, and one of the two is usually all there is.
    private static string Counted(MissingContentId id) =>
        (id.StateReferences, id.CommandReferences) switch
        {
            (0, var commands) => FormattableString.Invariant($"{commands} in commands"),
            (var state, 0) => FormattableString.Invariant($"{state} in state"),
            var (state, commands) => FormattableString.Invariant($"{state} in state, {commands} in commands"),
        };

    // At most the first Spelled of count things, each as one, and how many more there are after them.
    private static void Spell(StringBuilder reason, int count, Func<int, string> one)
    {
        if (count == 0)
        {
            return;
        }

        reason.Append(" (");
        var spelled = count < Spelled ? count : Spelled;
        for (var at = 0; at < spelled; at++)
        {
            reason.Append(at == 0 ? string.Empty : ", ").Append(one(at));
        }

        if (count > spelled)
        {
            reason.Append(CultureInfo.InvariantCulture, $", and {count - spelled} more");
        }

        reason.Append(')');
    }
}
