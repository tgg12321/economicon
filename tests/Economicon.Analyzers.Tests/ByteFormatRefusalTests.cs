// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Analyzers.Tests;

/// <summary>
/// What the byte format generator refuses rather than writing a format that loses part of a value or that
/// does not compile: a member of a type with no fixed size (ECON0120), a member the generated reader cannot
/// set (ECON0121), and a declaration the build cannot write into (ECON0122). Each is a build error that names
/// the struct, and the member and its type where there is one.
/// </summary>
public class ByteFormatRefusalTests
{
    [Test]
    public void Generate_AMemberOfATypeWithNoFixedSize_NamesTheStructTheMemberAndItsTypeWhereItIsDeclared()
    {
        var run = Generated(Holding("public string Note;"));

        Assert.That(run.Reported.Single(), Is.EqualTo("ECON0120"));
        Assert.That(run.Messages, Does.Contain("'Order'").And.Contain("'Note'").And.Contain("'string'"));
        Assert.That(run.Messages, Does.Contain("(9,19)"));
        Assert.That(run.Written, Is.Empty);
    }

    [TestCase("public NamespacedId Good;", "Economicon.Core.NamespacedId", TestName = "Generate_ANamespacedIdMember_IsRefused")]
    [TestCase("public long[] Lots;", "long[]", TestName = "Generate_AnArrayMember_IsRefused")]
    [TestCase("public System.DayOfWeek Day;", "System.DayOfWeek", TestName = "Generate_AnEnumMember_IsRefused")]
    [TestCase("public long? Limit;", "long?", TestName = "Generate_ANullableMember_IsRefused")]
    [TestCase("public (long, long) Span;", "(long, long)", TestName = "Generate_ATupleMember_IsRefused")]
    [TestCase("public char Grade;", "char", TestName = "Generate_ACharMember_IsRefused")]
    [TestCase("public double Rate;", "double", TestName = "Generate_AFloatingPointMember_IsRefused")]
    [TestCase("public unsafe long* Next;", "long*", TestName = "Generate_APointerMember_IsRefused")]
    [TestCase("public unsafe fixed byte Payload[32];", "byte*", TestName = "Generate_AFixedBufferMember_IsRefused")]
    [TestCase("public Unmarked Crate;", "Workshop.Unmarked", TestName = "Generate_AStructMemberThatIsNotMarked_IsRefused")]
    [TestCase("public string Note { get; set; }", "string", TestName = "Generate_APropertyOfATypeWithNoFixedSize_IsRefused")]
    public void Generate_AMemberTheByteFormatHasNoKindFor_IsRefusedNamingItsType(string member, string type)
    {
        var run = Generated(Holding(member));

        Assert.That(run.Reported.Single(), Is.EqualTo("ECON0120"));
        Assert.That(run.Messages, Does.Contain($"'{type}'"));
    }

    [Test]
    public void Generate_EveryBadMemberOfOneStruct_IsReportedRatherThanOnlyTheFirst()
    {
        var run = Generated(Holding("public string Note; public long[] Lots; public readonly int Batch;"));

        Assert.That(run.Reported, Is.EqualTo(["ECON0120", "ECON0120", "ECON0121"]));
    }

    [Test]
    public void Generate_AReadonlyField_NamesTheStructTheMemberAndItsTypeWhereItIsDeclared()
    {
        var run = Generated(Holding("public readonly int Batch;"));

        Assert.That(run.Reported.Single(), Is.EqualTo("ECON0121"));
        Assert.That(run.Messages, Does.Contain("'Order'").And.Contain("'Batch'").And.Contain("'int'"));
        Assert.That(run.Messages, Does.Contain("(9,25)"));
        Assert.That(run.Written, Is.Empty);
    }

    [Test]
    public void Generate_APropertyWithNoSetter_IsRefusedNamingTheProperty()
    {
        var run = Generated(Holding("public Fixed64 Price { get; }"));

        Assert.That(run.Reported.Single(), Is.EqualTo("ECON0121"));
        Assert.That(run.Messages, Does.Contain("'Price'").And.Contain("'Economicon.Core.Fixed64'"));
    }

