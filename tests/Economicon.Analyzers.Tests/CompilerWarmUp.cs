// SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.CodeAnalysis.CSharp;
using NUnit.Framework;

namespace Economicon.Analyzers.Tests;

/// <summary>
/// Runs every rule, and every generator, over a throwaway source before any test does. The costs this pays are the compiler being
/// loaded and jitted rather than anything a rule does, and each is paid once per process: creating the first
/// compilation, reading the engine's metadata to find the tier stamp, starting the compiler's analyzer driver,
/// and binding a document's semantic model. Measured on the owner's PC they are about 450 ms, 190 ms, 520 ms
/// and 400 ms; every compilation after them is a few milliseconds. Paid here they belong to the harness, so no
/// test carries them and none of them can push a fast test over the gate's one-second limit on a cold or
/// loaded machine - which a rule's first run did on ubuntu-latest in CI run 48255320934 before this ran every
/// rule rather than one.
/// </summary>
[SetUpFixture]
public class CompilerWarmUp
{
    // Stamped and breaking every rule there is, so the warm-up walks the whole path a test walks: the stamp is
    // read, the analyzer driver starts, the semantic model binds and a diagnostic is reported by each rule.
    // It is written in the shapes the tests use - a struct with a conversion operator, a property, a local, a
    // cast, arithmetic, a switch expression, an await - because the compiler jits a binder for each kind of
    // construct the first time it meets one, and a kind left out of here is paid by whichever test meets it
    // first - a call, a method handed on as a delegate and a semantic model of its own among them. The two
    // fields that hold floating point without naming it are here for the same reason: reading a framework
    // type's fields out of metadata is paid once (T8). The record struct is here because the compiler writes a
    // record's Equals, GetHashCode, ToString, Deconstruct and copy constructor the first time it meets one:
    // measured on the owner's PC, with everything else already warm, the first record declaration costs 72 ms
    // against 1 ms for every one after it, which is what took a record test to 1.6 s on macos-latest in CI run
    // 48287158365.
    private const string BreaksEveryRule = """
        namespace WarmUp;

        internal struct Held
        {
            internal float Share;
        }

        internal readonly record struct Zone(string Name, long Start);

        internal readonly struct Rate
        {
            private readonly double _raw;
            private readonly System.Numerics.Vector3 _heading;
            private readonly Held _held;
            private readonly Economicon.Core.RandomSource _rng;

            internal Rate(double raw) => _raw = raw;

            internal double Raw { get; }

            public static explicit operator double(Rate value) => value._raw / 2.0;

            internal static async System.Threading.Tasks.Task Nothing() =>
                await System.Threading.Tasks.Task.Yield();

            internal string Show(string text) =>
                $"{_raw} {text.ToUpper()} {string.Compare(text, "a")}"
                + new System.Globalization.CultureInfo("de-DE").Name
                + System.StringComparison.CurrentCulture.ToString();

            internal long Walk(System.Collections.Generic.Dictionary<string, long> holdings)
            {
                long total = 0;
                foreach (var holding in holdings)
                {
                    total += holding.Value;
                }

                return total;
            }

            internal long Scale(long amount)
            {
                var rate = (double)this;
                System.Func<int> hash = "good".GetHashCode;

                return (long)(amount * rate) + (amount switch { 0 => 1L, _ => 2L })
                    + "good".GetHashCode() + hash();
            }
        }
        """;

    // One attributed method, so the generator's whole path is walked: the attribute is found in the engine's
    // metadata, the declaration is read, a source is written and the compiler parses it.
    private const string ALogMethod = """
        internal static partial class WarmUpLog
        {
            [Economicon.Core.LogMessage(Microsoft.Extensions.Logging.LogLevel.Information, "Warm {Count}")]
            internal static partial void Warm(Economicon.Core.JsonLinesLogger logger, long count);
        }
        """;

    // One marked struct, for the byte format generator's own first run: reading a struct's fields and their
    // types' attributes, and parsing a file with an object initializer in it. And one it refuses, for the
    // first build error it makes and words.
    private const string AMarkedStruct = """
        [Economicon.Core.ByteFormat]
        internal partial struct WarmUpOrder
        {
            public long Quantity;
            public Economicon.Core.EntityId Buyer;
        }

        [Economicon.Core.ByteFormat]
        internal partial struct WarmUpLabel
        {
            public string Text;
        }
        """;

