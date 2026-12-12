// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using SampleBasePack;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// One def type and the names its file writes, so that a def file of the same shape - the same values on
/// the same lines - can be written for the base pack's type and for the mod's. Everything a modder's def
/// type gets is proved by writing one file for each of the two and comparing what came out, so a def type
/// outside the engine cannot quietly take a path of its own.
/// </summary>
internal sealed record DefTypeUnderTest(
    NamespacedId TypeId,
    NamespacedId DefId,
    NamespacedId OtherId,
    string Whole,
    string Fraction,
    string Truth,
    string Words,
    string Reference,
    string List,
    string Nested,
    string NestedFraction,
    string NestedWhole,
    string Optional)
{
    /// <summary>The base pack's def type, brought by the engine's own sample content.</summary>
    public static readonly DefTypeUnderTest Sample = new(
        BasePack.ThingType,
        new NamespacedId("sample:thing-001"),
        new NamespacedId("sample:thing-002"),
        Whole: "count",
        Fraction: "rate",
        Truth: "enabled",
        Words: "label",
        Reference: "needs",
        List: "steps",
        Nested: "measure",
        NestedFraction: "weight",
        NestedWhole: "limit",
        Optional: "note");

    /// <summary>The same, for the def type the stand-in mod brings.</summary>
    public static readonly DefTypeUnderTest Mod = new(
        WidgetPack.WidgetType,
        new NamespacedId("testmod:widget-001"),
        new NamespacedId("testmod:widget-002"),
        Whole: "batch",
        Fraction: "price",
        Truth: "sold",
        Words: "name",
        Reference: "madeIn",
        List: "trail",
        Nested: "grade",
        NestedFraction: "weight",
        NestedWhole: "limit",
        Optional: "note");

    /// <summary>
    /// A def ID nothing of either pack declares, and the same text for both def types: the two def files are
    /// written value for value alike, so what a fault's column points at can be compared between them.
    /// </summary>
    public const string Nowhere = "nowhere:nobody";

    public string PackId => TypeId.Pack;

    /// <summary>
    /// The fields of a whole def on one line, which a def, an add and a replacing body all write in full. Its
    /// reference names the def <paramref name="id"/> itself, which every load that holds the def can find.
    /// </summary>
    public string TheFieldsOf(string id) =>
        $"\"{Whole}\": 1, \"{Fraction}\": 0.5, \"{Truth}\": true, \"{Words}\": \"one\", "
        + $"\"{Reference}\": \"{id}\", \"{List}\": [1, 2], "
        + $"\"{Nested}\": {{ \"{NestedFraction}\": 0.25, \"{NestedWhole}\": 4 }}";

    /// <summary>The one field a patch of this def type writes, and the value it writes.</summary>
    public string OneField => $"\"{Whole}\": 42";

    /// <summary>An ID of this def type's own pack that no file declares a def under.</summary>
    public string Nobody => $"{TypeId.Pack}:nobody";

    /// <summary>
    /// Text with everything this def type calls its own - its pack, its name, its fields' names - replaced
    /// by the role each plays, so that what two def types' files and reports say can be compared character
    /// for character. The replacements need not read well; they need to be the same for either def type.
    /// </summary>
    public string ByRole(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return text
            .Replace($"\"{Whole}\"", "\"<whole>\"", StringComparison.Ordinal)
            .Replace($"\"{Fraction}\"", "\"<fraction>\"", StringComparison.Ordinal)
            .Replace($"\"{Truth}\"", "\"<truth>\"", StringComparison.Ordinal)
            .Replace($"\"{Words}\"", "\"<words>\"", StringComparison.Ordinal)
            .Replace($"\"{Reference}\"", "\"<reference>\"", StringComparison.Ordinal)
            .Replace($"\"{List}\"", "\"<list>\"", StringComparison.Ordinal)
            .Replace($"\"{Nested}\"", "\"<nested>\"", StringComparison.Ordinal)
            .Replace($"{TypeId.Pack}:", "<pack>:", StringComparison.Ordinal)
            .Replace(TypeId.Name, "<type>", StringComparison.Ordinal);
    }

    /// <summary>A def of this type under <paramref name="id"/>, on one line, with whatever is added to it.</summary>
    public string DefOf(string id, string extra = "") =>
        $"{{ \"type\": \"{TypeId}\", \"id\": \"{id}\", {TheFieldsOf(id)}{extra} }}";

    /// <summary>
    /// One of the four things a pack does to a def of an earlier pack, on one line. An add and a replace
    /// bring a whole def, so their bodies hold every field; a patch names one; a remove holds none.
    /// </summary>
    public string OperationOn(string operation, string id)
    {
        var body = operation switch
        {
            "patch" => OneField,
            "remove" => string.Empty,
            _ => TheFieldsOf(id),
        };
        return $"{{ \"type\": \"{TypeId}\", \"id\": \"{id}\", \"{operation}\": {{ {body} }} }}";
    }

    /// <summary>
    /// A def that inherits from another and writes one field of its own, on one line: everything else about
    /// it, its def type's required fields included, comes from the def above it.
    /// </summary>
    public string ChildOf(string id, string parent) =>
        $"{{ \"type\": \"{TypeId}\", \"id\": \"{id}\", \"parent\": \"{parent}\", \"{Words}\": \"its own\" }}";

    /// <summary>
    /// A chain of defs of this type, each inheriting from the one before it and the first from nothing, so
    /// the def at a given depth is the one named for it.
    /// </summary>
    public string[] Chain(int defs)
    {
        var chain = new string[defs];
        for (var at = 0; at < defs; at++)
        {
            chain[at] = at == 0 ? DefOf(InTheChain(0)) : ChildOf(InTheChain(at), InTheChain(at - 1));
        }

        return chain;
    }

    /// <summary>The name the def at a depth of the chain is written under.</summary>
    public string InTheChain(int at) =>
        $"{TypeId.Pack}:link-{at.ToString("00", CultureInfo.InvariantCulture)}";

    /// <summary>What a def writes to name the def it inherits from.</summary>
    public static string Inheriting(string id) => $", \"parent\": \"{id}\"";

    /// <summary>A def file of this type's entries, one to a line, the first under the opening bracket.</summary>
    public static string FileOf(params string[] entries) =>
        "[\n" + string.Join(",\n", entries.Select(entry => "  " + entry)) + "\n]";

    /// <summary>A def file of one sound def: thirteen lines, laid out alike for either def type.</summary>
    public string File() => $$"""
        [
          {
            "type": "{{TypeId}}",
            "id": "{{DefId}}",
            "{{Whole}}": 1,
            "{{Fraction}}": 0.5,
            "{{Truth}}": true,
            "{{Words}}": "one",
            "{{Reference}}": "{{DefId}}",
            "{{List}}": [1, 2],
            "{{Nested}}": { "{{NestedFraction}}": 0.25, "{{NestedWhole}}": 4 }
          }
        ]
        """;

    /// <summary>The same file with the def's own reference naming <paramref name="target"/>.</summary>
    public string FileReferringTo(NamespacedId target) =>
        Instead($"\"{Reference}\": \"{DefId}\"", $"\"{Reference}\": \"{target}\"");

    /// <summary>
    /// The same file with one fault in it. Every seed keeps the file's lines where they were, so the line
    /// a fault is reported at is the same for either def type.
    /// </summary>
    public string SeededWith(string seed) => seed switch
    {
        // The list of defs is left open, so there is no def for anything else to be wrong with.
        "a def file nobody closed" => File()[..File().LastIndexOf(']')],
        "a field nobody declared" => Instead($"\"{Whole}\": 1,", $"\"{Whole}\": 1, \"nope\": 1,"),
        "a field of the wrong type" => Instead($"\"{Truth}\": true", $"\"{Truth}\": \"yes\""),
        "a field written as null" => Instead($"\"{Words}\": \"one\"", $"\"{Words}\": null"),
        "a reference that is not a name" =>
            Instead($"\"{Reference}\": \"{DefId}\"", $"\"{Reference}\": \"Not A Name\""),
        "a def id that is not a name" => Instead($"\"id\": \"{DefId}\"", "\"id\": \"Not A Name\""),
        "a required field left out" => Instead($"\"{Truth}\": true,", string.Empty),
        "a whole number with a fraction" => Instead($"\"{Whole}\": 1", $"\"{Whole}\": 1.5"),
        "a number past what the field holds" =>
            Instead($"\"{Fraction}\": 0.5", $"\"{Fraction}\": 99999999999"),
        "a reference to a def that does not exist" =>
            Instead($"\"{Reference}\": \"{DefId}\"", $"\"{Reference}\": \"{Nowhere}\""),
        _ => throw new ArgumentOutOfRangeException(nameof(seed), seed, "no def file is seeded with that"),
    };

    /// <summary>
    /// The IDs a fault about <paramref name="field"/> names: the def type, the def when the file got far
    /// enough to name one, and the field path. A file nobody can parse is about no def at all.
    /// </summary>
    public string[] IdsOf(string field) => field switch
    {
        "" => [],
        "id" => [TypeId.ToString(), "id"],

        // A broken reference names what it could not find as well, which no stage-(b) fault has to.
        "reference-nobody" => [TypeId.ToString(), DefId.ToString(), Reference, Nowhere],
        _ => [TypeId.ToString(), DefId.ToString(), NameOf(field)],
    };

    private string NameOf(string field) => field switch
    {
        "truth" => Truth,
        "words" => Words,
        "reference" => Reference,
        "whole" => Whole,
        "fraction" => Fraction,
        _ => field,
    };

    private string Instead(string written, string seeded) =>
        File().Replace(written, seeded, StringComparison.Ordinal);
}
