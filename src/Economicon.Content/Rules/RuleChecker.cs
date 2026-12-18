// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;

namespace Economicon.Content;

/// <summary>
/// Checks a parsed rule's types: every value is a <c>Fixed64</c>, a <c>long</c> or a <c>bool</c> and nothing
/// converts between them, the functions are a closed list, and every name is a value in the catalogue.
/// A check reports every fault in what it is given, and never one that another fault caused.
/// </summary>
public static class RuleChecker
{
    /// <summary>Checks a formula whose result must be of type <paramref name="expected"/>.</summary>
    public static bool TryCheckFormula(
        RuleSyntax tree,
        RuleValueType expected,
        RuleValueCatalogue catalogue,
        [NotNullWhen(true)] out CheckedRule? rule,
        out ImmutableArray<RuleTypeError> errors)
    {
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(catalogue);

        var faults = new List<RuleTypeError>();
        rule = CheckValue(tree, expected, $"a {RuleValueTypeNames.Of(expected)} is expected", catalogue, faults);
        errors = [.. faults];
        return rule is not null;
    }

    /// <summary>Checks a condition: a rule whose result must be a <c>bool</c>.</summary>
    public static bool TryCheckCondition(
        RuleSyntax tree,
        RuleValueCatalogue catalogue,
        [NotNullWhen(true)] out CheckedRule? rule,
        out ImmutableArray<RuleTypeError> errors)
    {
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(catalogue);

        var faults = new List<RuleTypeError>();
        rule = CheckCondition(tree, catalogue, faults);
        errors = [.. faults];
        return rule is not null;
    }

    /// <summary>Checks a modifier as a whole: its target, its kind, its value's type and its gate.</summary>
    public static bool TryCheckModifier(
        RuleModifierSyntax modifier,
        RuleValueCatalogue catalogue,
        [NotNullWhen(true)] out CheckedModifier? @checked,
        out ImmutableArray<RuleTypeError> errors)
    {
        ArgumentNullException.ThrowIfNull(modifier);
        ArgumentNullException.ThrowIfNull(catalogue);

        var faults = new List<RuleTypeError>();
        var target = FindTarget(modifier.Target, modifier.TargetPosition, catalogue, faults);
        // A bool is never registered as accepting a modifier (RuleValueCatalogue), so "does not accept" is
        // true of every bool; the fault says what it is instead of what it lacks.
        if (target is { Type: RuleValueType.Bool })
        {
            faults.Add(new RuleTypeError(
                RuleTypeErrorKind.KindNotAccepted,
                modifier.KindPosition,
                $"'{target.Name}' is a bool; a modifier only changes numbers"));
        }
        else if (target is not null && !Accepts(target, modifier.Kind))
        {
            var kind = modifier.Kind == RuleModifierKind.Add ? "add" : "multiply";
            faults.Add(new RuleTypeError(
                RuleTypeErrorKind.KindNotAccepted,
                modifier.KindPosition,
                $"'{target.Name}' does not accept '{kind}' modifiers"));
        }

        var value = CheckValueFor(target, modifier.Value, catalogue, faults);
        var when = modifier.When is null ? null : CheckCondition(modifier.When, catalogue, faults);

        errors = [.. faults];
        @checked = errors.IsEmpty ? new CheckedModifier(target!, modifier.Kind, value!, when) : null;
        return @checked is not null;
    }

    /// <summary>Checks an effect as a whole: its target, its kind, its value's type and its gate.</summary>
    public static bool TryCheckEffect(
        RuleEffectSyntax effect,
        RuleValueCatalogue catalogue,
        [NotNullWhen(true)] out CheckedEffect? @checked,
        out ImmutableArray<RuleTypeError> errors)
    {
        ArgumentNullException.ThrowIfNull(effect);
        ArgumentNullException.ThrowIfNull(catalogue);

        var faults = new List<RuleTypeError>();
        var target = FindTarget(effect.Target, effect.TargetPosition, catalogue, faults);
        if (target is { Writable: false })
        {
            faults.Add(new RuleTypeError(
                RuleTypeErrorKind.NotWritable,
                effect.TargetPosition,
                $"'{target.Name}' is registered, but effects may not change it"));
        }

        if (target is { Type: RuleValueType.Bool } && effect.Kind == RuleEffectKind.Add)
        {
            faults.Add(new RuleTypeError(
                RuleTypeErrorKind.KindNotAccepted,
                effect.KindPosition,
                $"'add' needs a number, and '{target.Name}' is a bool; use 'set'"));
        }

        var value = CheckValueFor(target, effect.Value, catalogue, faults);
        var when = effect.When is null ? null : CheckCondition(effect.When, catalogue, faults);

        errors = [.. faults];
        @checked = errors.IsEmpty ? new CheckedEffect(target!, effect.Kind, value!, when) : null;
        return @checked is not null;
    }

    private static RuleValue? FindTarget(
        string name, RulePosition position, RuleValueCatalogue catalogue, List<RuleTypeError> faults)
    {
        if (!catalogue.TryFind(name, out var target))
        {
            faults.Add(new RuleTypeError(RuleTypeErrorKind.UnknownName, position, $"no value named '{name}' is registered"));
        }

        return target;
    }

    private static bool Accepts(RuleValue target, RuleModifierKind kind) =>
        kind == RuleModifierKind.Add ? target.AcceptsAdd : target.AcceptsMultiply;

    // With no target to compare with, the value's own faults are still found; its type against the target's
    // would only follow from the target's fault.
    private static CheckedRule? CheckValueFor(
        RuleValue? target, RuleSyntax value, RuleValueCatalogue catalogue, List<RuleTypeError> faults) =>
        target is null
            ? new RuleExpressionChecker(catalogue, faults).Check(value)
            : CheckValue(
                value, target.Type, $"'{target.Name}' is a {RuleValueTypeNames.Of(target.Type)}", catalogue, faults);

    private static CheckedRule? CheckValue(
        RuleSyntax tree, RuleValueType expected, string wanted, RuleValueCatalogue catalogue, List<RuleTypeError> faults)
    {
        var rule = new RuleExpressionChecker(catalogue, faults).Check(tree);
        if (rule is null || rule.Type == expected)
        {
            return rule;
        }

        faults.Add(new RuleTypeError(
            RuleTypeErrorKind.WrongResultType,
            tree.Position,
            $"this gives a {RuleValueTypeNames.Of(rule.Type)}, but {wanted}"
            + RuleWholeDivision.HintFor([tree], node => rule.TypeOf(node))));
        return null;
    }

    private static CheckedRule? CheckCondition(RuleSyntax tree, RuleValueCatalogue catalogue, List<RuleTypeError> faults)
    {
        var rule = new RuleExpressionChecker(catalogue, faults).Check(tree);
        if (rule is null || rule.Type == RuleValueType.Bool)
        {
            return rule;
        }

        faults.Add(new RuleTypeError(
            RuleTypeErrorKind.ConditionNotBool,
            tree.Position,
            $"a condition must be a bool; this is a {RuleValueTypeNames.Of(rule.Type)}"));
        return null;
    }
}
