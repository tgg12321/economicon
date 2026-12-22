// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The <c>rules</c> half of <c>econ content</c>: the formulas, conditions, modifiers and effects the
/// loaded defs carry, as they compiled and with the pack, file and line each was written at. It sits
/// beside <see cref="ContentCommand"/> to keep both files inside the length the guard allows.
/// </summary>
internal static partial class ContentCommand
{
    /// <summary>
    /// A page of the compiled rules. <paramref name="rules"/> is null where nothing said what fields a def
    /// has, so no rule could be compiled; the run says that in <see cref="ContentReport.DefsChecked"/>.
    /// </summary>
    private static RuleListing Listed(CompiledRules? rules, ContentOptions asked)
    {
        var total = rules?.Count ?? 0;
        var shown = ImmutableArray.CreateBuilder<RuleListed>();
        for (var at = asked.Skipped; at < total && shown.Count < asked.Limit; at++)
        {
            shown.Add(ListedAt(rules!, at));
        }

        return new RuleListing(total, asked.Skipped, asked.Limit, shown.DrainToImmutable());
    }

    /// <summary>
    /// The rule at one place in the whole list: the formulas and conditions, then the modifiers, then the
    /// effects. Formulas, conditions and effects come in the order their def and field were read; modifiers
    /// come in the load order modders are promised (pack, then file, then line). Only the page asked for is
    /// printed, because printing a compiled rule builds its text (<see cref="RulePrinter"/>) and a pack set
    /// may hold thousands of them.
    /// </summary>
    private static RuleListed ListedAt(CompiledRules rules, int at)
    {
        if (at < rules.Rules.Length)
        {
            var rule = rules.Rules[at];
            return Listed(rule.Def, rule.Field, rule.Kind, rule.Where, RulePrinter.ToJson(rule.Rule));
        }

        var past = at - rules.Rules.Length;
        if (past < rules.Modifiers.Length)
        {
            var modifier = rules.Modifiers[past];
            return Listed(
                modifier.Def,
                modifier.Field,
                RuleFieldKind.Modifier,
                modifier.Where,
                RulePrinter.ToJson(modifier.Modifier));
        }

        var effect = rules.Effects[past - rules.Modifiers.Length];
        return Listed(
            effect.Def, effect.Field, RuleFieldKind.Effect, effect.Where, RulePrinter.ToJson(effect.Effect));
    }

    private static RuleListed Listed(
        NamespacedId def, string field, RuleFieldKind kind, RulePosition where, string compiled) =>
        new(def.ToString(), field, NameOf(kind), where.Pack, where.File, where.Line, where.Column, compiled);

    /// <summary>The word a content file writes for a kind of rule, which a tool reading this output matches on.</summary>
    private static string NameOf(RuleFieldKind kind) => kind switch
    {
        RuleFieldKind.Formula => "formula",
        RuleFieldKind.Condition => "condition",
        RuleFieldKind.Modifier => "modifier",
        _ => "effect",
    };

    /// <summary>
    /// The rules as one line each: what carries it, what kind it is and where it was written. What it
    /// compiled to is in the <c>--json</c> output, which is what a tool and an agent read.
    /// </summary>
    private static void WriteRules(RuleListing rules, bool defsChecked, TextWriter output)
    {
        if (!defsChecked)
        {
            output.WriteLine("rules: not compiled, no def types reached this run");
            return;
        }

        output.WriteLine(Counted.Line(rules.Total, "rule", rules.Skipped, rules.Shown.Length));
        foreach (var rule in rules.Shown)
        {
            output.WriteLine(FormattableString.Invariant(
                $"  {rule.Def} {rule.Field} {rule.Kind} at {rule.Pack} {rule.File}:{rule.Line}:{rule.Column}"));
        }
    }
}
