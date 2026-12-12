// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Globalization;
using System.Text;
using NUnit.Framework;
using SampleBasePack;
using SampleThing = SampleBasePack.ThingDef;

namespace Economicon.Content.Tests;

/// <summary>
/// The two shapes of an untrusted pack set that the parent chain's depth limit does not bound: thousands of
/// defs inheriting from one def, and a def every pack of a long load order changes. Both are measured here
/// rather than refused, because what bounds each of them is a limit the engine already has - how many defs
/// a pack's files may hold, and that one pack mentions one def once - and each costs one merge of a def's
/// own field count (progress.md, T7). Nothing here asserts a wall-clock time, so a busy or slow machine
/// cannot turn it red; the numbers go in progress.md.
/// </summary>
[Category("Slow")]
public class DefResolvingScaleTests
{
    /// <summary>
    /// As many packs as patch one def. One pack mentions one def once, so this is also how many operations
    /// one def can carry; a player with sixty-four mods installed is already far past what a load order
    /// holds in practice.
    /// </summary>
    private const int Packs = 64;

    private const string Defs = "defs/things.json";

    /// <summary>
    /// The width measured at two sizes four times apart, so progress.md can say whether width grows worse
    /// than linearly rather than only how long one size took. The larger is as many defs as the largest
    /// content set measured for this engine holds, which is already past anything content needs.
    /// </summary>
    [TestCase(5_000)]
    [TestCase(20_000)]
    public void Of_ThousandsOfChildrenOfOneDef_ResolvesEveryOneAndReportsWhatItTook(int children)
    {
        using var folder = TestFolder.Create();
        using var wide = TestPacks.Opened(folder, "wide", (Defs, AParentAndItsChildren(children)));
        var defTypes = BothSampleTypes();

        var clock = Stopwatch.StartNew();
        var defs = DefSet.Of(wide.Lookup, defTypes);
        clock.Stop();

        Assert.That(defs.Errors, Is.Empty, Faults(defs));
        TestContext.Out.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"{children} children of one def: {clock.Elapsed.TotalMilliseconds:F1} ms"));
        Assert.Multiple(() =>
        {
            Assert.That(defs.Defs, Has.Length.EqualTo(children + 1));

            // The last child is as resolved as the first: width is not depth.
            var last = (SampleThing)Named(defs, IdAt(children)).Value;
            Assert.That(last.Label, Is.EqualTo("the one def they all build on"), "the parent's");
            Assert.That(last.Count, Is.EqualTo(children), "its own");
        });
    }

    [Test]
    public void Of_APackPerOperationOnOneDef_AppliesEveryOneAndReportsWhatItTook()
    {
        using var folder = TestFolder.Create();
        var paths = new string[Packs];
        for (var pack = 0; pack < Packs; pack++)
        {
            paths[pack] = TestPacks.PackAt(
                folder,
                NameOf(pack),
                pack == 0 ? null : NameOf(pack - 1),
                (Defs, pack == 0 ? TheDefEveryPackPatches() : OnePacksPatch(pack)));
        }

        using var packs = PackSet.Open([.. paths]);
        Assert.That(packs.Errors, Is.Empty, string.Join("; ", packs.Errors.Select(fault => fault.ToString())));
        var defTypes = BothSampleTypes();

        var clock = Stopwatch.StartNew();
        var defs = DefSet.Of(packs.Lookup, defTypes);
        clock.Stop();

        Assert.That(defs.Errors, Is.Empty, Faults(defs));
        TestContext.Out.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"{Packs} packs each patching one def: {clock.Elapsed.TotalMilliseconds:F1} ms"));
        var patched = Named(defs, IdAt(0));
        Assert.Multiple(() =>
        {
            Assert.That(defs.Defs, Has.Length.EqualTo(1));

            // The last pack's patch is the one that stands, and the field it did not name is still the
            // base pack's: a def carrying sixty-four patches is the def the last of them left.
            Assert.That(((SampleThing)patched.Value).Count, Is.EqualTo(Packs - 1));
            Assert.That(((SampleThing)patched.Value).Label, Is.EqualTo("the def every pack patches"));
            Assert.That(patched.WhereOf("count")?.Pack, Is.EqualTo(NameOf(Packs - 1)));
        });
    }

    private static string NameOf(int pack) =>
        pack == 0 ? "base" : string.Create(CultureInfo.InvariantCulture, $"mod-{pack:D2}");

    private static string IdAt(int def) =>
        string.Create(CultureInfo.InvariantCulture, $"sample:thing-{def:D5}");

    /// <summary>
    /// One def that writes every field, and thousands of defs that name it as their parent and write one
    /// field of their own: every one of them costs one merge, and none of them is more than one level deep.
    /// </summary>
    private static string AParentAndItsChildren(int children)
    {
        var written = new StringBuilder("[\n");
        written.Append(CultureInfo.InvariantCulture, $$"""
              {
                "type": "sample:thing",
                "id": "{{IdAt(0)}}",
                "count": 0,
                "rate": 0.5,
                "enabled": true,
                "label": "the one def they all build on",
                "needs": "{{IdAt(0)}}",
                "steps": [1, 2],
                "measure": { "weight": 1.5, "limit": 3 }
              }
            """);
        for (var child = 1; child <= children; child++)
        {
            written.Append(CultureInfo.InvariantCulture, $$"""
                ,
                  {
                    "type": "sample:thing",
                    "id": "{{IdAt(child)}}",
                    "parent": "{{IdAt(0)}}",
                    "count": {{child}}
                  }
                """);
        }

        return written.Append("\n]").ToString();
    }

    private static string TheDefEveryPackPatches() => $$"""
        [
          {
            "type": "sample:thing",
            "id": "{{IdAt(0)}}",
            "count": 0,
            "rate": 0.5,
            "enabled": true,
            "label": "the def every pack patches",
            "needs": "{{IdAt(0)}}",
            "steps": [1, 2],
            "measure": { "weight": 1.5, "limit": 3 }
          }
        ]
        """;

    private static string OnePacksPatch(int pack) => string.Create(CultureInfo.InvariantCulture, $$"""
        [
          {
            "type": "sample:thing",
            "id": "{{IdAt(0)}}",
            "patch": { "count": {{pack}}, "measure": { "limit": {{pack}} } }
          }
        ]
        """);

    private static DefTypeRegistry BothSampleTypes()
    {
        var registry = new DefTypeRegistry();
        BasePack.Register(registry);
        return registry;
    }

    private static BoundDef Named(DefSet defs, string id)
    {
        var found = defs.Defs.SingleOrDefault(
            def => string.Equals(def.Id.ToString(), id, StringComparison.Ordinal));
        Assert.That(found, Is.Not.Null, $"no def called '{id}' was bound");
        return found!;
    }

    private static string Faults(DefSet defs) =>
        string.Join("; ", defs.Errors.Take(5).Select(fault => fault.ToString()));
}
