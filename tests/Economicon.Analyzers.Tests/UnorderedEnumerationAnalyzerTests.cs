// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Analyzers.Tests;

/// <summary>
/// Design section 5: simulation code never enumerates a <c>Dictionary</c> or a <c>HashSet</c>. The order a
/// hash table hands its items back in is unspecified, and for a string key it is decided by a seed that is
/// new in every process, so a tick that sums, writes or spawns in that order can reach different state on the
/// next run and on another PC.
/// </summary>
public class UnorderedEnumerationAnalyzerTests
{
    private const string ForeachOverADictionary = """
        using System.Collections.Generic;

        namespace Scratch;

        public static class Ledger
        {
            public static long Total(Dictionary<string, long> holdings)
            {
                long total = 0;
                foreach (var holding in holdings)
                {
                    total += holding.Value;
                }

                return total;
            }
        }
        """;

    private const string ForeachOverTheKeys = """
        using System.Collections.Generic;

        namespace Scratch;

        public static class Ledger
        {
            public static long Total(Dictionary<string, long> holdings)
            {
                long total = 0;
                foreach (var good in holdings.Keys)
                {
                    total += holdings[good];
                }

                return total;
            }
        }
        """;

    private const string ForeachOverTheValues = """
        using System.Collections.Generic;

        namespace Scratch;

        public static class Ledger
        {
            public static long Total(Dictionary<string, long> holdings)
            {
                long total = 0;
                foreach (var amount in holdings.Values)
                {
                    total += amount;
                }

                return total;
            }
        }
        """;

    private const string LinqOverADictionary = """
        using System.Collections.Generic;
        using System.Linq;

        namespace Scratch;

        public static class Ledger
        {
            public static long First(Dictionary<string, long> holdings) =>
                holdings.Select(holding => holding.Value).First();
        }
        """;

    private const string OrderingAHashSetByLinq = """
        using System.Collections.Generic;
        using System.Linq;

        namespace Scratch;

        public static class Ledger
        {
            public static long[] Sorted(HashSet<long> ids) => ids.OrderBy(id => id).ToArray();
        }
        """;

    private const string ForeachOverAHashSet = """
        using System.Collections.Generic;

        namespace Scratch;

        public static class Ledger
        {
            public static long Total(HashSet<long> ids)
            {
                long total = 0;
                foreach (var id in ids)
                {
                    total += id;
                }

                return total;
            }
        }
        """;

    private const string ForeachOverTheKeysOfAConcurrentDictionary = """
        using System.Collections.Concurrent;

        namespace Scratch;

        public static class Ledger
        {
            public static long Total(ConcurrentDictionary<string, long> holdings)
            {
                long total = 0;
                foreach (var good in holdings.Keys)
                {
                    total += holdings[good];
                }

                return total;
            }
        }
        """;

    private const string ForeachOverADictionaryHeldInVar = """
        using System.Collections.Generic;

        namespace Scratch;

        public static class Ledger
        {
            public static long Total()
            {
                var holdings = new Dictionary<string, long> { ["grain"] = 2 };
                long total = 0;
                foreach (var holding in holdings)
                {
                    total += holding.Value;
                }

                return total;
            }
        }
        """;

    private const string ForeachOverADictionaryAMethodReturned = """
        using System.Collections.Generic;

        namespace Scratch;

        public static class Ledger
        {
            public static Dictionary<string, long> Holdings() => new();

            public static long Total()
            {
                long total = 0;
                foreach (var holding in Holdings())
                {
                    total += holding.Value;
                }

                return total;
            }
        }
        """;

    private const string ForeachOverADictionaryInterface = """
        using System.Collections.Generic;

        namespace Scratch;

        public static class Ledger
        {
            public static long Total(IReadOnlyDictionary<string, long> holdings)
            {
                long total = 0;
                foreach (var holding in holdings)
                {
                    total += holding.Value;
                }

                return total;
            }
        }
        """;

    private const string AHashSetHandedToSomethingThatEnumeratesIt = """
        using System.Collections.Generic;

        namespace Scratch;

        public static class Ledger
        {
            public static List<long> Listed(HashSet<long> ids) => new List<long>(ids);
        }
        """;

    private const string AHashSetSpreadIntoAnArray = """
        using System.Collections.Generic;

        namespace Scratch;

        public static class Ledger
        {
            public static long[] Listed(HashSet<long> ids) => [.. ids];
        }
        """;

