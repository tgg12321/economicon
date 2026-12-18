// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The engine's hash trail: the lines its sections write over the fixed input set, which CI compares byte for
/// byte between Windows, Linux, macOS and the native build. These run over a prefix of the input set, which
/// the fast tier can afford; the whole set is written by the verb's own slow tests.
/// </summary>
public class EngineTrailTests
{
    // A prefix of the full set. Every outcome kind the whole set reaches is reached inside the first 64
    // inputs of every row (progress.md, T1), so this has 16 times the margin it needs.
    private const int ReducedInputs = 1_024;

    private const int SampleLines = 128;

    private const string UnfusedSection = "engine:unfused";

    private const string Fixed64Section = "engine:fixed64";

    private const string DMathSection = "engine:dmath";

    private const string DrawsSection = "engine:rng-draws";

    private const string FloatMathSection = "engine:float-math";

    private const string KeptMathSection = "engine:kept-math";

    private const string IdKeysSection = "engine:id-keys";

    private const string EntityIdsSection = "engine:entity-ids";

    private const string CoreLoadSection = "engine:core-load";

    private const string PackRulesSection = "engine:pack-rules";

    // A prefix of the core-load section's own ticks, as the reduced input set is a prefix of the whole one:
    // what these tests ask of that section is that it is in the trail and under its own name, which holds at
    // any number of ticks. Its own tests read its lines (CoreLoadTrailTests).
    private const int FewCoreLoadTicks = 2;

    // The allocator script's bound, as the section writes it: 256 slots handed out over and over, so the row
    // is as much about the order a freed slot comes back in as about the first ID of each slot.
    private const int ScriptSlotBound = 256;

    // Every operation Fixed64FingerprintTests folds except "to double", which writes a double and so has no
    // place in a trail two machines compare (goal.md, *Done when*, **Content**).
    private static readonly string[] Fixed64Operations =
    [
        "add", "subtract", "negate", "multiply", "divide", "from-long", "from-int", "compare", "equals",
        "equal", "not-equal", "less", "less-or-equal", "greater", "greater-or-equal", "text",
    ];

    // Every function Fixed64FingerprintTests folds, each of the five taking both a long and a Fixed64 keeping
    // its two rows: an overload that started picking the other argument would move one row and leave the
    // other where it was.
    private static readonly string[] DMathFunctions =
    [
        "abs-long", "abs-fixed64", "sign-long", "sign-fixed64", "min-long", "min-fixed64", "max-long",
        "max-fixed64", "clamp-long", "clamp-fixed64", "floor", "ceiling", "round", "truncate", "add-long",
        "subtract-long", "multiply-long", "scale", "sqrt", "exp", "log", "pow",
    ];

    // Every draw kind RandomFingerprintTests folds, on each of the two streams a key can name: the kind and
    // the stream together, because a stream that started salting its key differently would move one of the
    // pair and leave the other where it was.
    private static readonly string[] DrawKinds =
    [
        "entity-next-bits", "entity-next-long", "entity-next-fraction",
        "chunk-next-bits", "chunk-next-long", "chunk-next-fraction",
    ];

    // Every function the float math library gives, which FingerprintTests folds over its own arguments: here
    // they are taken over the trail's inputs instead, because what two machines have to agree on is the
    // functions, not the input set (progress.md, T3).
    private static readonly string[] FloatMathFunctions =
    [
        "exp", "log", "log10", "pow", "sin", "cos", "tan", "sincos-sine", "sincos-cosine", "asin", "acos",
        "atan2", "single-exp", "single-log", "single-log10", "single-pow", "single-sin", "single-cos",
        "single-acos",
    ];

    // The rows of the kept-math section: one a width, each folding every member of that width the ban list
    // keeps, which a tier A assembly may still call (quality/BannedSymbols.Sim.txt, progress.md T8).
    private static readonly string[] KeptMathWidths = ["kept-double", "kept-single"];