    // Every field of a readonly struct is readonly, whatever its own declaration says.
    [Test]
    public void Generate_AFieldOfAReadonlyStruct_IsRefused()
    {
        const string ReadonlyStruct = """
            using Economicon.Core;

            namespace Workshop;

            [ByteFormat]
            internal readonly partial struct Order
            {
                public readonly long Quantity;
            }
            """;

        var run = Generated(ReadonlyStruct);

        Assert.That(run.Reported.Single(), Is.EqualTo("ECON0121"));
    }

    [TestCase("public long Quantity { get; init; }", TestName = "Generate_AnInitOnlyProperty_IsWritten")]
    [TestCase("public long Quantity { get; private set; }", TestName = "Generate_APropertyWithAPrivateSetter_IsWritten")]
    [TestCase("private long _quantity;", TestName = "Generate_APrivateField_IsWritten")]
    [TestCase("public static readonly long Most = 12;", TestName = "Generate_AStaticReadonlyField_IsLeftOutAndTheRestWritten")]
    [TestCase("public ulong Twice => Stamp * 2;", TestName = "Generate_APropertyThatHoldsNothing_IsLeftOutAndTheRestWritten")]
    public void Generate_AMemberTheGeneratedReaderCanSet_IsWritten(string member)
    {
        var run = Generated(Holding(member));

        Assert.That(run.Reported, Is.Empty);
        Assert.That(run.Errors, Is.Empty);
    }

    [Test]
    public void Generate_AStructThatIsNotPartial_NamesTheStructAndSaysSoAtItsName()
    {
        const string NotPartial = """
            using Economicon.Core;

            namespace Workshop;

            [ByteFormat]
            internal struct Order
            {
                public long Quantity;
            }
            """;

        var run = Generated(NotPartial);

        Assert.That(run.Reported.Single(), Is.EqualTo("ECON0122"));
        Assert.That(run.Messages, Does.Contain("'Order'").And.Contain("it is not partial"));
        Assert.That(run.Messages, Does.Contain("(6,17)"));
        Assert.That(run.Written, Is.Empty);
    }

    [Test]
    public void Generate_AStructInsideATypeThatIsNotPartial_NamesThatType()
    {
        const string Inside = """
            using Economicon.Core;

            internal static partial class Floor
            {
                internal class Bench
                {
                    [ByteFormat]
                    internal partial struct Order
                    {
                        public long Quantity;
                    }
                }
            }
            """;

        var run = Generated(Inside);

        Assert.That(run.Reported.Single(), Is.EqualTo("ECON0122"));
        Assert.That(run.Messages, Does.Contain("'Order'").And.Contain("the type 'Bench' around it is not partial"));
    }

    [Test]
    public void Generate_AGenericStruct_IsRefused()
    {
        const string Generic = """
            using Economicon.Core;

            [ByteFormat]
            internal partial struct Order<TGood>
            {
                public long Quantity;
            }
            """;

        var run = Generated(Generic);

        Assert.That(run.Reported.Single(), Is.EqualTo("ECON0122"));
        Assert.That(run.Messages, Does.Contain("'Order'").And.Contain("it is generic"));
    }

    [Test]
    public void Generate_AStructInsideAGenericType_NamesThatType()
    {
        const string Inside = """
            using Economicon.Core;

            internal partial class Bench<TGood>
            {
                [ByteFormat]
                internal partial struct Order
                {
                    public long Quantity;
                }
            }
            """;

        var run = Generated(Inside);

        Assert.That(run.Reported.Single(), Is.EqualTo("ECON0122"));
        Assert.That(run.Messages, Does.Contain("the generic type 'Bench' holds it"));
    }

