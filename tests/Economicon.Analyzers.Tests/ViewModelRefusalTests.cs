// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Analyzers.Tests;

/// <summary>
/// What the view model generator refuses rather than leaving a bound member out of the lookup, where a screen
/// would bind to a name the build never wrote and fail while the game runs: a declaration the build cannot
/// write into (ECON0130), a bound property's declaration it cannot write (ECON0131), a bound property of a
/// type it has no kind for (ECON0132), a row field no column can show (ECON0133), one name bound twice
/// (ECON0134), a view model in an assembly that holds simulation code (ECON0135), a bound method a click
/// could not give (ECON0136), a row the lookup can read no column of (ECON0137) and a row field it cannot
/// reach (ECON0138). Each is a build error on the offending member's own line, naming the type and the
/// member it is about.
/// </summary>
public class ViewModelRefusalTests
{
    [Test]
    public void Generate_ABoundPropertyThatIsNotPartial_NamesTheViewModelAndThePropertyWhereItIsDeclared()
    {
        var run = Generated(Binding("public string Place { get; set; }"));

        Assert.That(run.Reported.Single(), Is.EqualTo("ECON0131"));
        Assert.That(run.Messages, Does.Contain("'WarmthView'").And.Contain("'Place'").And.Contain("not partial"));
        Assert.That(run.Messages, Does.Contain("(18,19)"));
        Assert.That(run.Written, Is.Empty);
    }

    // A value a screen reads has to be one presentation can fill, and the field the build writes under a
    // get-only property would be one nothing ever assigns.
    [Test]
    public void Generate_ABoundValuePropertyWithNoSetter_IsRefusedNamingTheProperty()
    {
        var run = Generated(Binding("public partial string Place { get; }"));

        Assert.That(run.Reported.Single(), Is.EqualTo("ECON0131"));
        Assert.That(run.Messages, Does.Contain("'Place'").And.Contain("no setter"));
    }

    // The other way round: the build makes the rows and holds them, so a setter would write over them.
    [Test]
    public void Generate_ABoundListPropertyWithASetter_IsRefusedNamingTheProperty()
    {
        var run = Generated(Binding("public partial RowsOf<Reading> Readings { get; set; }"));

        Assert.That(run.Reported.Single(), Is.EqualTo("ECON0131"));
        Assert.That(run.Messages, Does.Contain("'Readings'").And.Contain("list"));
    }

    [Test]
    public void Generate_ABoundPropertyWhoseValueIsAlreadyWrittenByHand_IsRefusedNamingTheProperty()
    {
        const string BothParts = """
            using Economicon.UI;

            namespace Workshop;

            [ViewModel]
            internal sealed partial class WarmthView
            {
                [Bound]
                public partial long Warmth { get; set; }
            }

            internal sealed partial class WarmthView
            {
                public partial long Warmth { get => 7; set { } }
            }
            """;

        var run = Generated(BothParts);

        Assert.That(run.Reported.Single(), Is.EqualTo("ECON0131"));
        Assert.That(run.Messages, Does.Contain("'Warmth'").And.Contain("already"));
    }

    [Test]
    public void Generate_ABoundPropertyOfATypeWithNoKind_NamesTheViewModelThePropertyAndItsType()
    {
        var run = Generated(Binding("public partial double Rate { get; set; }"));

        Assert.That(run.Reported.Single(), Is.EqualTo("ECON0132"));
        Assert.That(run.Messages, Does.Contain("'WarmthView'").And.Contain("'Rate'").And.Contain("'double'"));
        Assert.That(run.Messages, Does.Contain("(18,27)"));
        Assert.That(run.Written, Is.Empty);
    }

