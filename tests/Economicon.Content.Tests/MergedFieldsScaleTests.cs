// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Globalization;
using System.Text;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// The merge alone on the shape the goal's 600 ms budget is set on: 5,000 defs in chains three levels deep
/// and 2,000 patches over them. It times only the merges - the files are written and read before the clock
/// starts, because reading them is the binding stage's work and already inside that budget - so a merge
/// that could not reach the budget is found now rather than when the benchmark scenario lands (goal.md,
/// *Performance*). The numbers go in progress.md; nothing here asserts a wall-clock time, so a busy or slow
/// machine cannot turn it red.
/// </summary>
/// <remarks>
/// A replace and a remove are merged nowhere: a replace drops the def that was there whole and a remove
/// takes it out, so the shape's 1,000 replaces and 500 removes cost the merge nothing and only the patches
/// and the inheritance chains are timed.
/// </remarks>
[Category("Slow")]
public class MergedFieldsScaleTests
{
    private const int Chains = 1_250;

    /// <summary>A root and three levels under it, which is what "inheriting 3 levels deep" asks for.</summary>
    private const int Levels = 4;

    private const int Defs = Chains * Levels;
    private const int Patches = 2_000;

    /// <summary>
    /// How many defs a patch is written over, which makes each of them the target of at most one patch and
    /// spreads them over the roots and the levels alike.
    /// </summary>
    private const int EveryNthDef = Defs / Patches;

    private const int Runs = 50;

    /// <summary>One merge per def that has a parent, and one per patch.</summary>
    private const int Merges = (Chains * (Levels - 1)) + Patches;

    [Test]
    public void Of_TheShapeTheBudgetIsSetOn_MergesEveryDefAndReportsWhatItTook()
    {
        var defs = DefsOf(ReadWithoutFault("base", "defs/things.json", Chained()));
        var patches = DefsOf(ReadWithoutFault("mod", "defs/patches.json", Patching()));
        var faults = new List<ContentError>();

        // One pass to warm up, as econ bench does: a cold pass is mostly the compiler, not the merge.
        Assert.That(MergeEveryDef(defs, patches, faults), Is.EqualTo(Merges));

        var took = new long[Runs];
        for (var run = 0; run < Runs; run++)
        {
            var clock = Stopwatch.StartNew();
            MergeEveryDef(defs, patches, faults);
            clock.Stop();
            took[run] = clock.ElapsedTicks;
        }

        Array.Sort(took);
        var median = Milliseconds(took[Runs / 2]);
        var ninetyNinth = Milliseconds(took[(Runs * 99 / 100) - 1]);
        var most = Milliseconds(took[^1]);
        TestContext.Out.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"{Defs} defs in chains {Levels - 1} deep, {Patches} patches, {Merges} merges a run, {Runs} runs"));
        TestContext.Out.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"median {median} ms, 99th {ninetyNinth} ms, max {most} ms"));
        Assert.That(faults, Is.Empty, "every pair of this shape is one the rules merge");
    }

    private static string Milliseconds(long ticks) =>
        (ticks * 1000.0 / Stopwatch.Frequency).ToString("F2", CultureInfo.InvariantCulture);

    /// <summary>
    /// Every def resolved the way the goal resolves one: a def with a parent merged over its parent's own
    /// resolved form, so a chain costs one merge per level and not one per level per def, and then each
    /// patch merged over the def as it stands. Gives back how many merges that took.
    /// </summary>
    private static int MergeEveryDef(ContentValue[] defs, ContentValue[] patches, List<ContentError> faults)
    {
        var resolved = new WrittenFields[defs.Length];
        var merges = 0;
        for (var chain = 0; chain < Chains; chain++)
        {
            var root = chain * Levels;
            resolved[root] = new WrittenFields(defs[root]);
            for (var level = 1; level < Levels; level++)
            {
                var at = root + level;
                resolved[at] = new WrittenFields(
                    MergedFields.Of(defs[at].Where, resolved[at - 1], new WrittenFields(defs[at]), faults)!);
                merges++;
            }
        }

        for (var patch = 0; patch < patches.Length; patch++)
        {
            var at = patch * EveryNthDef;
            resolved[at] = new WrittenFields(
                MergedFields.Of(resolved[at].Where, resolved[at], new WrittenFields(patches[patch]), faults)!);
            merges++;
        }

        return merges;
    }

    /// <summary>
    /// The base pack: chains of a root that writes every field and three levels that each write some of
    /// them, so a resolved def really does take values from four files' worth of defs. Generated from the
    /// index alone, so the shape is the same on every machine and every run.
    /// </summary>
    private static string Chained()
    {
        var text = new StringBuilder("[\n");
        for (var chain = 0; chain < Chains; chain++)
        {
            text.AppendLine(string.Create(CultureInfo.InvariantCulture, $$"""
                  {
                    "type": "sample:thing",
                    "id": "sample:thing-{{chain:D5}}-0",
                    "count": {{chain}},
                    "rate": {{chain % 97}}.{{chain % 1000:D3}},
                    "enabled": {{(chain % 2 == 0 ? "true" : "false")}},
                    "label": "thing {{chain}}",
                    "needs": "sample:thing-{{(chain + 1) % Chains:D5}}-0",
                    "steps": [{{chain % 3}}, {{chain % 5}}, {{chain % 7}}, {{chain % 11}}],
                    "part": { "weight": {{chain % 13}}.5, "limit": {{chain * 3}} }
                  },
                  {
                    "type": "sample:thing",
                    "id": "sample:thing-{{chain:D5}}-1",
                    "parent": "sample:thing-{{chain:D5}}-0",
                    "count": {{chain + 1}},
                    "rate": {{chain % 89}}.25
                  },
                  {
                    "type": "sample:thing",
                    "id": "sample:thing-{{chain:D5}}-2",
                    "parent": "sample:thing-{{chain:D5}}-1",
                    "label": "level two {{chain}}",
                    "part": { "weight": {{chain % 11}}.25 }
                  },
                  {
                    "type": "sample:thing",
                    "id": "sample:thing-{{chain:D5}}-3",
                    "parent": "sample:thing-{{chain:D5}}-2",
                    "enabled": {{(chain % 3 == 0 ? "true" : "false")}},
                    "steps": [{{chain % 4}}, {{chain % 6}}]
                  },
                """));
        }

        return text.Append(']').ToString();
    }

    /// <summary>The mod pack's patch bodies: a couple of fields each, one of them inside the nested record.</summary>
    private static string Patching()
    {
        var text = new StringBuilder("[\n");
        for (var patch = 0; patch < Patches; patch++)
        {
            text.AppendLine(string.Create(CultureInfo.InvariantCulture, $$"""
                  {
                    "type": "sample:thing",
                    "id": "sample:thing-{{patch * EveryNthDef / Levels:D5}}-{{patch * EveryNthDef % Levels}}",
                    "count": {{patch * 7}},
                    "part": { "limit": {{patch * 11}} }
                  },
                """));
        }

        return text.Append(']').ToString();
    }

    private static ContentValue[] DefsOf(ContentFile file)
    {
        var all = file.Root;
        var defs = new ContentValue[all.ChildCount];
        for (var at = 0; at < defs.Length; at++)
        {
            defs[at] = all.Child(at);
        }

        return defs;
    }

    private static ContentFile ReadWithoutFault(string pack, string path, string text)
    {
        var read = ContentReader.Read(pack, path, Encoding.UTF8.GetBytes(text));
        Assert.That(read.Error, Is.Null, "the shape the budget is set on is a well-formed file");
        return read.File!;
    }
}
