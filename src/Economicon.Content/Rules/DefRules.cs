// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections;
using System.Collections.Immutable;
using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// Stage (d) of a content load: every rule the bound defs carry, parsed, checked against the def that carries
/// it and the values the caller registered, and compiled. It runs only when binding found nothing, so no
/// fault here is ever a follow-on of another (design section 7).
/// </summary>
internal sealed partial class DefRules
{
    private readonly RuleValueCatalogue _values;
    private readonly ICollection<ContentError> _faults;

    // What is wrong with the rules of the def being read, before they go to the whole load's faults: a def's
    // own are reported by the line they are at, as a def's bound fields are (DefBinding.Faults).
    private readonly List<ContentError> _found = [];
    private readonly ImmutableArray<DefRule>.Builder _rules = ImmutableArray.CreateBuilder<DefRule>();
    private readonly ImmutableArray<DefModifier>.Builder _modifiers = ImmutableArray.CreateBuilder<DefModifier>();
    private readonly ImmutableArray<DefEffect>.Builder _effects = ImmutableArray.CreateBuilder<DefEffect>();

    // The def whose rules are being read: what a fault of one of them is about.
    private BoundDef _def = null!;
    private RuleValueCatalogue _catalogue = null!;

    private DefRules(RuleValueCatalogue values, ICollection<ContentError> faults)
    {
        _values = values;
        _faults = faults;
    }

    /// <summary>
    /// Compiles the rules of every def, in the order the defs were read, and reports every fault found. The
    /// rules of a def with a fault in one of them are not kept: nothing loads from content a stage refused.
    /// </summary>
    public static CompiledRules Of(
        ImmutableArray<BoundDef> defs,
        DefTypeRegistry defTypes,
        RuleValueCatalogue values,
        Func<string, int> readAt,
        ICollection<ContentError> faults)
    {
        var options = defTypes.Reading();
        var places = new Dictionary<NamespacedId, DefRulePlaces>();
        foreach (var (typeId, record) in defTypes.DefTypes)
        {
            places.Add(typeId, DefRulePlaces.Of(options.GetTypeInfo(record), options));
        }

        var stage = new DefRules(values, faults);
        foreach (var def in defs)
        {
            if (places.TryGetValue(def.TypeId, out var carried) && carried.Any)
            {
                stage.OfOneDef(def, carried);
            }
        }

        return faults.Count > 0 ? CompiledRules.None(values) : stage.Compiled(readAt);
    }

    private CompiledRules Compiled(Func<string, int> readAt) =>
        new(
            _rules.DrainToImmutable(),
            InLoadOrder(_modifiers.DrainToImmutable(), static modifier => modifier.Where, readAt),
            InLoadOrder(_effects.DrainToImmutable(), static effect => effect.Where, readAt),
            _values);

    /// <summary>
    /// The modifiers or the effects of one kind in the order a value's list is taken in
    /// (docs/formats/modifiers.md): by pack in load order, then by file, then by the line in that file. The
    /// walk above meets them in another order altogether - def by def, and within a def in the order its type
    /// declares the fields - and a later pack that patches a def an earlier pack wrote reaches the value at
    /// that def's place in the walk. Ties are broken by when the rule was met, so nothing depends on what the
    /// sort does with equal keys.
    /// </summary>
    private static ImmutableArray<T> InLoadOrder<T>(
        ImmutableArray<T> met, Func<T, RulePosition> whereOf, Func<string, int> readAt)
    {
        var order = new int[met.Length];
        for (var at = 0; at < order.Length; at++)
        {
            order[at] = at;
        }

        Array.Sort(order, (left, right) =>
        {
            var place = ComparePlace(whereOf(met[left]), whereOf(met[right]), readAt);
            return place != 0 ? place : left.CompareTo(right);
        });

        var sorted = ImmutableArray.CreateBuilder<T>(met.Length);
        foreach (var at in order)
        {
            sorted.Add(met[at]);
        }

        return sorted.MoveToImmutable();
    }

    private static int ComparePlace(RulePosition left, RulePosition right, Func<string, int> readAt)
    {
        var pack = readAt(left.Pack).CompareTo(readAt(right.Pack));
        if (pack != 0)
        {
            return pack;
        }

        var file = string.CompareOrdinal(left.File, right.File);
        if (file != 0)
        {
            return file;
        }

        var line = left.Line.CompareTo(right.Line);
        return line != 0 ? line : left.Column.CompareTo(right.Column);
    }

