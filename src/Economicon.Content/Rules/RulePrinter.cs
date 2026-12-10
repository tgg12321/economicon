// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Economicon.Content;

/// <summary>
/// Prints what a rule was compiled to, as text for a person and as JSON for a tool: its constants, the values
/// it names and its steps, each step beside the place in the content file it was compiled from.
/// </summary>
public static class RulePrinter
{
    public static string ToText(CompiledRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        var text = new StringBuilder();
        text.Append(RuleValueTypeNames.Of(rule.Type)).Append(" rule\n");
        text.Append("constants: ").Append(Listed(rule.Constants.Select((constant, index) => FormattableString.Invariant($"c{index} = {constant}"))));
        text.Append("\nvalues: ").Append(Listed(rule.Values.Select((value, index) => FormattableString.Invariant($"v{index} = {value.Name}"))));
        text.Append('\n');
        for (var index = 0; index < rule.Steps.Length; index++)
        {
            var step = rule.Steps[index];
            text.Append(CultureInfo.InvariantCulture, $"{index}: {step.Operation}");
            if (step.Target != RuleStep.NoTarget)
            {
                text.Append(' ').Append(rule.NameOf(step.Target)).Append(" <-");
            }

            if (!step.Operands.IsEmpty)
            {
                text.Append(' ').AppendJoin(", ", step.Operands.Select(rule.NameOf));
            }

            text.Append(" at ").Append(Place(step.Position)).Append('\n');
        }

        return text.ToString();
    }

    public static string ToJson(CompiledRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        return Json(writer => Write(writer, rule));
    }

    public static string ToText(CompiledModifier modifier)
    {
        ArgumentNullException.ThrowIfNull(modifier);
        return $"{NameOf(modifier.Kind)} modifier on {modifier.Target.Name}\n" + GateAndValue(modifier.When, modifier.Value);
    }

    public static string ToJson(CompiledModifier modifier)
    {
        ArgumentNullException.ThrowIfNull(modifier);
        return Json(writer => Write(writer, "modifier", NameOf(modifier.Kind), modifier.Target, modifier.When, modifier.Value));
    }

    public static string ToText(CompiledEffect effect)
    {
        ArgumentNullException.ThrowIfNull(effect);
        return $"{NameOf(effect.Kind)} effect on {effect.Target.Name}\n" + GateAndValue(effect.When, effect.Value);
    }

    public static string ToJson(CompiledEffect effect)
    {
        ArgumentNullException.ThrowIfNull(effect);
        return Json(writer => Write(writer, "effect", NameOf(effect.Kind), effect.Target, effect.When, effect.Value));
    }

    /// <summary>A place as text: the pack, then <c>file:line:column</c>.</summary>
    internal static string Place(RulePosition position) =>
        FormattableString.Invariant($"{position.Pack} {position.File}:{position.Line}:{position.Column}");

    private static string Listed(IEnumerable<string> entries)
    {
        var listed = string.Join(", ", entries);
        return listed.Length == 0 ? "none" : listed;
    }

    // The words a content file writes for the kinds.
    private static string NameOf(RuleModifierKind kind) => kind == RuleModifierKind.Add ? "add" : "multiply";

    private static string NameOf(RuleEffectKind kind) => kind == RuleEffectKind.Set ? "set" : "add";

    // The gate first: it is evaluated first.
    private static string GateAndValue(CompiledRule? when, CompiledRule value) =>
        $"when: {(when is null ? "always\n" : ToText(when))}value: {ToText(value)}";

    private static string Json(Action<Utf8JsonWriter> write)
    {
        var bytes = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(bytes))
        {
            write(writer);
        }

        return Encoding.UTF8.GetString(bytes.WrittenSpan);
    }

    private static void Write(
        Utf8JsonWriter writer, string entry, string kind, RuleValue target, CompiledRule? when, CompiledRule value)
    {
        writer.WriteStartObject();
        writer.WriteString(entry, kind);
        writer.WriteString("target", target.Name);
        writer.WritePropertyName("when");
        if (when is null)
        {
            writer.WriteNullValue();
        }
        else
        {
            Write(writer, when);
        }

        writer.WritePropertyName("value");
        Write(writer, value);
        writer.WriteEndObject();
    }

    private static void Write(Utf8JsonWriter writer, CompiledRule rule)
    {
        writer.WriteStartObject();
        writer.WriteString("type", RuleValueTypeNames.Of(rule.Type));
        writer.WriteStartArray("constants");
        foreach (var constant in rule.Constants)
        {
            writer.WriteNumberValue(constant);
        }

        writer.WriteEndArray();
        writer.WriteStartArray("values");
        foreach (var value in rule.Values)
        {
            writer.WriteStringValue(value.Name);
        }

        writer.WriteEndArray();
        writer.WriteStartArray("steps");
        foreach (var step in rule.Steps)
        {
            Write(writer, rule, step);
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private static void Write(Utf8JsonWriter writer, CompiledRule rule, RuleStep step)
    {
        writer.WriteStartObject();
        writer.WriteString("operation", step.Operation.ToString());
        if (step.Target != RuleStep.NoTarget)
        {
            writer.WriteString("target", rule.NameOf(step.Target));
        }

        writer.WriteStartArray("operands");
        foreach (var operand in step.Operands)
        {
            writer.WriteStringValue(rule.NameOf(operand));
        }

        writer.WriteEndArray();
        writer.WriteString("pack", step.Position.Pack);
        writer.WriteString("file", step.Position.File);
        writer.WriteNumber("line", step.Position.Line);
        writer.WriteNumber("column", step.Position.Column);
        writer.WriteEndObject();
    }
}
