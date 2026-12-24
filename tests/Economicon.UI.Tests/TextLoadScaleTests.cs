// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Globalization;
using System.Text;
using Economicon.Content.Tests;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// One def per wording means a game may hold tens of thousands of them, so this loads 10,000 generated ones
/// through the pack path a game uses and reports what that cost in time and in memory (goal.md, <i>Risks and
/// unknowns</i>). What it asserts is that every one of them is there and reads back; the numbers it reports
/// are for the goal's own notes and are not judged here, because a timing on a PC that is also being played
/// on judges nothing.
/// </summary>
[Category("Slow")]
public class TextLoadScaleTests
{
    /// <summary>The scale the goal names, which is a game's own wording with its translations beside it.</summary>
    private const int Wordings = 10_000;

    /// <summary>Every tenth wording has a slot, so the parse that splits one is walked at this scale too.</summary>
    private const int EveryNthHasASlot = 10;

    [Test]
    public void Load_TenThousandGeneratedWordings_HoldsThemAllAndSaysWhatItCost()
    {
        using var folder = TestFolder.Create();
        var defs = Generated();
        using var log = TextPacks.Log();
        var texts = TextPacks.Library(log);
        var before = GC.GetTotalMemory(forceFullCollection: true);
        var clock = Stopwatch.StartNew();

        var load = TextPacks.Written(texts, folder, defs);

        var took = clock.Elapsed;
        var after = GC.GetTotalMemory(forceFullCollection: true);
        Assert.That(load.Errors, Is.Empty);
        TestContext.Out.WriteLine(string.Format(
            CultureInfo.InvariantCulture,
            "{0} wordings: loaded in {1:F0} ms, {2:F1} MB held, {3:F0} bytes a wording.",
            Wordings,
            took.TotalMilliseconds,
            (after - before) / (1024.0 * 1024.0),
            (after - before) / (double)Wordings));

        Assert.Multiple(() =>
        {
            Assert.That(texts.Texts, Has.Length.EqualTo(Wordings), "every wording the pack declared");
            Assert.That(Filled(texts, Wordings - 1), Is.EqualTo("Wording 9999."), "the last one, read back");
            Assert.That(Filled(texts, EveryNthHasASlot), Is.EqualTo("Wording 10 of 10."), "one with a slot");
            Assert.That(GC.GetTotalMemory(forceFullCollection: false), Is.GreaterThan(0), "keeps them alive");
        });
    }

    /// <summary>That wording filled, as a widget reads it.</summary>
    private static string Filled(TextLibrary texts, int wording) => TextPacks.Filled(
        texts,
        FormattableString.Invariant($"{TextPacks.Pack}:wording-{wording}"),
        ("slot", EveryNthHasASlot.ToString(CultureInfo.InvariantCulture)));

    /// <summary>
    /// A def file of one language and <see cref="Wordings"/> wordings in it, written out as a pack would:
    /// the generator is here rather than in a committed pack because 10,000 defs are a measurement's own
    /// input, not content anything else loads.
    /// </summary>
    private static string Generated()
    {
        var defs = new StringBuilder("[\n");
        defs.Append(CultureInfo.InvariantCulture, $$"""
              { "type": "engine:ui-language", "id": "{{TextPacks.Pack}}:english", "code": "en", "isDefault": true }
            """);
        for (var wording = 0; wording < Wordings; wording++)
        {
            var value = wording % EveryNthHasASlot == 0
                ? FormattableString.Invariant($"Wording {wording} of {{slot}}.")
                : FormattableString.Invariant($"Wording {wording}.");
            defs.Append(CultureInfo.InvariantCulture, $$"""
                ,
                  {
                    "type": "engine:ui-text", "id": "{{TextPacks.Pack}}:wording-{{wording}}",
                    "text": "{{TextPacks.Pack}}:wording-{{wording}}", "language": "en",
                    "value": "{{value}}"
                  }
                """);
        }

        return defs.Append("\n]").ToString();
    }
}