    [Test]
    public void Generate_ARefStruct_IsRefused()
    {
        const string RefStruct = """
            using Economicon.Core;

            [ByteFormat]
            internal ref partial struct Order
            {
                public long Quantity;
            }
            """;

        var run = Generated(RefStruct);

        Assert.That(run.Reported.Single(), Is.EqualTo("ECON0122"));
        Assert.That(run.Messages, Does.Contain("it is a ref struct"));
    }

    // The parts of a partial struct have no order between them (the compiler's CS0282), so members spread
    // over two parts have no order to be written in.
    [Test]
    public void Generate_MembersDeclaredInTwoParts_IsRefused()
    {
        const string TwoParts = """
            using Economicon.Core;

            [ByteFormat]
            internal partial struct Order
            {
                public long Quantity;
            }

            internal partial struct Order
            {
                public Fixed64 Price { get; set; }
            }
            """;

        var run = Generated(TwoParts);

        Assert.That(run.Reported.Single(), Is.EqualTo("ECON0122"));
        Assert.That(run.Messages, Does.Contain("'Order'").And.Contain("more than one of its parts"));
    }

    [Test]
    public void Generate_ASecondPartThatHoldsNoMember_IsWritten()
    {
        const string TwoParts = """
            using Economicon.Core;

            [ByteFormat]
            internal partial struct Order
            {
                public long Quantity;
                public Fixed64 Price { get; set; }
            }

            internal partial struct Order
            {
                internal const long Most = 12;

                internal readonly bool IsLarge => Quantity > Most;
            }
            """;

        var run = Generated(TwoParts);

        Assert.That(run.Reported, Is.Empty);
        Assert.That(run.Errors, Is.Empty);
        Assert.That(run.Written, Has.Exactly(1).Items);
    }

    // A parameter of a primary constructor that a member uses is state the struct holds without declaring a
    // member for it, so the bytes would not hold all of the value.
    [Test]
    public void Generate_AStructWithAPrimaryConstructorThatIsNotARecord_IsRefused()
    {
        const string Primary = """
            using Economicon.Core;

            [ByteFormat]
            internal partial struct Order(long quantity)
            {
                public long Batch;

                internal readonly long Quantity => quantity;
            }
            """;

        var run = Generated(Primary);

        Assert.That(run.Reported.Single(), Is.EqualTo("ECON0122"));
        Assert.That(run.Messages, Does.Contain("'Order'").And.Contain("primary constructor"));
    }

    // The attribute goes on structs only, so the compiler itself turns a marked class away, and nothing is
    // written for it.
    [Test]
    public void Generate_AMarkedClass_IsTheCompilersOwnError()
    {
        const string MarkedClass = """
            using Economicon.Core;

            [ByteFormat]
            internal partial class Order
            {
                public long Quantity;
            }
            """;

        var run = Generated(MarkedClass);

        Assert.That(run.Errors.Single(), Does.Contain("CS0592"));
        Assert.That(run.Written, Is.Empty);
    }

    // The struct's own member takes the name of a generated method: the compiler refuses the pair, naming the
    // struct and the name.
    [TestCase("public long Write;", TestName = "Generate_AMemberNamedWrite_IsTheCompilersOwnError")]
    [TestCase("public long Read { get; set; }", TestName = "Generate_AMemberNamedRead_IsTheCompilersOwnError")]
    public void Generate_AMemberNamedAsAGeneratedMethod_IsTheCompilersOwnError(string member)
    {
        var run = Generated(Holding(member));

        Assert.That(run.Errors, Has.Some.Contains("CS0102").And.Contains("'Order'"));
    }

    // A struct with one good member (so a refusal is about the member under test and nothing else), an
    // unmarked struct for a member to be of, and the member under test on line 9 of the source.
    private static string Holding(string member) =>
        $$"""
        using Economicon.Core;

        namespace Workshop;

        [ByteFormat]
        internal partial struct Order
        {
            public ulong Stamp;
            {{member}}
        }

        internal struct Unmarked
        {
            public long Weight;
        }
        """;

    private static GeneratorRun Generated(string source) =>
        GeneratorRun.Of(new ByteFormatGenerator(), source, tier: null);
}
