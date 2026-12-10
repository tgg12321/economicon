// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content.Tests;

/// <summary>
/// The value catalogue a module would fill, filled by hand: synthetic values with no game meaning, one for
/// each combination of type and permission the type checker's tests need.
/// </summary>
internal static class SampleValues
{
    public static readonly RuleValueCatalogue Catalogue = new(
    [
        new RuleValue("sample.base", RuleValueType.Fixed64) { Readable = true },
        new RuleValue("sample.area", RuleValueType.Fixed64) { Readable = true },
        new RuleValue("sample.level_bonus", RuleValueType.Fixed64) { Readable = true },
        new RuleValue("sample.output_rate", RuleValueType.Fixed64) { Readable = true, AcceptsAdd = true, AcceptsMultiply = true },
        new RuleValue("sample.price", RuleValueType.Fixed64) { Readable = true, Writable = true },
        new RuleValue("sample.stock", RuleValueType.Whole) { Readable = true, Writable = true, AcceptsAdd = true },
        new RuleValue("sample.debt", RuleValueType.Whole) { Readable = true },
        new RuleValue("sample.minimum", RuleValueType.Whole) { Readable = true },
        new RuleValue("sample.closed", RuleValueType.Bool) { Readable = true, Writable = true },
        new RuleValue("sample.secret", RuleValueType.Whole) { Writable = true },

        // A value may share a function's name: a name is a call only when a parenthesis follows it.
        new RuleValue("min", RuleValueType.Whole) { Readable = true },
    ]);
}
