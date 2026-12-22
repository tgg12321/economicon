// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Analyzers.Tests;

/// <summary>
/// The view model generator: what it writes into a class marked <c>[ViewModel]</c>. What the written code
/// does when it runs is tested where it runs, in Economicon.UI.Tests.
/// </summary>
public class ViewModelGeneratorTests
{
    private const string AWholeNumberAndACommand = """
        using Economicon.UI;

        namespace Workshop;

        [ViewModel]
        internal sealed partial class WarmthView
        {
            [Bound]
            public long Warmth { get; set; }

            [Bound]
            public void Cool() => Warmth--;
        }
        """;

    [Test]
    public void Generate_AViewModelOfAWholeNumberAndACommand_WritesAFileThatCompiles()
    {
        var run = Generated(AWholeNumberAndACommand + UsesTheLookup("WarmthView"));

        Assert.That(run.Reported, Is.Empty);
        Assert.That(run.Errors, Is.Empty);
        Assert.That(run.Written, Has.Exactly(1).Items);
    }

    // What the generator writes is committed, so a reader can see the code a view model gets without running
    // a build, and a change to it shows in review. The shape in it is the decision T1 measured: a switch over
    // the names, resolved once, and a switch over the index, read every frame.
    [Test]
    public void Generate_AViewModelOfAWholeNumberAndACommand_WritesTheCodeOfTheGoldenFile()
    {
        var run = Generated(AWholeNumberAndACommand);

        Golden.Verify(run.Written[0], "ViewModelGenerator.WarmthView");
    }

    // Nothing looked up at run time and nothing a native build cannot see: no reflection, no dictionary, and
    // no floating point, so the lookup costs a jump table and the published build keeps it.
    [Test]
    public void Generate_AViewModelOfAWholeNumberAndACommand_WritesNoReflectionDictionaryOrFloatingPoint()
    {
        var run = Generated(AWholeNumberAndACommand);

        Assert.That(
            string.Concat(run.Written),
            Does.Not.Match(@"\b(float|double|decimal|Single|Double|Decimal|Math|Random|Reflection|typeof|GetType|Activator|Dictionary|FrozenDictionary)\b"));
    }

    // Every determinism rule reads generated code too, so what the generator writes into a tier L assembly
    // must be clean under them. A view model lives on the frame thread, but a mod may hold one in an
    // assembly that also carries simulation code.
    [Test]
    public void Generate_WhatItWritesInATierLAssembly_BreaksNoneOfTheSixDeterminismRules()
    {
        var run = Generated(AWholeNumberAndACommand, tier: "L");

        Assert.That(run.Errors, Is.Empty);
        Assert.That(
            ReportedByRule.Over(EveryDeterminismRule.Instances, run.Grown).Select(found => found.ToString()),
            Is.Empty);
    }

    [Test]
    public void Generate_AViewModelInsidePartialTypesAndNoNamespace_WritesCodeThatCompiles()
    {
        const string Inside = """
            using Economicon.UI;

            internal static partial class Screens
            {
                internal partial class Warmth
                {
                    [ViewModel]
                    internal partial class View
                    {
                        [Bound]
                        public long Degrees { get; set; }
                    }
                }
            }
            """;

        var run = Generated(Inside + UsesTheLookup("Screens.Warmth.View"));

        Assert.That(run.Reported, Is.Empty);
        Assert.That(run.Errors, Is.Empty);
    }

    [Test]
    public void Generate_AViewModelThatIsNotPartial_RefusesItAndWritesNothing()
    {
        const string NotPartial = """
            using Economicon.UI;

            [ViewModel]
            internal sealed class WarmthView
            {
                [Bound]
                public long Warmth { get; set; }
            }
            """;

        var run = Generated(NotPartial);

        Assert.That(run.Reported, Is.EqualTo(["ECON0130"]));
        Assert.That(run.Messages, Does.Contain("WarmthView").And.Contain("not partial"));
        Assert.That(run.Written, Is.Empty);
    }

    [Test]
    public void Generate_NoViewModel_WritesNothing()
    {
        var run = Generated("internal sealed class Nothing;");

        Assert.That(run.Reported, Is.Empty);
        Assert.That(run.Written, Is.Empty);
    }

    // A caller of the four generated members, so a test that says the grown source compiles also says they
    // are there under the names and signatures the attribute promises.
    private static string UsesTheLookup(string type) =>
        $$"""

        internal static class Caller
        {
            internal static long Read({{type}} view, string property, string command)
            {
                {{type}}.TryCommandNamed(command, out var raised);
                return {{type}}.TryPropertyNamed(property, out var found)
                    && {{type}}.KindOf(found) == Economicon.UI.ColumnKind.Whole
                    ? view.Whole(found) + raised
                    : 0;
            }
        }
        """;

    private static GeneratorRun Generated(string source, string? tier = null) =>
        GeneratorRun.Of(new ViewModelGenerator(), source, tier);
}