    // The IDs whose keys are a line of their own, the fixed list RandomFingerprintTests already folds with the
    // trail's own ID where that list names a mod's system: the names the engine gives parts, two names a
    // character apart, a pack and a name of one character, every character class the rule allows, and both
    // ways to reach the 128-character limit.
    private static readonly string[] Ids =
    [
        "a:b",
        "engine:entity-ids",
        "engine:rng-draws",
        "engine:tick",
        "engine:tock",
        "economicon:diag-load",
        "diag:system0.series0",
        "diag:system9.series9",
        "my_pack-2.0:some.name_1-x",
        "engine:hash-trail",
        "0:0",
        new string('z', 64) + ":" + new string('z', 63),
        "pack:" + new string('a', 123),
    ];

    // The two things a step of the allocator's script does, each folded over the whole script.
    private static readonly string[] ScriptActions = ["allocate", "remove"];

    private static readonly string[] NoValueAtAll = ["-"];

    // The trail over the reduced set, written once for the whole fixture. The reduced set is fixed, so every
    // test that only reads the trail reads the same bytes; building it per test put fifteen folds of the
    // reduced input set in the fast tier, and the fast tier is also run nested inside the full gate
    // (PublicApiGateTests), where a loaded CI runner measured one of them at 1.1 s against the 1 s limit
    // (progress.md, T4). Written under the invariant culture whatever the test touching it first has set.
    private static readonly byte[] TheTrail = BytesWrittenUnderTheInvariantCulture();

    // A value is 16 hex digits (raw bits), a small signed number (a comparison or a flag), a Fixed64's
    // invariant decimal text, or '-' where the operation failed. No form of a float or a double is among
    // them: nothing here can hold an exponent, a NaN or an infinity.
    private static readonly Regex AValueOfTheTrail = new(
        @"^(-|[0-9a-f]{16}|-?[0-9]+(?:\.[0-9]+)?)$",
        RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        TimeSpan.FromSeconds(5));

    /// <summary>The number sections and the rows each must hold.</summary>
    private static IEnumerable<TestCaseData> SectionRows()
    {
        yield return Case(Fixed64Section, Fixed64Operations);
        yield return Case(DMathSection, DMathFunctions);
        yield return Case(DrawsSection, DrawKinds);
        yield return Case(FloatMathSection, FloatMathFunctions);
        yield return Case(KeptMathSection, KeptMathWidths);
    }

    /// <summary>
    /// The failures each section's rows reach inside the reduced input set. A section that reached one its
    /// rows cannot give, or missed one they do, would be as wrong as a result that moved.
    /// </summary>
    private static IEnumerable<TestCaseData> SectionFailures()
    {
        yield return Case(Fixed64Section, ["overflow", "divide-by-zero"]);
        yield return Case(DMathSection, ["overflow", "divide-by-zero", "refused"]);

        // Only the span draw refuses, and it refuses the span that holds no number - the one failure the
        // random source's contract names.
        yield return Case(DrawsSection, ["refused"]);
    }

    private static IEnumerable<string> SectionNames()
    {
        yield return UnfusedSection;
        yield return Fixed64Section;
        yield return DMathSection;
        yield return DrawsSection;
        yield return FloatMathSection;
        yield return KeptMathSection;
        yield return IdKeysSection;
        yield return EntityIdsSection;
        yield return CoreLoadSection;
        yield return PackRulesSection;
    }

    [TestCaseSource(nameof(SectionRows))]
    public void Section_HoldsEveryOperationTheFingerprintTestsFoldExceptTheOneGivingADouble(
        string section, string[] operations)
    {
        var written = LinesOf(section).Select(OperationOf).Distinct(StringComparer.Ordinal);

        Assert.That(written, Is.EquivalentTo(operations));
    }

