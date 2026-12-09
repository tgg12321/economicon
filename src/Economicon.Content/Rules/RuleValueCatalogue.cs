// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;

namespace Economicon.Content;

/// <summary>
/// The values rules may name, as the modules of a game registered them. The type checker resolves every
/// reference in a rule, and every modifier's and effect's target, against it.
/// </summary>
public sealed class RuleValueCatalogue
{
    private static readonly RulePosition NoFile = new(string.Empty, string.Empty, 1, 1);

    private readonly Dictionary<string, RuleValue> _byName = new(StringComparer.Ordinal);

    /// <summary>A catalogue of <paramref name="values"/>.</summary>
    /// <exception cref="ArgumentException">
    /// A name no rule could write, a name given twice, or a <c>bool</c> that accepts add or multiply.
    /// </exception>
    public RuleValueCatalogue(IEnumerable<RuleValue> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        foreach (var value in values)
        {
            Add(value);
        }
    }

    public bool TryFind(string name, [NotNullWhen(true)] out RuleValue? value) => _byName.TryGetValue(name, out value);

    private void Add(RuleValue value)
    {
        if (!IsWritableInARule(value.Name))
        {
            throw new ArgumentException(
                $"'{value.Name}' is not a name a rule can write: words of letters, digits and '_' joined by "
                + "dots, not a reserved word and not starting with 'self.'.",
                nameof(value));
        }

        if (value.Type == RuleValueType.Bool && (value.AcceptsAdd || value.AcceptsMultiply))
        {
            throw new ArgumentException($"'{value.Name}' is a bool and cannot accept add or multiply.", nameof(value));
        }

        if (!_byName.TryAdd(value.Name, value))
        {
            throw new ArgumentException($"'{value.Name}' is registered twice.", nameof(value));
        }
    }

    // The parser is the one definition of a name: a catalogue name is valid exactly when a rule that is
    // nothing but that name parses to a reference to it.
    private static bool IsWritableInARule(string name) =>
        RuleParser.TryParse(name, NoFile, out var tree, out _)
        && tree is RuleReference reference
        && string.Equals(reference.Name, name, StringComparison.Ordinal)
        && !name.StartsWith("self.", StringComparison.Ordinal);
}
