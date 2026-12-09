// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Analyzers.Tests;

/// <summary>
/// The byte format generator (design section 6): what it writes into a struct marked <c>[ByteFormat]</c>.
/// What the written code does when it runs is tested where it runs, in Economicon.Core.Tests.
/// </summary>
public class ByteFormatGeneratorTests
{
    // Every kind with a fixed size, and a marked struct inside a marked struct, the inner one a positional
    // record so that members held as properties are covered too.
    private const string EveryKindAndANestedStruct = """
        using Economicon.Core;

        namespace Workshop;

        [ByteFormat]
        internal partial struct Order
        {
            public byte Lane;
            public sbyte Shift;
            public short Floor;
            public ushort Bench;
            public int Batch;
            public uint Serial;
            public long Quantity;
            public ulong Stamp;
            public bool Rush;
            public Fixed64 Price;
            public EntityId Buyer;
            public Crate Crate;
        }

        [ByteFormat]
        internal readonly partial record struct Crate(EntityId Holder, long Weight);
        """;

    [Test]
    public void Generate_AMarkedStructOfEveryKindAndANestedStruct_WritesAFileAStructThatCompiles()
    {
        var run = Generated(EveryKindAndANestedStruct + UsesWriteAndRead("Order"));

        Assert.That(run.Reported, Is.Empty);
        Assert.That(run.Errors, Is.Empty);
        Assert.That(run.Written, Has.Exactly(2).Items);
    }

    // What the generator writes is committed, so a reader can see the code a marked struct gets without
    // running a build, and a change to it shows in review. The member order in it is the order of the bytes.
    [Test]
    public void Generate_AMarkedStructOfEveryKindAndANestedStruct_WritesTheCodeOfTheGoldenFiles()
    {
        var run = Generated(EveryKindAndANestedStruct);

        Golden.Verify(run.Written[0], "ByteFormatGenerator.Order");
        Golden.Verify(run.Written[1], "ByteFormatGenerator.Crate");
    }

    // The bytes must be the same on every machine, and a native build must be able to run the code: no
    // floating point, none of the framework's math or randomness, and nothing looked up at run time.
    [Test]
    public void Generate_AMarkedStructOfEveryKindAndANestedStruct_WritesNoFloatingPointMathRandomOrReflection()
    {
        var run = Generated(EveryKindAndANestedStruct);

        Assert.That(
            string.Concat(run.Written),
            Does.Not.Match(@"\b(float|double|decimal|Single|Double|Decimal|Math|Random|Reflection|typeof|GetType|Activator)\b"));
    }

    // Every determinism rule reads generated code too, so what the generator writes into a tier L assembly
    // must be clean under them or every project that marks a struct fails its own build.
    [Test]
    public void Generate_WhatItWritesInATierLAssembly_BreaksNoneOfTheSixDeterminismRules()
    {
        var run = Generated(EveryKindAndANestedStruct, tier: "L");

        Assert.That(run.Errors, Is.Empty);
        Assert.That(
            ReportedByRule.Over(EveryDeterminismRule.Instances, run.Grown).Select(found => found.ToString()),
            Is.Empty);
    }

    [Test]
    public void Generate_AMarkedStructInsidePartialTypesAndNoNamespace_WritesCodeThatCompiles()
    {
        const string Inside = """
            using Economicon.Core;

            internal static partial class Floor
            {
                internal partial class Bench
                {
                    [ByteFormat]
                    internal partial struct Order
                    {
                        public long Quantity;
                    }
                }
            }
            """;

        var run = Generated(Inside + UsesWriteAndRead("Floor.Bench.Order"));

        Assert.That(run.Reported, Is.Empty);
        Assert.That(run.Errors, Is.Empty);
    }

    // Members come in more shapes than a public field: private ones, properties the compiler holds a field
    // for, and names that are C# keywords. A static or a constant is not part of a value and is not written.
    [Test]
    public void Generate_PrivateFieldsPropertiesAndAKeywordName_WritesCodeThatCompiles()
    {
        const string Shapes = """
            using Economicon.Core;

            namespace Workshop;

            [ByteFormat]
            internal partial struct Order
            {
                internal const int Most = 12;
                internal static readonly Fixed64 Markup = Fixed64.One;
                private int _batch;
                public long @event;

                public long Quantity { get; set; }

                public Fixed64 Price { get; init; }

                internal readonly int Batch => _batch;
            }
            """;

        var run = Generated(Shapes + UsesWriteAndRead("Order"));

        Assert.That(run.Reported, Is.Empty);
        Assert.That(run.Errors, Is.Empty);
        Assert.That(run.Written[0], Does.Not.Contain("Most").And.Not.Contain("Markup"));
    }

    // Text has no fixed size, so the byte format of this struct is not something this generator writes; a
    // half-written format would be worse than none.
    [Test]
    public void Generate_AStructHoldingAMemberWithNoFixedSize_WritesNothing()
    {
        const string HoldsText = """
            using Economicon.Core;

            namespace Workshop;

            [ByteFormat]
            internal partial struct Order
            {
                public long Quantity;
                public string Note;
            }
            """;

        var run = Generated(HoldsText);

        Assert.That(run.Written, Is.Empty);
    }

    [Test]
    public void Generate_NoMarkedStruct_WritesNothing()
    {
        var run = Generated("internal struct Nothing;");

        Assert.That(run.Reported, Is.Empty);
        Assert.That(run.Written, Is.Empty);
    }

    // A caller of the two generated methods, so a test that says the grown source compiles also says the
    // methods are there under the names and signatures the attribute promises.
    private static string UsesWriteAndRead(string type) =>
        $$"""

        internal static class Caller
        {
            internal static {{type}} Copy(ByteWriter writer, in {{type}} value)
            {
                {{type}}.Write(writer, value);
                var reader = new ByteReader(writer.Written);
                return {{type}}.Read(ref reader);
            }
        }
        """;

    private static GeneratorRun Generated(string source, string? tier = null) =>
        GeneratorRun.Of(new ByteFormatGenerator(), source, tier);
}
