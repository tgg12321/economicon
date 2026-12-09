// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Globalization;
using System.Text;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// The binder over the shape the <c>content-read</c> budget is set on: 20,000 defs, twelve fields and
/// 200,000 numbers. It checks that every def binds and reports the time, which is the measurement T3's
/// decision record stands on; the budget itself is held by the benchmark scenario T9 adds, not here, so this
/// asserts nothing about wall-clock time and cannot go red on a busy or slow machine.
/// </summary>
[Category("Slow")]
public class DefBinderScaleTests
{
    private const int Defs = 20_000;

    [Test]
    public void Bind_TwentyThousandDefsOfTheContentReadShape_BindsEveryOneWithEveryPosition()
    {
        var read = Stopwatch.StartNew();
        var defs = DefFile.Read("sample", "things.json", ContentReadShape());
        read.Stop();
        var binder = new DefBinder(ThingDefs.Default);
        var faults = new List<DefFault>();

        // One pass to warm up, as econ bench does: a cold pass is mostly the compiler, not the binder.
        foreach (var def in defs)
        {
            binder.Bind(typeof(ThingDef), def, faults);
        }

        var bind = Stopwatch.StartNew();
        var bound = new List<BoundDef>(Defs);
        foreach (var def in defs)
        {
            bound.Add(binder.Bind(typeof(ThingDef), def, faults)!);
        }

        bind.Stop();

        TestContext.Out.WriteLine(FormattableString.Invariant(
            $"tree {read.ElapsedMilliseconds} ms, bind {bind.ElapsedMilliseconds} ms, {Defs} defs"));
        Assert.Multiple(() =>
        {
            Assert.That(faults, Is.Empty);
            Assert.That(bound, Has.Count.EqualTo(Defs).And.None.Null);
            Assert.That(bound[^1].Fields, Has.Count.EqualTo(14), "eight fields, four list items and two fields of the nested record");
            Assert.That(((ThingDef)bound[^1].Value).Count, Is.EqualTo(Defs - 1));
        });
    }

    // Written out as text, so the measurement covers the whole way from a file to a bound record.
    private static string ContentReadShape()
    {
        var text = new StringBuilder("[\n");
        for (var index = 0; index < Defs; index++)
        {
            text.AppendLine(string.Create(CultureInfo.InvariantCulture, $$"""
                  {
                    "count": {{index}},
                    "rate": {{index % 97}}.{{index % 1000:D3}},
                    "enabled": {{(index % 2 == 0 ? "true" : "false")}},
                    "label": "thing {{index}}",
                    "needs": "sample:thing-{{(index + 1) % Defs:D5}}",
                    "steps": [{{index % 3}}, {{index % 5}}, {{index % 7}}, {{index % 11}}],
                    "part": { "weight": {{index % 13}}.5, "limit": {{index * 3}} },
                    "note": "sample:thing-{{(index + 2) % Defs:D5}}"
                  },
                """));
        }

        return text.Append(']').ToString();
    }
}