    [TestCaseSource(nameof(SectionRows))]
    public void Section_GivesEachOperationItsSampleLinesAndOneFoldLineNamingTheInputCount(
        string section, string[] operations)
    {
        var lines = LinesOf(section);

        Assert.Multiple(() =>
        {
            foreach (var operation in operations)
            {
                var ofTheOperation = LinesOfTheOperation(lines, operation);
                Assert.That(ofTheOperation, Has.Length.EqualTo(SampleLines + 1), operation);
                Assert.That(
                    ofTheOperation[^1],
                    Does.StartWith($"{section} {operation} fold {ReducedInputs} "),
                    operation);
            }
        });
    }

    // Proof that a failure is written as an outcome and never as a value: every failure these rows give
    // happens inside this prefix, and the line that records one carries no number at all.
    [TestCaseSource(nameof(SectionFailures))]
    public void Section_WritesAFailureAsItsOutcomeWordAndNoValue(string section, string[] failures)
    {
        var failed = SampleLinesOf(section)
            .Where(fields => !string.Equals(fields[^2], "ok", StringComparison.Ordinal))
            .ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(
                failed.Select(fields => fields[^2]).Distinct(StringComparer.Ordinal),
                Is.EquivalentTo(failures));
            Assert.That(
                failed.Select(fields => fields[^1]).Distinct(StringComparer.Ordinal),
                Is.EqualTo(NoValueAtAll));
        });
    }

    [TestCaseSource(nameof(SectionNames))]
    public void Section_WritesNoValueAFloatOrADoubleCouldHaveWritten(string section)
    {
        var values = SampleLinesOf(section).Select(fields => fields[^1]);

        Assert.That(values.Where(value => !AValueOfTheTrail.IsMatch(value)), Is.Empty);
    }

    // The one input that chooses what is produced is the trail's name, and the sections it names are declared
    // in one array beside the verb. This is what the comparing job in CI rests on without holding a list of
    // its own: a section left out of that array, or added to it, shows up here and nowhere in the workflow.
    [Test]
    public void Trail_HoldsEverySectionTheEngineDeclares_InTheOrderTheyAreDeclaredIn()
    {
        var written = Encoding.UTF8.GetString(TheTrail)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Split(' ')[0])
            .Distinct(StringComparer.Ordinal);

        Assert.That(
            written,
            Is.EqualTo(new[]
            {
                UnfusedSection, Fixed64Section, DMathSection, DrawsSection, FloatMathSection,
                KeptMathSection, IdKeysSection, EntityIdsSection, CoreLoadSection, PackRulesSection,
            }));
    }

    // The keys the IDs hash to are the other half of every draw above: a stream is keyed by the system that
    // draws from it, so a key that hashed differently on one machine would move every draw on it. The list is
    // short and fixed, so every ID gets a line of its own rather than a sample.
    [Test]
    public void IdKeys_HoldsALineForEveryIdOfTheFixedList_CarryingTheKeyNamespacedIdGives()
    {
        var lines = SampleLinesOf(IdKeysSection);

        Assert.Multiple(() =>
        {
            Assert.That(lines.Select(fields => fields[2]), Is.EqualTo(Ids));
            Assert.That(
                lines.Select(fields => fields[^1]),
                Is.EqualTo(Ids.Select(text => TrailRow.Hex(new NamespacedId(text).Key))));
            Assert.That(
                LinesOf(IdKeysSection)[^1],
                Does.StartWith($"{IdKeysSection} key fold {Ids.Length} "));
        });
    }

    // The allocator's own line of evidence, replayed against a real allocator: every ID the section says was
    // handed out is the ID a fresh allocator hands out at that step, and every ID it says was taken back is
    // one the allocator will take back. An allocator that reused a slot at a different moment, or bumped a
    // reuse counter a different number of times, would fail here rather than only in the comparison.
    [Test]
    public void EntityIds_HoldsTheIdsAFreshAllocatorHandsOutAndTakesBack_InScriptOrder()
    {
        var allocator = new EntityIdAllocator(ScriptSlotBound);
        var lines = SampleLinesOf(EntityIdsSection);

        Assert.Multiple(() =>
        {
            foreach (var fields in lines)
            {
                var id = IdOfTheLine(fields[^1]);
                if (string.Equals(fields[1], "allocate", StringComparison.Ordinal))
                {
                    Assert.That(allocator.Allocate(), Is.EqualTo(id), fields[2]);
                }
                else
                {
                    Assert.That(allocator.IsAlive(id), Is.True, fields[2]);
                    allocator.Remove(id);
                }
            }

            Assert.That(lines, Has.Length.EqualTo(SampleLines));
        });
    }

    // Each of the script's two actions folds its own results over the whole script, so a step that changed
    // from one action to the other moves both counts, and a changed ID moves one fold.
    [Test]
    public void EntityIds_FoldsAllocationsAndRemovalsApart_OverEveryStepOfTheScript()
    {
        var folds = LinesOf(EntityIdsSection)
            .Select(line => line.Split(' '))
            .Where(fields => string.Equals(fields[2], "fold", StringComparison.Ordinal))
            .ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(folds.Select(fields => fields[1]), Is.EqualTo(ScriptActions));
            Assert.That(
                folds.Sum(fields => int.Parse(fields[3], CultureInfo.InvariantCulture)),
                Is.EqualTo(ReducedInputs));
        });
    }

    // What the trail is for: a CI log that says what moved. One operation's results taken one step off, and
    // the lines that differ are that operation's and name it, so the first differing line of the comparison
    // points at it and nothing else has to be read.
    [Test]
    public void Section_WithOneOperationsResultsMoved_DiffersOnlyInLinesNamingThatOperation()
    {
        const string Moved = "multiply";
        var rows = NumberRows.Fixed64Operations();

        var before = LinesWrittenBy(rows);
        var after = LinesWrittenBy(OneStepOff(rows, Moved));

        var differing = before.Zip(after).Where(pair => !string.Equals(pair.First, pair.Second, StringComparison.Ordinal));
        Assert.Multiple(() =>
        {
            Assert.That(after, Has.Length.EqualTo(before.Length));
            Assert.That(differing.Select(pair => OperationOf(pair.Second)).Distinct(StringComparer.Ordinal), Is.EqualTo(new[] { Moved }));
            Assert.That(FoldLinesDifferingBetween(before, after), Is.EqualTo(new[] { Moved }));
        });
    }

    // Two folds of the whole reduced set, so the slow tier: check.ps1 -Full and every CI job run it.
    [Test]
    [Category("Slow")]
    public void Trail_WrittenTwiceInOneProcess_IsTheSameBytes()
    {
        var first = BytesOfTheTrail();
        var second = BytesOfTheTrail();

        Assert.That(second, Is.EqualTo(first).And.Not.Empty);
    }

    // A machine's culture decides what a decimal point and the digits of a number look like, and the runners
    // CI uses are not all set to one culture. Every value the trail writes has to be the invariant one's.
    [TestCase("en-US")]
    [TestCase("de-DE")]
    [TestCase("tr-TR")]
    [Category("Slow")]
    public void Trail_UnderACulture_IsTheSameBytesAsUnderTheInvariantOne(string culture)
    {
        using var _ = new WhileTheCultureIs(culture);

        Assert.That(BytesOfTheTrail(), Is.EqualTo(TheTrail).And.Not.Empty);
    }

    // The three cases above cannot fail while the build runs with invariant globalization: every named
    // culture formats as the invariant one does (work/m1-rng-ids/questions.md, A6). This is the case with
    // teeth - a culture whose decimal separator and signs really differ, which is what a value formatted
    // through the current culture would show.
    [Test]
    [Category("Slow")]
    public void Trail_UnderACultureWhoseNumbersReadDifferently_IsTheSameBytesAsUnderTheInvariantOne()
    {
        using var _ = new WhileTheCultureIs(WhileTheCultureIs.WhereNumbersReadDifferently());

        Assert.That(BytesOfTheTrail(), Is.EqualTo(TheTrail).And.Not.Empty);
    }

    // The test goal.md asks to run in the Windows CI job, where a line ending is the one the platform would
    // have chosen: over the reduced set, so the fast tier carries it on every push.
    [Test]
    public void Trail_HoldsNoCarriageReturn()
    {
        Assert.That(TheTrail, Has.None.EqualTo((byte)'\r'));
    }

    /// <summary>
    /// The same rows with <paramref name="operation"/>'s results one step off: its last character flipped
    /// between '0' and '1', which changes every result it gives and leaves its failures the failures they
    /// were.
    /// </summary>
    private static TrailRow[] OneStepOff(TrailRow[] rows, string operation) =>
        rows.Select(row => string.Equals(row.Name, operation, StringComparison.Ordinal)
                ? row with { Run = (left, right, third) => LastCharacterFlipped(row.Run(left, right, third)) }
                : row)
            .ToArray();

    private static string LastCharacterFlipped(string value) =>
        string.Concat(value.AsSpan(0, value.Length - 1), value[^1] == '0' ? "1" : "0");

    /// <summary>
    /// The ID a line of the allocator's section carries: its reuse counter above its slot, read back through
    /// the text form <see cref="EntityId.Parse"/> takes, which is the only way to make one from outside the
    /// engine.
    /// </summary>
    private static EntityId IdOfTheLine(string value)
    {
        var bits = ulong.Parse(value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);

        return EntityId.Parse(FormattableString.Invariant($"{(int)(uint)bits}#{(uint)(bits >> 32)}"));
    }

    private static string[] LinesWrittenBy(TrailRow[] rows)
    {
        using var output = new MemoryStream();
        HashTrail.Write(output, EngineTrail.SectionOf("fixed64", rows, ReducedInputs, SampleLines));

        return Encoding.UTF8.GetString(output.ToArray()).Split('\n', StringSplitOptions.RemoveEmptyEntries);
    }

    /// <summary>The operations whose fold line - the one word covering every input - is not what it was.</summary>
    private static string[] FoldLinesDifferingBetween(string[] before, string[] after) =>
        before.Zip(after)
            .Where(pair => string.Equals(pair.First.Split(' ')[2], "fold", StringComparison.Ordinal))
            .Where(pair => !string.Equals(pair.First, pair.Second, StringComparison.Ordinal))
            .Select(pair => OperationOf(pair.Second))
            .ToArray();

    private static TestCaseData Case(string section, string[] rowsOrFailures) =>
        new TestCaseData(section, rowsOrFailures).SetArgDisplayNames(section);

    private static byte[] BytesWrittenUnderTheInvariantCulture()
    {
        using var _ = new WhileTheCultureIs(WhileTheCultureIs.Invariant);

        return BytesOfTheTrail();
    }

    private static byte[] BytesOfTheTrail()
    {
        using var output = new MemoryStream();
        HashTrail.Write(output, EngineTrail.Sections(ReducedInputs, SampleLines, FewCoreLoadTicks));

        return output.ToArray();
    }

    private static string[] LinesOf(string section) =>
        Encoding.UTF8.GetString(TheTrail)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Where(line => line.StartsWith(section + " ", StringComparison.Ordinal))
            .ToArray();

    private static string[] LinesOfTheOperation(string[] lines, string operation) =>
        lines.Where(line => string.Equals(OperationOf(line), operation, StringComparison.Ordinal)).ToArray();

    private static string OperationOf(string line) => line.Split(' ')[1];

    // The fields of every line of the section but its fold lines, which carry a count where a result's
    // outcome is.
    private static string[][] SampleLinesOf(string section) =>
        LinesOf(section)
            .Select(line => line.Split(' '))
            .Where(fields => !string.Equals(fields[2], "fold", StringComparison.Ordinal))
            .ToArray();
}
