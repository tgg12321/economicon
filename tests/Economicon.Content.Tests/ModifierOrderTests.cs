// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// The order a value's modifiers are taken in, over the load path a mod goes through
/// (docs/formats/modifiers.md): by pack in load order, then by file, then by the line in that file, and never
/// by the def or the field a modifier was written on. A later pack's modifier therefore comes after every
/// modifier of the pack it changes, even when it reached the value by patching a def that pack wrote first.
/// </summary>
public class ModifierOrderTests
{
    private const string Rate = "sample.rate";

    private static readonly string[] TheBasePackThenTheMod = ["base", "mod"];

    private static readonly string[] TheFirstFileThenTheSecond = ["defs/a.json", "defs/b.json"];

    private static readonly RuleValueCatalogue Registered = new(
    [
        new RuleValue(Rate, RuleValueType.Fixed64) { Readable = true, AcceptsAdd = true, AcceptsMultiply = true },
    ]);

    // The case the order is worth pinning for: a half and a three multiply to different Fixed64 results
    // depending on which is taken first, because a multiply rounds to the nearest step (ties to even). The
    // base pack's three comes first, so one step becomes three steps and then two; the other way round the
    // half would round the one step away to nothing.
    [Test]
    public void ModifiersOf_AModPatchingADefTheBasePackWroteFirst_TakesTheBasePacksModifierFirst()
    {
        using var folder = TestFolder.Create();
        using var packs = Opened(folder);

        var load = ContentLoad.Of(packs, Rules.Registered(), Registered);

        Assert.That(load.Errors, Is.Empty, Faults(load));
        var modifiers = load.Rules.ModifiersOf(Rate);
        Assert.Multiple(() =>
        {
            Assert.That(modifiers.InOrder.Select(each => each.Where.Pack), Is.EqualTo(TheBasePackThenTheMod));
            Assert.That(modifiers.Adds, Is.Zero, "both modifiers multiply");
            Assert.That(Combined(modifiers, 1), Is.EqualTo(2), "one step, times three, times a half");
        });
    }

    // Within one pack the files are taken in the order the pack set reads them and not the order the defs
    // happen to sit in: here the two agree, which is what keeps the sort honest about the simple case.
    [Test]
    public void ModifiersOf_TwoDefsOfOnePackInDifferentFiles_TakesThemByFileAndThenByLine()
    {
        using var folder = TestFolder.Create();
        Base(folder, "defs/a.json", "sample:ruled-001", Multiplying("3.0"));
        Base(folder, "defs/b.json", "sample:ruled-002", Multiplying("0.5"));
        using var packs = PackSet.Open([folder.PathOf("base")]);

        var load = ContentLoad.Of(packs, Rules.Registered(), Registered);

        Assert.That(load.Errors, Is.Empty, Faults(load));
        var modifiers = load.Rules.ModifiersOf(Rate);
        Assert.Multiple(() =>
        {
            Assert.That(modifiers.InOrder.Select(each => each.Where.File), Is.EqualTo(TheFirstFileThenTheSecond));
            Assert.That(Combined(modifiers, 1), Is.EqualTo(2), "one step, times three, times a half");
        });
    }

    /// <summary>
    /// The base pack, whose first def carries no modifier of its own and whose second multiplies by three,
    /// and a mod that patches a half onto the first def.
    /// </summary>
    private static PackSet Opened(TestFolder folder)
    {
        Base(folder, "defs/a.json", "sample:ruled-001", string.Empty);
        Base(folder, "defs/b.json", "sample:ruled-002", Multiplying("3.0"));
        folder.Write($"mod/{PackManifest.FileName}", ModManifest);
        folder.Write(
            "mod/defs/changes.json",
            $$"""
            [
              {
                "type": "sample:ruled",
                "id": "sample:ruled-001",
                "patch": { {{Multiplying("0.5")}} }
              }
            ]
            """);
        return PackSet.Open([folder.PathOf("base"), folder.PathOf("mod")]);
    }

    private static void Base(TestFolder folder, string file, string id, string modifier)
    {
        folder.Write($"base/{PackManifest.FileName}", BaseManifest);
        folder.Write($"base/{file}", $"[{ADef(id, modifier)}]");
    }

    private static string Multiplying(string value) =>
        $$"""
        "modifiers": [{ "target": "{{Rate}}", "kind": "multiply", "value": "{{value}}" }]
        """;

    /// <summary>The combined result for one row whose base value is <paramref name="baseRaw"/> raw steps.</summary>
    private static long Combined(ValueModifiers modifiers, long baseRaw)
    {
        var rows = new SampleRows([baseRaw]);
        var results = new long[1];
        var failures = new ModifierFailure[1];
        modifiers.Combine(ref rows, 0, 1, [baseRaw], new ModifierScratch(modifiers), results, failures);
        Assert.That(failures[0].Modifier, Is.Zero, "every modifier has a result for the row");
        return results[0];
    }

    private const string BaseManifest = """
        {
          "id": "base",
          "version": "1.0.0",
          "gameVersions": "(,)"
        }
        """;

    private const string ModManifest = """
        {
          "id": "mod",
          "version": "1.0.0",
          "gameVersions": "(,)",
          "dependencies": ["base"]
        }
        """;

    // The modifier, when the def carries one, goes on line 8, after the fields every def of this type writes.
    private static string ADef(string id, string modifier) => $$"""
        {
          "type": "sample:ruled",
          "id": "{{id}}",
          "base": 2.5,
          "minimum": 4,
          "closed": false,
          "label": "a thing"{{(modifier.Length == 0 ? string.Empty : $",\n  {modifier}")}}
        }
        """;

    private static string Faults(ContentLoad load) =>
        string.Join("; ", load.Errors.Select(fault => fault.ToString()));
}