    private const string ADictionarysEnumeratorTakenByHand = """
        using System.Collections.Generic;

        namespace Scratch;

        public static class Ledger
        {
            public static long Total(Dictionary<string, long> holdings)
            {
                long total = 0;
                var holding = holdings.GetEnumerator();
                while (holding.MoveNext())
                {
                    total += holding.Current.Value;
                }

                return total;
            }
        }
        """;

    private const string AConcurrentDictionaryCopiedToAnArray = """
        using System.Collections.Concurrent;
        using System.Collections.Generic;

        namespace Scratch;

        public static class Ledger
        {
            public static KeyValuePair<string, long>[] Listed(ConcurrentDictionary<string, long> holdings) =>
                holdings.ToArray();
        }
        """;

    private const string ForeachOverATypeDerivedFromDictionary = """
        using System.Collections.Generic;

        namespace Scratch;

        public sealed class Holdings : Dictionary<string, long>;

        public static class Ledger
        {
            public static long Total(Holdings holdings)
            {
                long total = 0;
                foreach (var holding in holdings)
                {
                    total += holding.Value;
                }

                return total;
            }
        }
        """;

    private const string ForeachOverAnImmutableDictionary = """
        using System.Collections.Immutable;

        namespace Scratch;

        public static class Ledger
        {
            public static long Total(ImmutableDictionary<string, long> holdings)
            {
                long total = 0;
                foreach (var holding in holdings)
                {
                    total += holding.Value;
                }

                return total;
            }
        }
        """;

    private const string ForeachOverAFrozenSet = """
        using System.Collections.Frozen;

        namespace Scratch;

        public static class Ledger
        {
            public static long Total(FrozenSet<long> ids)
            {
                long total = 0;
                foreach (var id in ids)
                {
                    total += id;
                }

                return total;
            }
        }
        """;

    private const string AHashSetHandedOnAsASequence = """
        using System.Collections.Generic;

        namespace Scratch;

        public static class Ledger
        {
            public static IEnumerable<long> Ids(HashSet<long> ids) => ids;
        }
        """;

    private const string AHashSetKeptAsASequence = """
        using System.Collections.Generic;

        namespace Scratch;

        public static class Ledger
        {
            public static long Total(HashSet<long> ids)
            {
                IEnumerable<long> listed = ids;
                long total = 0;
                foreach (var id in listed)
                {
                    total += id;
                }

                return total;
            }
        }
        """;

    // The keys held in a variable of their own: the view's type is a KeyCollection, which is not in the list
    // of families itself but is nested in one.
    private const string ForeachOverTheKeysHeldInAVariable = """
        using System.Collections.Generic;

        namespace Scratch;

        public static class Ledger
        {
            public static long Total(Dictionary<long, long> holdings)
            {
                var goods = holdings.Keys;
                long total = 0;
                foreach (var good in goods)
                {
                    total += holdings[good];
                }

                return total;
            }
        }
        """;

    private const string LookupByKey = """
        using System.Collections.Generic;

        namespace Scratch;

        public static class Ledger
        {
            public static long Held(Dictionary<string, long> holdings, string good) =>
                holdings.ContainsKey(good) && holdings.Count > 0 && holdings.TryGetValue(good, out var held)
                    ? held + holdings[good]
                    : 0;
        }
        """;

    // The allowed way of producing the same result: the order comes from the stable IDs, and the dictionary
    // is only looked up (design section 4.3, "iterated in stable entity ID order").
    private const string ForeachOverStableIdsWithLookups = """
        using System.Collections.Generic;

        namespace Scratch;

        public static class Ledger
        {
            public static long Total(Dictionary<long, long> holdings, long[] goods)
            {
                long total = 0;
                foreach (var good in goods)
                {
                    total += holdings.TryGetValue(good, out var held) ? held : 0;
                }

                return total;
            }
        }
        """;

    private const string ForeachOverASortedDictionary = """
        using System.Collections.Generic;

        namespace Scratch;

        public static class Ledger
        {
            public static long Total(SortedDictionary<long, long> holdings)
            {
                long total = 0;
                foreach (var holding in holdings)
                {
                    total += holding.Value;
                }

                foreach (var good in holdings.Keys)
                {
                    total += good;
                }

                return total;
            }
        }
        """;

