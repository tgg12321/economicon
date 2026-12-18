// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;

namespace Economicon.Content;

/// <summary>
/// The values rules may name, as the modules of a game registered them. The type checker resolves every
/// reference in a rule, and every modifier's and effect's target, against it.
/// </summary>
public sealed class RuleValueCatalogue
{
    private static readonly RulePosition NoFile = new(string.Empty, string.Empty, 1, 1);

    private readonly Dictionary<string, int> _numbers = new(StringComparer.Ordinal);

    /// <summary>A catalogue of <paramref name="values"/>.</summary>
    /// <exception cref="ArgumentException">
    /// A name no rule could write, a name given twice, or a <c>bool</c> that accepts add or multiply.
    /// </exception>
    public RuleValueCatalogue(IEnumerable<RuleValue> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var inOrder = ImmutableArray.CreateBuilder<RuleValue>();
        foreach (var value in values)
        {
            Refuse(value);
            inOrder.Add(value);
        }

        Values = inOrder.ToImmutable();
    }

    // The same values under the same numbers, with the fields of one def added: what a rule in that def is
    // checked and compiled against. The numbering is shared, so a rule of any def names a value by the same
    // number and the catalogue is built once for a whole load.
    private RuleValueCatalogue(RuleValueCatalogue values, RuleDefFields fields)
    {
        _numbers = values._numbers;
        Values = values.Values;
        DefFields = fields;
    }

    /// <summary>
    /// Every value, in the order they were given. A value's place here is its number: what a compiled rule
    /// asks <see cref="IRuleValues"/> for.
    /// </summary>
    public ImmutableArray<RuleValue> Values { get; }

    /// <summary>
    /// The fields of the def whose rules this catalogue checks, or null when the rule is in no def: a rule
    /// that names <c>self.</c> anything is then a type error rather than a reference to nothing.
    /// </summary>
    internal RuleDefFields? DefFields { get; }

    /// <summary>The same catalogue for the rules of one def, which may also name that def's own fields.</summary>
    internal RuleValueCatalogue ForDef(RuleDefFields fields) => new(this, fields);

    public bool TryFind(string name, [NotNullWhen(true)] out RuleValue? value)
    {
        value = _numbers.TryGetValue(name, out var number) ? Values[number] : null;
        return value is not null;
    }

    /// <summary>
    /// The place in <see cref="Values"/> of the value called <paramref name="name"/>, which is the number a
    /// compiled rule asks <see cref="IRuleValues.Column"/> for: what a host binds its own state by.
    /// </summary>
    public bool TryNumberOf(string name, out int number) => _numbers.TryGetValue(name, out number);

    /// <summary>The place in <see cref="Values"/> of a name the type checker found here.</summary>
    internal int NumberOf(string name) => _numbers[name];

    private void Refuse(RuleValue value)
    {
        if (!IsWritableInARule(value.Name))
        {
            throw new ArgumentException(
                $"'{value.Name}' is not a name a rule can write: words of letters, digits and '_' joined by "
                + $"dots, not a reserved word and not starting with '{RuleReference.OwnFieldPrefix}'.",
                nameof(value));
        }

        if (value.Type == RuleValueType.Bool && (value.AcceptsAdd || value.AcceptsMultiply))
        {
            throw new ArgumentException($"'{value.Name}' is a bool and cannot accept add or multiply.", nameof(value));
        }

        if (!_numbers.TryAdd(value.Name, _numbers.Count))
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
        && !name.StartsWith(RuleReference.OwnFieldPrefix, StringComparison.Ordinal);
}