    [TestCase("public partial int Count { get; set; }", "int", TestName = "Generate_ABoundIntProperty_IsRefused")]
    [TestCase("public partial long? Limit { get; set; }", "long?", TestName = "Generate_ABoundNullableProperty_IsRefused")]
    [TestCase("public partial long[] Lots { get; set; }", "long[]", TestName = "Generate_ABoundArrayProperty_IsRefused")]
    [TestCase("public partial Reading Last { get; set; }", "Workshop.Reading", TestName = "Generate_ABoundStructProperty_IsRefused")]
    [TestCase("public partial EntityId Of { get; set; }", "Economicon.Core.EntityId", TestName = "Generate_ABoundEntityIdProperty_IsRefused")]
    [TestCase("public partial System.DayOfWeek Day { get; set; }", "System.DayOfWeek", TestName = "Generate_ABoundEnumProperty_IsRefused")]
    [TestCase("public partial RowSource Rows { get; }", "Economicon.UI.RowSource", TestName = "Generate_ABoundRowSourceProperty_IsRefused")]
    public void Generate_ABoundPropertyOfATypeTheLookupHasNoKindFor_IsRefusedNamingItsType(
        string member, string type)
    {
        var run = Generated(Binding(member));

        Assert.That(run.Reported.Single(), Is.EqualTo("ECON0132"));
        Assert.That(run.Messages, Does.Contain($"'{type}'"));
    }

    // A row's fields are its columns, so a field no column can show is a column that quietly disappears from
    // the table a screen binds to.
    [Test]
    public void Generate_ARowFieldNoColumnCanShow_NamesTheRowTheFieldAndItsTypeWhereItIsDeclared()
    {
        var run = Generated(Rows("public int Count;"));

        Assert.That(run.Reported.Single(), Is.EqualTo("ECON0133"));
        Assert.That(run.Messages, Does.Contain("'Reading'").And.Contain("'Count'").And.Contain("'int'"));
        Assert.That(run.Messages, Does.Contain("long").And.Contain("Fixed64").And.Contain("CellWords"));
        Assert.That(run.Messages, Does.Contain("(9,16)"));
        Assert.That(run.Written, Is.Empty);
    }

    [TestCase("public bool Warm;", "bool", TestName = "Generate_ABoolRowField_IsRefused")]
    [TestCase("public double Rate;", "double", TestName = "Generate_AFloatingPointRowField_IsRefused")]
    [TestCase("public EntityId Of;", "Economicon.Core.EntityId", TestName = "Generate_AnEntityIdRowField_IsRefused")]
    public void Generate_ARowFieldOfATypeNoColumnCanShow_IsRefusedNamingItsType(string field, string type)
    {
        var run = Generated(Rows(field));

        Assert.That(run.Reported.Single(), Is.EqualTo("ECON0133"));
        Assert.That(run.Messages, Does.Contain($"'{type}'"));
    }

    [TestCase("public long Entity; public Fixed64 Degrees;", TestName = "Generate_RowFieldsOfBothColumnKinds_AreWritten")]
    [TestCase("public CellWords Name; public long Entity;", TestName = "Generate_ARowFieldOfCellWords_IsWritten")]
    [TestCase("public long Entity; private const long Most = 12;", TestName = "Generate_ARowConstant_IsLeftOutAndTheRestWritten")]
    [TestCase("public long Entity; public static long Seen;", TestName = "Generate_AStaticRowField_IsLeftOutAndTheRestWritten")]
    public void Generate_ARowWhoseFieldsAreAllColumns_IsWritten(string fields)
    {
        var run = Generated(Rows(fields, alsoHolding: ""));

        Assert.That(run.Reported, Is.Empty);
        Assert.That(run.Written, Has.Exactly(1).Items);
    }

    // A row's columns are its fields, so a row that declares them as properties is a list of no columns at
    // all: the table binds, lays out no cell, reports no row as changed, and nothing says why.
    [Test]
    public void Generate_ARowWhoseColumnsAreProperties_NamesTheViewModelTheListAndTheRowWhereTheListIsDeclared()
    {
        var run = Generated(Rows("public long Degrees { get; set; }", alsoHolding: ""));

        Assert.That(run.Reported.Single(), Is.EqualTo("ECON0137"));
        Assert.That(
            run.Messages,
            Does.Contain("'WarmthView'").And.Contain("'Readings'").And.Contain("'Reading'").And.Contain("field"));
        Assert.That(run.Messages, Does.Contain("(16,"), "the line the list property is declared on");
        Assert.That(run.Written, Is.Empty);
    }