    private const string ForeachOverASortedSet = """
        using System.Collections.Generic;

        namespace Scratch;

        public static class Ledger
        {
            public static long Total(SortedSet<long> ids)
            {
                long total = 0;
                foreach (var id in ids)
                {
                    total += id;
                }

                return total;
            }
        }
        """;

    private const string ForeachOverAList = """
        using System.Collections.Generic;

        namespace Scratch;

        public static class Ledger
        {
            public static long Total(List<long> ids, long[] more)
            {
                long total = 0;
                foreach (var id in ids)
                {
                    total += id;
                }

                foreach (var id in more)
                {
                    total += id;
                }

                return total;
            }
        }
        """;

    private const string FillingAndEmptyingADictionary = """
        using System.Collections.Generic;

        namespace Scratch;

        public static class Ledger
        {
            public static int Fill(Dictionary<string, long> holdings, HashSet<long> ids)
            {
                holdings.Add("grain", 2);
                holdings["iron"] = 3;
                holdings.Remove("grain");
                ids.Add(7);
                ids.Remove(7);
                holdings.Clear();

                return holdings.Count + ids.Count;
            }
        }
        """;

    private static readonly (string Form, string Source)[] TheFormsThatAreReported =
    [
        ("foreach over a dictionary", ForeachOverADictionary),
        ("foreach over its keys", ForeachOverTheKeys),
        ("foreach over its keys held in a variable", ForeachOverTheKeysHeldInAVariable),
        ("foreach over its values", ForeachOverTheValues),
        ("LINQ over a dictionary", LinqOverADictionary),
        ("LINQ ordering a set", OrderingAHashSetByLinq),
        ("foreach over a set", ForeachOverAHashSet),
        ("foreach over a concurrent dictionary's keys", ForeachOverTheKeysOfAConcurrentDictionary),
        ("foreach over a dictionary held in var", ForeachOverADictionaryHeldInVar),
        ("foreach over a dictionary a method returned", ForeachOverADictionaryAMethodReturned),
        ("foreach over a dictionary interface", ForeachOverADictionaryInterface),
        ("a set handed to a constructor", AHashSetHandedToSomethingThatEnumeratesIt),
        ("a set spread into an array", AHashSetSpreadIntoAnArray),
        ("an enumerator taken by hand", ADictionarysEnumeratorTakenByHand),
        ("a concurrent dictionary copied to an array", AConcurrentDictionaryCopiedToAnArray),
        ("foreach over a type derived from a dictionary", ForeachOverATypeDerivedFromDictionary),
        ("foreach over an immutable dictionary", ForeachOverAnImmutableDictionary),
        ("foreach over a frozen set", ForeachOverAFrozenSet),
        ("a set returned as a sequence", AHashSetHandedOnAsASequence),
        ("a set kept as a sequence", AHashSetKeptAsASequence),
    ];

    private static readonly (string Form, string Source)[] TheFormsThatAreAllowed =
    [
        ("a lookup by key", LookupByKey),
        ("foreach over stable IDs with lookups", ForeachOverStableIdsWithLookups),
        ("foreach over a sorted dictionary", ForeachOverASortedDictionary),
        ("foreach over a sorted set", ForeachOverASortedSet),
        ("foreach over a list and an array", ForeachOverAList),
        ("filling and emptying a dictionary", FillingAndEmptyingADictionary),
    ];

    private static IEnumerable<TestCaseData> EveryReportedFormInBothTiers() => InBothTiers(TheFormsThatAreReported);

    private static IEnumerable<TestCaseData> EveryAllowedFormInBothTiers() => InBothTiers(TheFormsThatAreAllowed);

    private static IEnumerable<TestCaseData> EveryReportedFormWithNoTier() =>
        TheFormsThatAreReported.Select(form => Case(form, tier: null));

    private static IEnumerable<TestCaseData> InBothTiers((string Form, string Source)[] forms) =>
        forms.SelectMany(form => new[] { Case(form, "L"), Case(form, "A") });

    // The case's name in the gate's output: the form under test, which is more use there than three hundred
    // characters of C#.
    private static TestCaseData Case((string Form, string Source) form, string? tier) =>
        new TestCaseData(form.Source, tier).SetArgDisplayNames(form.Form, tier ?? "no tier");