    // One view model, for the view model generator's own first run: finding Economicon.UI's attribute in
    // metadata, reading a class's properties and methods, and parsing a file of switch expressions. One bound
    // member of every kind, because a kind left out of here is a reader whose first run is paid by whichever
    // test meets it first.
    private const string AViewModel = """
        [Economicon.UI.ViewModel]
        internal sealed partial class WarmUpView
        {
            [Economicon.UI.Bound]
            public partial string Place { get; set; }

            [Economicon.UI.Bound]
            public partial long Warmth { get; set; }

            [Economicon.UI.Bound]
            public partial bool Freezing { get; set; }

            [Economicon.UI.Bound]
            public partial Economicon.Core.Fixed64 Mean { get; set; }

            [Economicon.UI.Bound]
            public partial Economicon.UI.RowsOf<WarmUpReading> Readings { get; }

            [Economicon.UI.Bound]
            public void Cool() => Warmth--;
        }

        internal struct WarmUpReading
        {
            public long Entity;
            public Economicon.Core.Fixed64 Degrees;
        }
        """;

    // And one view model for every refusal the generator makes but the one the tier earns, so the first
    // build error of each is worded here: a class declaration it cannot write into, a bound property's own
    // declaration it cannot write, a property and a row field of types the lookup has no kind for, a row that
    // declares its columns as properties, a row field the lookup cannot reach, and one name bound twice.
    private const string RefusedViewModels = """

        [Economicon.UI.ViewModel]
        internal sealed class WarmUpClosedView
        {
            [Economicon.UI.Bound]
            public long Warmth { get; set; }
        }

        [Economicon.UI.ViewModel]
        internal sealed partial class WarmUpWrittenView
        {
            [Economicon.UI.Bound]
            public long Warmth { get; set; }
        }

        [Economicon.UI.ViewModel]
        internal sealed partial class WarmUpUnknownView
        {
            [Economicon.UI.Bound]
            public partial double Rate { get; set; }
        }

        [Economicon.UI.ViewModel]
        internal sealed partial class WarmUpTallyView
        {
            [Economicon.UI.Bound]
            public partial Economicon.UI.RowsOf<WarmUpTally> Tallies { get; }
        }

        internal struct WarmUpTally
        {
            public bool Counted;
        }

        [Economicon.UI.ViewModel]
        internal sealed partial class WarmUpReadoutView
        {
            [Economicon.UI.Bound]
            public partial Economicon.UI.RowsOf<WarmUpReadout> Readouts { get; }
        }

        internal struct WarmUpReadout
        {
            public long Degrees { get; set; }
        }

        [Economicon.UI.ViewModel]
        internal sealed partial class WarmUpHiddenView
        {
            [Economicon.UI.Bound]
            public partial Economicon.UI.RowsOf<WarmUpHidden> Hiddens { get; }
        }

        internal struct WarmUpHidden
        {
            private long _degrees;

            internal readonly long Degrees => _degrees;
        }

        [Economicon.UI.ViewModel]
        internal sealed partial class WarmUpTwiceView
        {
            [Economicon.UI.Bound]
            public partial long Warmth { get; set; }

            [Economicon.UI.Bound("Warmth")]
            public partial long Degrees { get; set; }
        }
        """;

    [OneTimeSetUp]
    public void RunEveryRuleAndEveryGeneratorOnce()
    {
        foreach (var rule in EveryDeterminismRule.Instances)
        {
            ReportedByRule.Over(rule, BreaksEveryRule, tier: "L");
        }

        // The generator's own first run: starting the compiler's generator driver and parsing what it wrote.
        GeneratedByLogMessages.Over(ALogMethod, tier: "L");
        GeneratorRun.Of(new ByteFormatGenerator(), AMarkedStruct, tier: "L");
        GeneratorRun.Of(new ViewModelGenerator(), AViewModel + RefusedViewModels, tier: null);

        // A tier of its own, for the refusal the assembly earns rather than the class: nothing else the
        // generator reports is made for a view model in simulation code, so no other run words it.
        GeneratorRun.Of(new ViewModelGenerator(), AViewModel, tier: "L");

        // A second run over an edited file, with the compiler recording what each step did, as the caching
        // tests ask for it. The first such run costs 150 ms on the owner's PC and took whichever caching test
        // ran first to 1.5 s on ubuntu-latest in CI run 48321967046.
        GeneratorRun.OutputsOfASecondRun(
            new ByteFormatGenerator(),
            AMarkedStruct,
            static first => first.ReplaceSyntaxTree(
                first.SyntaxTrees.Single(), CSharpSyntaxTree.ParseText("// Edited.\n" + AMarkedStruct)));
    }
}