    private void OfOneDef(BoundDef def, DefRulePlaces places)
    {
        _def = def;
        _found.Clear();
        _catalogue = _values.ForDef(places.FieldsOf(def.TypeId, def.Id, def.Value));
        foreach (var place in places.Rules)
        {
            var written = place.Get(def.Value);
            if (written is null)
            {
                // A rule field the def file left out, which is what an optional one reads as.
                continue;
            }

            if (!place.IsList)
            {
                OfOneRule(place, written, place.Name);
                continue;
            }

            var index = 0;
            foreach (var item in (IEnumerable)written)
            {
                OfOneRule(place, item, FormattableString.Invariant($"{place.Name}[{index}]"));
                index++;
            }
        }

        ReportFound();
    }

    /// <summary>
    /// What was wrong with this def's rules, by the line and then the column each fault is at, so a def with
    /// two faulty rules always reports them the same way round whatever order its def type declares them in.
    /// The defs themselves stay in load order, which is the order the engine met them in.
    /// </summary>
    private void ReportFound()
    {
        _found.Sort(static (left, right) =>
        {
            var line = left.Where.Line.CompareTo(right.Where.Line);
            return line != 0 ? line : left.Where.Column.CompareTo(right.Where.Column);
        });

        foreach (var fault in _found)
        {
            _faults.Add(fault);
        }
    }

    private void OfOneRule(DefRulePlace place, object written, string field)
    {
        switch (place.Kind)
        {
            case RuleFieldKind.Formula:
            case RuleFieldKind.Condition:
                OfOneFormula(place, (WrittenRule)written, field);
                break;

            case RuleFieldKind.Modifier:
                OfOneModifier((RuleModifier)written, field);
                break;

            default:
                OfOneEffect((RuleEffect)written, field);
                break;
        }
    }

    private void OfOneFormula(DefRulePlace place, WrittenRule written, string field)
    {
        if (Parsed(written, field) is not { } tree)
        {
            return;
        }

        var accepted = place.Kind == RuleFieldKind.Condition
            ? RuleChecker.TryCheckCondition(tree, _catalogue, out var rule, out var errors)
            : RuleChecker.TryCheckFormula(tree, place.Result, _catalogue, out rule, out errors);
        if (!accepted)
        {
            Report(errors, field);
            return;
        }

        _rules.Add(new DefRule(
            _def.Id, field, place.Kind, StartOf(field), RuleCompiler.Compile(rule!)));
    }

    /// <summary>
    /// The rule's syntax tree, or null with its first fault reported. The rule is parsed at the place of its
    /// own value in the def file, its JSON escapes counted, so every position in it is a place in that file.
    /// </summary>
    private RuleSyntax? Parsed(WrittenRule written, string field)
    {
        if (RuleParser.TryParse(written.Text, StartOf(field), written.Columns, out var tree, out var error))
        {
            return tree;
        }

        _found.Add(Fault(ContentErrorKind.RuleSyntax, error.Position, field, error.Message));
        return null;
    }

    private void Report(ImmutableArray<RuleTypeError> errors, string field)
    {
        foreach (var error in errors)
        {
            _found.Add(Fault(ContentErrorKind.RuleType, error.Position, field, error.Message));
        }
    }

    /// <summary>
    /// Where a rule's first character is: the value's own place in the def file, one column past the quote
    /// that opens it.
    /// </summary>
    private RulePosition StartOf(string field)
    {
        var where = Where(field);
        return new RulePosition(where.Pack, where.Path, where.Line, where.Column + 1);
    }

    /// <summary>
    /// Where the value of one field of this def opens: the brace of a modifier's or an effect's record,
    /// which is not a rule text and has no quote to step past.
    /// </summary>
    private RulePosition PositionOf(string field)
    {
        var where = Where(field);
        return new RulePosition(where.Pack, where.Path, where.Line, where.Column);
    }

    /// <summary>Where the value of one field of this def was written.</summary>
    private ContentLocation Where(string field) => _def.WhereOf(field) ?? _def.Where;

    private ContentError Fault(ContentErrorKind kind, RulePosition at, string field, string message) =>
        new(kind, ContentStage.Rules, new ContentLocation(at.Pack, at.File, at.Line, at.Column), message)
        {
            Ids = [_def.TypeId.ToString(), _def.Id.ToString(), field],
        };
}
