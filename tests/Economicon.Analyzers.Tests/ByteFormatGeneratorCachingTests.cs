// SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NUnit.Framework;

namespace Economicon.Analyzers.Tests;

/// <summary>
/// The byte format generator runs on every keystroke in an editor and in every build. What it hands the
/// compiler for a marked struct must compare equal from one run to the next unless that struct changed, so
/// an edit anywhere else costs no new file and no new parse of one.
/// </summary>
public class ByteFormatGeneratorCachingTests
{
    private const string TwoMarkedStructs = """
        using Economicon.Core;

        namespace Workshop;

        [ByteFormat]
        internal partial struct Order
        {
            public long Quantity;
            public Crate Crate;
        }

        [ByteFormat]
        internal readonly partial record struct Crate(EntityId Holder, long Weight);
        """;

    // A refused struct is an output too: its build error is kept, not made again.
    private const string AndARefusedStruct = """

        [ByteFormat]
        internal partial struct Label
        {
            public string Text;
        }
        """;

    [Test]
    public void Generate_AgainAfterAnotherFileIsAdded_LeavesEveryOutputCached()
    {
        var outputs = GeneratorRun.OutputsOfASecondRun(
            new ByteFormatGenerator(),
            TwoMarkedStructs + AndARefusedStruct,
            static first => first.AddSyntaxTrees(CSharpSyntaxTree.ParseText("internal struct Elsewhere { public long Count; }")));

        Assert.That(outputs, Has.Exactly(4).Items);
        Assert.That(outputs, Is.All.EqualTo(IncrementalStepRunReason.Cached));
    }

    // The same file edited is a new syntax tree, so anything of the old tree held in what the generator hands
    // on (a node, a symbol, a location) would compare unequal here and be made again.
    [Test]
    public void Generate_AgainAfterAnEditBelowTheMarkedStructsInTheirFile_LeavesEveryOutputCached()
    {
        var outputs = GeneratorRun.OutputsOfASecondRun(
            new ByteFormatGenerator(),
            TwoMarkedStructs + AndARefusedStruct,
            static first => WithItsSource(
                first, TwoMarkedStructs + AndARefusedStruct + "\ninternal struct Elsewhere { public long Count; }"));

        Assert.That(outputs, Has.Exactly(4).Items);
        Assert.That(outputs, Is.All.EqualTo(IncrementalStepRunReason.Cached));
    }

    [Test]
    public void Generate_AgainAfterACommentIsAddedAboveTheMarkedStructs_LeavesEveryFileCached()
    {
        var outputs = GeneratorRun.OutputsOfASecondRun(
            new ByteFormatGenerator(),
            TwoMarkedStructs,
            static first => WithItsSource(first, "// A comment, which moves every line below it.\n" + TwoMarkedStructs));

        Assert.That(outputs, Has.Exactly(2).Items);
        Assert.That(outputs, Is.All.EqualTo(IncrementalStepRunReason.Cached));
    }

    // The other side of the three tests above: a struct that did change is written again, and it alone, so
    // "cached" is not what this generator's outputs say whatever happens.
    [Test]
    public void Generate_AgainAfterAMemberIsAddedToOneStruct_WritesThatStructAgainAndNoOther()
    {
        var outputs = GeneratorRun.OutputsOfASecondRun(
            new ByteFormatGenerator(),
            TwoMarkedStructs,
            static first => WithItsSource(first, TwoMarkedStructs.Replace("long Weight", "long Weight, bool Sealed")));

        Assert.That(outputs, Is.EqualTo([IncrementalStepRunReason.Cached, IncrementalStepRunReason.Modified]));
    }

    private static Compilation WithItsSource(Compilation first, string source) =>
        first.ReplaceSyntaxTree(first.SyntaxTrees.Single(), CSharpSyntaxTree.ParseText(source));
}
