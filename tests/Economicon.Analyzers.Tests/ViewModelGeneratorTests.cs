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
    [Test]
    public void Generate_AViewModelOfEveryKind_WritesAFileThatCompiles()
    {
        var run = Generated(ViewModelSources.OfEveryKind + UsesTheLookup("WarmthView"));

        Assert.That(run.Reported, Is.Empty);
        Assert.That(run.Errors, Is.Empty);
        Assert.That(run.Written, Has.Exactly(1).Items);
    }

    // What the generator writes is committed, so a reader can see the code a view model gets without running
    // a build, and a change to it shows in review. The shape in it is the decision T1 measured: a switch over
    // the names, resolved once, and a switch over the index, read every frame.
    [Test]
    public void Generate_AViewModelOfEveryKind_WritesTheCodeOfTheGoldenFile()
    {
        var run = Generated(ViewModelSources.OfEveryKind);

        Golden.Verify(run.Written[0], "ViewModelGenerator.WarmthView");
    }

    // Nothing looked up at run time and nothing a native build cannot see: no reflection, no dictionary, and
    // no floating point, so the lookup costs a jump table and the published build keeps it.
    [Test]
    public void Generate_AViewModelOfEveryKind_WritesNoReflectionDictionaryOrFloatingPoint()
    {
        var run = Generated(ViewModelSources.OfEveryKind);

        Assert.That(
            string.Concat(run.Written),
            Does.Not.Match(@"\b(float|double|decimal|Single|Double|Decimal|Math|Random|Reflection|typeof|GetType|Activator|Dictionary|FrozenDictionary)\b"));
    }

    // Every determinism rule reads generated code too, so nothing the generator writes may break one. The
    // generator itself refuses a view model in a simulation assembly (ViewModelRefusalTests), so what it
    // wrote is stamped with the tier afterwards and the rules are held over that: the rules are what guards
    // the written code, whatever assembly a later change lets a view model live in.
    [Test]
    public void Generate_WhatItWritesReadAsTierLCode_BreaksNoneOfTheSixDeterminismRules()
    {
        var run = Generated(ViewModelSources.OfEveryKind);

        Assert.That(run.Errors, Is.Empty);
        Assert.That(
            ReportedByRule
                .Over(EveryDeterminismRule.Instances, StampedCompilation.AsTier(run.Grown, "L"))
                .Select(found => found.ToString()),
            Is.Empty);
    }

    // A screen binds a widget through Economicon.UI, which knows nothing of this class: what every view model
    // has - its name, its property names and its versions - reaches a binder through the interface, and the
    // readers of each kind stay generated only for the kinds this view model holds.
    [Test]
    public void Generate_AViewModelOfEveryKind_WritesABoundViewWithItsOwnNameAndItsPropertyNames()
    {
        var run = Generated(ViewModelSources.OfEveryKind);

        Assert.That(run.Errors, Is.Empty);
        Assert.Multiple(() =>
        {
            Assert.That(run.Written[0], Does.Contain("partial class WarmthView : global::Economicon.UI.IBoundView"));
            Assert.That(run.Written[0], Does.Contain("BoundViewName => \"WarmthView\""));
            Assert.That(
                run.Written[0],
                Does.Contain("BoundPropertyNames => \"Place, Warmth, average, Freezing, Readings\""));
        });
    }

    // A click on a bound button gives a command by index, so a view model that has commands gets one method
    // that gives any of them. A view model with none gets no such method, which is how binding a button to a
    // view model that could give nothing is a build error rather than a throw while the game runs.
    [Test]
    public void Generate_AViewModelWithCommands_WritesTheirNamesAndOneMethodThatGivesThemByIndex()
    {
        var run = Generated(ViewModelSources.OfEveryKind);

        Assert.That(run.Errors, Is.Empty);
        Assert.Multiple(() =>
        {
            Assert.That(run.Written[0], Does.Contain("BoundCommandNames => \"Cool, warm\""));
            Assert.That(run.Written[0], Does.Contain("public void Give(int command)"));
            Assert.That(run.Written[0], Does.Contain("Cool();"), "the command's own member, not its bound name");
            Assert.That(run.Written[0], Does.Contain("Warm();"));
        });
    }

    [Test]
    public void Generate_AViewModelWithNoCommand_WritesNoMethodThatGivesOne()
    {
        const string NoCommand = """
            using Economicon.UI;

            [ViewModel]
            internal sealed partial class WarmthView
            {
                [Bound]
                public partial long Warmth { get; set; }
            }
            """;

        var run = Generated(NoCommand);

        Assert.That(run.Errors, Is.Empty);
        Assert.Multiple(() =>
        {
            Assert.That(run.Written[0], Does.Contain("BoundCommandNames => \"\""));
            Assert.That(run.Written[0], Does.Not.Contain("Give(int command)"));
        });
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
                        public partial long Degrees { get; set; }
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
        Assert.That(run.Messages, Does.Contain("WarmthView").And.Contain("not partial").And.Contain("(4,23)"));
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
                    && {{type}}.KindOf(found) == Economicon.UI.BoundKind.Whole
                    ? view.Whole(found) + raised
                    : 0;
            }
        }
        """;

    private static GeneratorRun Generated(string source, string? tier = null) =>
        GeneratorRun.Of(new ViewModelGenerator(), source, tier);
}
