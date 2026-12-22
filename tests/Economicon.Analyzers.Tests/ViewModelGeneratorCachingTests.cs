// SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NUnit.Framework;

namespace Economicon.Analyzers.Tests;

/// <summary>
/// The view model generator runs on every keystroke in an editor and in every build. What it hands the
/// compiler for a marked class must compare equal from one run to the next unless that class changed, so an
/// edit anywhere else costs no new file and no new parse of one.
/// </summary>
public class ViewModelGeneratorCachingTests
{
    // The all-kinds view model the golden freezes, and a second one beside it, so a run that says
    // "cached" says it about every member the generator writes.
    private const string TwoViewModels = ViewModelSources.OfEveryKind + AndAStockView;

    private const string AndAStockView = """


        [ViewModel]
        internal sealed partial class StockView
        {
            [Bound]
            public partial long Crates { get; set; }
        }
        """;

    // A refused class is an output too: its build error is kept, not made again. One refusal is of the class's
    // own declaration and one of a bound member, because the generator reads where to report the two from
    // different places: a declaration from the syntax it was handed, a member from its symbol.
    private const string AndTwoRefusedViewModels = """

        [ViewModel]
        internal sealed class PriceView
        {
            [Bound]
            public long Price { get; set; }
        }

        [ViewModel]
        internal sealed partial class CrateView
        {
            [Bound]
            public partial double Mass { get; set; }
        }
        """;

    [Test]
    public void Generate_AgainAfterAnotherFileIsAdded_LeavesEveryOutputCached()
    {
        var outputs = GeneratorRun.OutputsOfASecondRun(
            new ViewModelGenerator(),
            TwoViewModels + AndTwoRefusedViewModels,
            static first => first.AddSyntaxTrees(CSharpSyntaxTree.ParseText("internal sealed class Elsewhere { public long Count; }")));

        Assert.That(outputs, Has.Exactly(6).Items);
        Assert.That(outputs, Is.All.EqualTo(IncrementalStepRunReason.Cached));
    }

    // The same file edited is a new syntax tree, so anything of the old tree held in what the generator hands
    // on (a node, a symbol, a location) would compare unequal here and be made again.
    [Test]
    public void Generate_AgainAfterAnEditBelowTheViewModelsInTheirFile_LeavesEveryOutputCached()
    {
        var outputs = GeneratorRun.OutputsOfASecondRun(
            new ViewModelGenerator(),
            TwoViewModels + AndTwoRefusedViewModels,
            static first => WithItsSource(
                first, TwoViewModels + AndTwoRefusedViewModels + "\ninternal sealed class Elsewhere { public long Count; }"));

        Assert.That(outputs, Has.Exactly(6).Items);
        Assert.That(outputs, Is.All.EqualTo(IncrementalStepRunReason.Cached));
    }

    [Test]
    public void Generate_AgainAfterACommentIsAddedAboveTheViewModels_LeavesEveryFileCached()
    {
        var outputs = GeneratorRun.OutputsOfASecondRun(
            new ViewModelGenerator(),
            TwoViewModels,
            static first => WithItsSource(first, "// A comment, which moves every line below it.\n" + TwoViewModels));

        Assert.That(outputs, Has.Exactly(2).Items);
        Assert.That(outputs, Is.All.EqualTo(IncrementalStepRunReason.Cached));
    }

    // The other side of the three tests above: a view model that did change is written again, and it alone,
    // so "cached" is not what this generator's outputs say whatever happens.
    [Test]
    public void Generate_AgainAfterABoundPropertyIsAddedToOneViewModel_WritesThatViewModelAgainAndNoOther()
    {
        var outputs = GeneratorRun.OutputsOfASecondRun(
            new ViewModelGenerator(),
            TwoViewModels,
            static first => WithItsSource(
                first, TwoViewModels.Replace("public partial long Crates { get; set; }", "public partial long Crates { get; set; }\n\n    [Bound]\n    public partial long Pallets { get; set; }")));

        Assert.That(outputs, Is.EqualTo([IncrementalStepRunReason.Cached, IncrementalStepRunReason.Modified]));
    }

    private static Compilation WithItsSource(Compilation first, string source) =>
        first.ReplaceSyntaxTree(first.SyntaxTrees.Single(), CSharpSyntaxTree.ParseText(source));
}
