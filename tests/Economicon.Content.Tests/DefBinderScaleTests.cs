// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Globalization;
using System.Text;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// The binder over the shape the <c>content-read</c> budget is set on: 20,000 defs, twelve fields and
/// 200,000 numbers, read through the reader a pack is read with. It checks that every def binds and reports
/// the time, which is the measurement the binding decision records stand on; the budget itself is held by the
/// benchmark scenario T9 adds, not here, so this asserts nothing about wall-clock time and cannot go red on
/// a busy or slow machine.
/// </summary>
[Category("Slow")]
public class DefBinderScaleTests
{
    private const int Defs = 20_000;

    [Test]
    public void Bind_TwentyThousandDefsOfTheContentReadShape_BindsEveryOneWithEveryPosition()
    {
        var source = Encoding.UTF8.GetBytes(ContentReadShape());
        var read = Stopwatch.StartNew();
        var file = ContentReader.Read("sample", "defs/things.json", source);
        read.Stop();
        Assert.That(file.Error, Is.Null, "the shape the budget is set on is a well-formed file");
        var defs = file.File!.Root;
        var binder = Things.Registered().Binder();
        var faults = new List<ContentError>();

        // One pass to warm up, as econ bench does: a cold pass is mostly the compiler, not the binder.
        for (var at = 0; at < defs.ChildCount; at++)
        {
            binder.Check(Things.Type, Things.Id, new WrittenFields(defs.Child(at)), faults);
        }

        // The two passes a load makes: every def is checked and its fields written out, then all of them are
        // built against the slots the whole load numbered (progress.md, T7).
        var check = Stopwatch.StartNew();
        var sound = new List<CheckedDef>(Defs);
        for (var at = 0; at < defs.ChildCount; at++)
        {
            sound.Add(binder.Check(Things.Type, Things.Id, new WrittenFields(defs.Child(at)), faults)!.Value);
        }

        check.Stop();
        var bind = Stopwatch.StartNew();
        var bound = binder.Bind(sound, DefSlots.Of(sound));
        bind.Stop();

        TestContext.Out.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"tree {read.ElapsedMilliseconds} ms, check {check.ElapsedMilliseconds} ms, bind {bind.ElapsedMilliseconds} ms, {Defs} defs"));
        Assert.Multiple(() =>
        {
            Assert.That(faults, Is.Empty);
            Assert.That(bound, Has.Length.EqualTo(Defs).And.None.Null);
            Assert.That(bound[^1].Fields, Has.Length.EqualTo(14), "eight fields, four list items and two fields of the nested record");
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