    [TestCaseSource(nameof(EveryReportedFormInBothTiers))]
    public void Over_AnUnorderedCollectionEnumeratedInASimAssembly_IsReported(string source, string tier)
    {
        var reported = ReportedByRule.IdsOver(new UnorderedEnumerationAnalyzer(), source, tier);

        Assert.That(reported, Is.EqualTo(new[] { UnorderedEnumerationAnalyzer.Id }));
    }

    [TestCaseSource(nameof(EveryAllowedFormInBothTiers))]
    public void Over_AnOrderThatHoldsOnEveryMachine_IsNotReported(string source, string tier)
    {
        var reported = ReportedByRule.IdsOver(new UnorderedEnumerationAnalyzer(), source, tier);

        Assert.That(reported, Is.Empty);
    }

    [TestCaseSource(nameof(EveryReportedFormWithNoTier))]
    public void Over_TheSameFormInAProjectWithNoTier_IsNotReported(string source, string? tier)
    {
        var reported = ReportedByRule.IdsOver(new UnorderedEnumerationAnalyzer(), source, tier);

        Assert.That(reported, Is.Empty);
    }

    [Test]
    public void Over_ForeachOverADictionary_NamesTheCollectionAndWhatToIterateInstead()
    {
        var reported = ReportedByRule.Over(new UnorderedEnumerationAnalyzer(), ForeachOverADictionary, "L");

        Assert.That(
            reported.Single().GetMessage(),
            Is.EqualTo(
                "A Dictionary<string, long> is enumerated, which tier L simulation code must not do: the "
                + "order a hash table hands its items back in is unspecified and can differ between runs and "
                + "machines. Iterate an array, sorted keys or stable IDs."));
    }

    [Test]
    public void Over_ForeachOverTheKeysOfAConcurrentDictionary_NamesTheKeys()
    {
        var reported = ReportedByRule.Over(
            new UnorderedEnumerationAnalyzer(), ForeachOverTheKeysOfAConcurrentDictionary, "L");

        Assert.That(
            reported.Single().GetMessage(),
            Does.StartWith("The Keys collection of a ConcurrentDictionary<string, long> is enumerated"));
    }

    [Test]
    public void Over_ADictionaryHandedToLinq_NamesTheMethodThatEnumeratesIt()
    {
        var reported = ReportedByRule.Over(new UnorderedEnumerationAnalyzer(), LinqOverADictionary, "L");

        Assert.That(
            reported.Single().GetMessage(),
            Does.StartWith(
                "A Dictionary<string, long> is handed to 'Select' to be enumerated"));
    }

    [Test]
    public void Over_AHashSetSpreadIntoAnArray_SaysItIsSpread()
    {
        var reported = ReportedByRule.Over(new UnorderedEnumerationAnalyzer(), AHashSetSpreadIntoAnArray, "L");

        Assert.That(
            reported.Single().GetMessage(),
            Does.StartWith("A HashSet<long> is spread into a collection"));
    }

    [Test]
    public void Over_ADictionarysEnumeratorTakenByHand_SaysItsEnumeratorWasAskedFor()
    {
        var reported = ReportedByRule.Over(
            new UnorderedEnumerationAnalyzer(), ADictionarysEnumeratorTakenByHand, "L");

        Assert.That(
            reported.Single().GetMessage(),
            Does.StartWith("A Dictionary<string, long> is asked for its enumerator"));
    }

    [Test]
    public void Over_AHashSetHandedOnAsASequence_SaysSoByTheTypeItBecomes()
    {
        var reported = ReportedByRule.Over(
            new UnorderedEnumerationAnalyzer(), AHashSetHandedOnAsASequence, "L");

        Assert.That(
            reported.Single().GetMessage(),
            Does.StartWith("A HashSet<long> is handed on as IEnumerable<long> to be enumerated"));
    }

    [Test]
    public void Over_ForeachOverADictionary_PointsAtTheCollection()
    {
        var reported = ReportedByRule.Over(new UnorderedEnumerationAnalyzer(), ForeachOverADictionary, "L");

        var line = reported.Single().Location.GetLineSpan().StartLinePosition;

        Assert.Multiple(() =>
        {
            Assert.That(line.Line, Is.EqualTo(9));
            Assert.That(line.Character, Is.EqualTo(32));
        });
    }
}
