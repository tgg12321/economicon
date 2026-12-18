// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Text;
using Economicon.Content;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The bytes of the pack <c>engine:modifier-load</c> reads: a manifest and one def carrying the eight
/// modifiers of one registered value, four adds and four multiplies, written add and multiply by turns so
/// the load measures the combining order the engine imposes and not the order the file happens to hold
/// (docs/formats/modifiers.md). The names and amounts mean nothing: a benchmark's content is synthetic
/// (design section 12). Apart from <see cref="ModifierLoad"/>, which keeps the fixture on the disk and runs
/// the tick, as the suite's other generated packs are.
/// </summary>
public static class ModifierLoadPack
{
    /// <summary>The pack the modifiers and the value they change are all named in.</summary>
    public const string PackId = "modifierload";

    /// <summary>The value the pack's modifiers change, which the module registers for them to find.</summary>
    public const string Rate = "bench.rate";

    // The values the modifiers' amounts read. Each is its own column of the scenario's table, drawn into a
    // range of its own (ModifierLoad).
    private const string Flat = "bench.flat";
    private const string Share = "bench.share";
    private const string Step = "bench.step";
    private const string Bonus = "bench.bonus";
    private const string ScaleA = "bench.scale_a";
    private const string ScaleB = "bench.scale_b";
    private const string ScaleC = "bench.scale_c";
    private const string Boost = "bench.boost";
    private const string Half = "bench.half";
    private const string One = "bench.one";

    // Any version of the game: the pack is read by this engine's own benchmark and by nothing else.
    private const string EveryGameVersion = "(,)";

    // No byte-order mark and line feeds throughout, so the pack is the same bytes on every machine and the
    // bytes on the disk can be compared with the bytes the load would write (ContentReadPack).
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>
    /// The values the amounts read, in the order the module registers them after <see cref="Rate"/>: the
    /// order a load's catalogue numbers them in, which is the order the scenario's table holds its columns in.
    /// </summary>
    public static readonly ImmutableArray<string> Amounts =
        [Flat, Share, Step, Bonus, ScaleA, ScaleB, ScaleC, Boost, Half, One];

    /// <summary>The def type the pack's one def is of, which the module registers.</summary>
    public static NamespacedId TypeId { get; } = new($"{PackId}:ruled");

    /// <summary>The def the pack's modifiers are written on.</summary>
    public static NamespacedId DefId { get; } = new($"{PackId}:rate-modifiers");

    /// <summary>The pack's files, each at its path under the pack's folder.</summary>
    public static ImmutableArray<(string Path, byte[] Bytes)> Files() =>
    [
        (PackManifest.FileName, Utf8.GetBytes(Manifest())),
        (Path.Combine("defs", "modifiers.json"), Utf8.GetBytes(Defs())),
    ];

    private static string Manifest() =>
        $"{{\n  \"id\": \"{PackId}\",\n  \"version\": \"1.0.0\",\n"
            + $"  \"gameVersions\": \"{EveryGameVersion}\",\n  \"carriesCode\": false\n}}\n";

    // One def and one field: the eight modifiers, an add and a multiply by turns, each amount a rule of one
    // to three nodes - a value of its own, or a product or a sum of two - so a tick measures the combining
    // and not the amounts (progress.md, T3).
    private static string Defs()
    {
        var file = new StringBuilder("[\n  {\n");
        file.Append($"    \"type\": \"{TypeId}\",\n    \"id\": \"{DefId}\",\n    \"modifiers\": [\n");
        Modifier(file, "add", Flat);
        Modifier(file, "multiply", ScaleA);
        Modifier(file, "add", $"{Share} * {Half}");
        Modifier(file, "multiply", $"{One} + {Boost}");
        Modifier(file, "add", Step);
        Modifier(file, "multiply", ScaleB);
        Modifier(file, "add", $"{Bonus} * {Half}");
        Modifier(file, "multiply", ScaleC);
        file.Append("    ]\n  }\n]\n");
        return file.ToString();
    }

    private static void Modifier(StringBuilder file, string kind, string amount) =>
        file.Append($"      {{ \"target\": \"{Rate}\", \"kind\": \"{kind}\", \"value\": \"{amount}\" }},\n");
}
