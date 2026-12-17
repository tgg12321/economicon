// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli.Tests;

/// <summary>
/// The scenario the failure-bundle tests run: the stand-in mod's workshop (testmods/TestMod,
/// <see cref="TestMod.WorkshopModule"/>), whose rule breaks on the tick it builds past its room, and the
/// catalog a run of it is given. Shared by the tests of the bundle a failed run writes and of the replay
/// that reads one back, so both speak of the same run.
/// </summary>
internal static class WorkshopScenario
{
    public const int Ticks = 6;

    // The workshop builds one widget more than the tick's number, so a workshop with room for three breaks
    // its rule on the first tick that builds four.
    public const int Capacity = 3;
    public const int TheTickTheRuleBreaks = 3;

    public const string TheMod = "testmod:mod";
    public const string TheRule = "testmod:within-capacity";
    public const string TheScenario = "test:bundles";

    // A hash no world of this scenario reaches, so a claim about it is a failure of the tick it names.
    public const string NoWorldsHash = "0000000000000000";
    public const int TheTickTheClaimFails = 1;

    // The modules a test adds to the scenario beside the two it already names.
    public const string TheThrowingModule =
        ",\n    { \"id\": \"" + ThrowingModule.Named + "\", \"version\": \"1.0.0\" }";

    /// <summary>A claim that the world hashes at <paramref name="tick"/> to something it never does.</summary>
    public static string TheHashClaim(int tick) =>
        $$"""{ "hash": "{{NoWorldsHash}}", "tick": {{tick.ToString(null as IFormatProvider)}} }""";

    public static ModuleCatalog TheCatalog(long capacity = long.MaxValue) =>
        new(() => new DiagModule(), () => new TestMod.WorkshopModule { Capacity = capacity });

    /// <summary>
    /// The scenario file, with the claims, settings and further modules a test adds to it.
    /// </summary>
    public static string TheWorkshopScenario(string claims = "", string settings = "", string modules = "") =>
        $$"""
        {
          "formatVersion": 2,
          "name": "{{TheScenario}}",
          "modules": [
            { "id": "diag:load", "version": "1.0.0" },
            { "id": "{{TheMod}}", "version": "2.1.0" }{{modules}}
          ],
          "seed": 7,
          "ticks": {{Ticks}},
          "settings": { {{settings}} },
          "assertions": [{{claims}}]
        }
        """;
}