    // The other rows the lookup can read no column of. Refusing them is what makes the generated comparison's
    // arm for a row with no column unreachable, so no generated table can report no row as changed.
    [TestCase("", TestName = "Generate_ARowWithNoMemberAtAll_IsRefused")]
    [TestCase("private const long Most = 12;", TestName = "Generate_ARowOfNothingButAConstant_IsRefused")]
    [TestCase("public static long Seen;", TestName = "Generate_ARowOfNothingButAStaticField_IsRefused")]
    public void Generate_ARowTheLookupCanReadNoColumnOf_IsRefusedWhereTheListIsDeclared(string fields)
    {
        var run = Generated(Rows(fields, alsoHolding: ""));

        Assert.That(run.Reported.Single(), Is.EqualTo("ECON0137"));
        Assert.That(run.Messages, Does.Contain("'Readings'").And.Contain("'Reading'"));
        Assert.That(run.Written, Is.Empty);
    }

    // A column the generated class cannot reach would be read inside generated source, where the compiler's
    // own CS0122 points at a line the author never wrote.
    [TestCase("public long Entity;", TestName = "Generate_APrivateRowFieldBesideAColumn_IsRefused")]
    [TestCase("", TestName = "Generate_APrivateRowFieldAsTheRowsOnlyField_IsRefused")]
    public void Generate_ARowFieldTheLookupCannotRead_NamesTheRowTheFieldAndTheViewModel(string alsoHolding)
    {
        var run = Generated(Rows("private long Degrees;", alsoHolding));

        Assert.That(run.Reported.Single(), Is.EqualTo("ECON0138"));
        Assert.That(run.Messages, Does.Contain("'Reading'").And.Contain("'Degrees'").And.Contain("'WarmthView'"));
        Assert.That(run.Messages, Does.Contain("(9,18)"));
        Assert.That(run.Written, Is.Empty);
        Assert.That(run.Errors, Has.None.Contains("CS0122"));
    }

    [Test]
    public void Generate_OnePropertyNameBoundTwice_NamesTheViewModelTheNameAndTheSecondProperty()
    {
        const string Twice = """
            using Economicon.UI;

            namespace Workshop;

            [ViewModel]
            internal sealed partial class WarmthView
            {
                [Bound]
                public partial long Warmth { get; set; }

                [Bound("Warmth")]
                public partial string Place { get; set; }
            }
            """;

        var run = Generated(Twice);

        Assert.That(run.Reported.Single(), Is.EqualTo("ECON0134"));
        Assert.That(run.Messages, Does.Contain("'WarmthView'").And.Contain("'Warmth'").And.Contain("'Place'"));
        Assert.That(run.Messages, Does.Contain("(12,27)"));
        Assert.That(run.Written, Is.Empty);
    }

    [Test]
    public void Generate_OneCommandNameBoundTwice_NamesTheViewModelTheNameAndTheSecondCommand()
    {
        const string Twice = """
            using Economicon.UI;

            namespace Workshop;

            [ViewModel]
            internal sealed partial class WarmthView
            {
                [Bound]
                public void Cool() { }

                [Bound("Cool")]
                public void Chill() { }
            }
            """;

        var run = Generated(Twice);

        Assert.That(run.Reported.Single(), Is.EqualTo("ECON0134"));
        Assert.That(run.Messages, Does.Contain("'Cool'").And.Contain("'Chill'"));
    }

