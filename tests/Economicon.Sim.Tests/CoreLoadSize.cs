// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.Sim.Tests;

/// <summary>
/// The size the whole-world equality proofs over <c>core-load</c> build their worlds at. They prove equality
/// and not speed, so a hosted runner may run them at a smaller entity count: it names that count in
/// <see cref="Variable"/>, which only <c>.github/workflows/ci.yml</c> sets. Where it is unset, as on a
/// developer's machine, the proofs run the scenario's own full shape.
/// </summary>
internal static class CoreLoadSize
{
    /// <summary>Holds the entity count a hosted runner runs the proofs at; unset or empty everywhere else.</summary>
    internal const string Variable = "ECONOMICON_CI_ENTITIES";

    /// <summary>
    /// The fewest entities a hosted runner may name: the bottom of the world sizes the engine is designed
    /// for (docs/design, section 1), which the goal makes the floor on a smaller CI size.
    /// </summary>
    internal const int FewestEntities = 10_000;

    /// <summary>
    /// The rows of the field store at a hosted size: an eighth of the scenario's, so its fold still cuts
    /// several chunks at the scenario's chunk size and the field still changes every tick.
    /// </summary>
    internal const int HostedFieldRows = 8_192;

    internal static CoreLoadModule TheWorldsLoad() => LoadOf(Environment.GetEnvironmentVariable(Variable));

    /// <summary>The load named by <paramref name="entities"/>, the variable's value.</summary>
    /// <exception cref="InvalidOperationException">
    /// The variable holds something that is no whole number of entities, or fewer than
    /// <see cref="FewestEntities"/> of them.
    /// </exception>
    internal static CoreLoadModule LoadOf(string? entities)
    {
        if (string.IsNullOrEmpty(entities))
        {
            return new CoreLoadModule();
        }

        if (!int.TryParse(entities, NumberStyles.None, CultureInfo.InvariantCulture, out var count))
        {
            throw new InvalidOperationException(
                FormattableString.Invariant(
                    $"{Variable} holds '{entities}', which is no whole number of entities."));
        }

        if (count < FewestEntities)
        {
            throw new InvalidOperationException(
                FormattableString.Invariant(
                    $"{Variable} holds {count} entities, fewer than the {FewestEntities} the proofs may run at."));
        }

        return new CoreLoadModule(count, CoreLoadModule.ScenarioChurnPerTick, HostedFieldRows);
    }
}
