// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

// The half of stage (d) that reads a modifier and an effect: a record of four parts, each its own value in
// the def file, so a fault names the part it is about. A part that is not written the way a rule is written
// is reported for every part at once; what a record means is checked only once all four parts are there,
// because a kind nobody recognises leaves nothing to check the value against.
internal sealed partial class DefRules
{
    private const string Value = "value";
    private const string When = "when";
    private const string Target = "target";
    private const string Kind = "kind";

    private void OfOneModifier(RuleModifier written, string field)
    {
        var kind = ModifierKind(written.Kind, field);
        var value = Parsed(written.Value, Part(field, Value));
        var when = Gate(written.When, field);
        if (kind is not { } does || value is null || (written.When is not null && when is null))
        {
            return;
        }

        var syntax = new RuleModifierSyntax(
            written.Target, StartOf(Part(field, Target)), does, StartOf(Part(field, Kind)), value)
        {
            When = when,
        };
        if (!RuleChecker.TryCheckModifier(syntax, _catalogue, out var modifier, out var errors))
        {
            Report(errors, field);
            return;
        }

        _modifiers.Add(new DefModifier(_def.Id, field, PositionOf(field), RuleCompiler.Compile(modifier)));
    }

    private void OfOneEffect(RuleEffect written, string field)
    {
        var kind = EffectKind(written.Kind, field);
        var value = Parsed(written.Value, Part(field, Value));
        var when = Gate(written.When, field);
        if (kind is not { } does || value is null || (written.When is not null && when is null))
        {
            return;
        }

        var syntax = new RuleEffectSyntax(
            written.Target, StartOf(Part(field, Target)), does, StartOf(Part(field, Kind)), value)
        {
            When = when,
        };
        if (!RuleChecker.TryCheckEffect(syntax, _catalogue, out var effect, out var errors))
        {
            Report(errors, field);
            return;
        }

        _effects.Add(new DefEffect(_def.Id, field, PositionOf(field), RuleCompiler.Compile(effect)));
    }

    private RuleSyntax? Gate(RuleCondition? written, string field) =>
        written is null ? null : Parsed(written, Part(field, When));

    private RuleModifierKind? ModifierKind(string written, string field)
    {
        if (string.Equals(written, "add", StringComparison.Ordinal))
        {
            return RuleModifierKind.Add;
        }

        if (string.Equals(written, "multiply", StringComparison.Ordinal))
        {
            return RuleModifierKind.Multiply;
        }

        NotAKind(written, field, "a modifier adds to its target or multiplies it: write 'add' or 'multiply'");
        return null;
    }

    private void NotAKind(string written, string field, string said)
    {
        var at = Part(field, Kind);
        _found.Add(Fault(ContentErrorKind.RuleType, StartOf(at), at, $"'{written}' is not a kind here; {said}"));
    }

    private RuleEffectKind? EffectKind(string written, string field)
    {
        if (string.Equals(written, "set", StringComparison.Ordinal))
        {
            return RuleEffectKind.Set;
        }

        if (string.Equals(written, "add", StringComparison.Ordinal))
        {
            return RuleEffectKind.Add;
        }

        NotAKind(written, field, "an effect sets its target or adds to it: write 'set' or 'add'");
        return null;
    }

    /// <summary>The field path of one part of a modifier or an effect, as a bound field names it.</summary>
    private static string Part(string field, string part) => $"{field}.{part}";
}