    // A property and a command are looked up apart, so the same name on one of each binds to the right member
    // and is not a clash.
    [Test]
    public void Generate_APropertyAndACommandOfOneName_IsWritten()
    {
        const string Both = """
            using Economicon.UI;

            namespace Workshop;

            [ViewModel]
            internal sealed partial class WarmthView
            {
                [Bound("warmth")]
                public partial long Degrees { get; set; }

                [Bound("warmth")]
                public void Cool() { }
            }
            """;

        var run = Generated(Both);

        Assert.That(run.Reported, Is.Empty);
        Assert.That(run.Errors, Is.Empty);
    }

    // A view model is read on the frame thread from what the simulation published, and is never saved or
    // hashed, so it has no business in an assembly whose results have to match on every machine.
    [TestCase("L", TestName = "Generate_AViewModelInALockstepAssembly_IsRefused")]
    [TestCase("A", TestName = "Generate_AViewModelInAnAuthorityAssembly_IsRefused")]
    public void Generate_AViewModelInASimulationAssembly_NamesTheViewModelWhereItIsDeclared(string tier)
    {
        var run = Generated(ViewModelSources.OfEveryKind, tier);

        Assert.That(run.Reported.Single(), Is.EqualTo("ECON0135"));
        Assert.That(run.Messages, Does.Contain("'WarmthView'").And.Contain("simulation"));
        Assert.That(run.Messages, Does.Contain("(13,31)"));
        Assert.That(run.Written, Is.Empty);
    }

    [Test]
    public void Generate_EveryBadMemberOfOneViewModel_IsReportedRatherThanOnlyTheFirst()
    {
        const string Several = """
            using Economicon.UI;

            namespace Workshop;

            [ViewModel]
            internal sealed partial class WarmthView
            {
                [Bound]
                public partial long Warmth { get; set; }

                [Bound]
                public string Place { get; set; }

                [Bound]
                public partial double Rate { get; set; }
            }
            """;

        var run = Generated(Several);

        Assert.That(run.Reported, Is.EqualTo(["ECON0131", "ECON0132"]));
    }

    // A click gives a command by index and hands it nothing, so a method of any other shape is refused where
    // the author wrote it rather than inside the generated call of it.
    [TestCase("public void Warm(long by) { }", "arguments")]
    [TestCase("public long Warm() => 0;", "answers a value")]
    [TestCase("public static void Warm() { }", "static")]
    [TestCase("public void Warm<T>() { }", "generic")]
    public void Generate_ABoundMethodAClickCouldNotGive_NamesTheViewModelTheCommandAndWhy(
        string member, string because)
    {
        var run = Generated(Binding(member));

        Assert.That(run.Reported.Single(), Is.EqualTo("ECON0136"));
        Assert.That(run.Messages, Does.Contain("'WarmthView'").And.Contain("'Warm'").And.Contain(because));
        Assert.That(run.Messages, Does.Contain("(18,"), "the line the method is declared on");
        Assert.That(run.Written, Is.Empty);
    }

    // A view model with one good property, a row struct for a list property to be of, and the member under
    // test on line 18 of the source.
    private static string Binding(string member) =>
        $$"""
        using Economicon.Core;
        using Economicon.UI;

        namespace Workshop;

        internal struct Reading
        {
            public long Entity;
        }

        [ViewModel]
        internal sealed partial class WarmthView
        {
            [Bound]
            public partial long Warmth { get; set; }

            [Bound]
            {{member}}
        }
        """;

    // A view model whose one bound property is a list of rows, with the fields under test on line 9.
    private static string Rows(string fields, string alsoHolding = "public long Entity;") =>
        $$"""
        using Economicon.Core;
        using Economicon.UI;

        namespace Workshop;

        internal struct Reading
        {
            {{alsoHolding}}
            {{fields}}
        }

        [ViewModel]
        internal sealed partial class WarmthView
        {
            [Bound]
            public partial RowsOf<Reading> Readings { get; }
        }
        """;

    private static GeneratorRun Generated(string source, string? tier = null) =>
        GeneratorRun.Of(new ViewModelGenerator(), source, tier);
}
