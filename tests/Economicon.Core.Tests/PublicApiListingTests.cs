// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

public class PublicApiListingTests
{
    private static readonly string[] OriginalMembers = [.. PublicApiListing.MembersOf(typeof(AccountFixtures.Original.Account))];

    [Test]
    public void MembersOf_AType_ListsPublicAndProtectedMembersOnlyInOrdinalOrder()
    {
        string[] visibleToOtherAssemblies =
        [
            "System.Int32 Balance { public get; }",
            "protected System.Void Close()",
            "protected internal System.Void Reopen()",
            "public Account()",
            "public System.Void Deposit(System.Int32 amount)",
        ];

        Assert.That(OriginalMembers, Is.EqualTo(visibleToOtherAssemblies));
    }

    [Test]
    public void MembersOf_ATypeWithAnAddedPublicMember_GainsItsLine()
    {
        var members = PublicApiListing.MembersOf(typeof(AccountFixtures.WithAddedMember.Account)).ToArray();

        Assert.That(members.Except(OriginalMembers, StringComparer.Ordinal), Is.EqualTo(["public System.Void Withdraw(System.Int32 amount)"]));
        Assert.That(OriginalMembers.Except(members, StringComparer.Ordinal), Is.Empty);
    }

    [Test]
    public void MembersOf_ATypeWithARemovedPublicMember_LosesItsLine()
    {
        var members = PublicApiListing.MembersOf(typeof(AccountFixtures.WithRemovedMember.Account)).ToArray();

        Assert.That(OriginalMembers.Except(members, StringComparer.Ordinal), Is.EqualTo(["public System.Void Deposit(System.Int32 amount)"]));
        Assert.That(members.Except(OriginalMembers, StringComparer.Ordinal), Is.Empty);
    }

    [Test]
    public void MembersOf_ATypeWithAChangedPublicMember_ReplacesItsLine()
    {
        var members = PublicApiListing.MembersOf(typeof(AccountFixtures.WithChangedMember.Account)).ToArray();

        Assert.That(OriginalMembers.Except(members, StringComparer.Ordinal), Is.EqualTo(["public System.Void Deposit(System.Int32 amount)"]));
        Assert.That(members.Except(OriginalMembers, StringComparer.Ordinal), Is.EqualTo(["public System.Void Deposit(System.Int64 amount)"]));
    }

    // Each case is one part of a signature a caller compiles against: leave it out of the listing and a change
    // to it goes unseen.
    [TestCase("public const System.String Currency = \"coin\"", TestName = "{m}(constant value)")]
    [TestCase("public static readonly System.TimeSpan Step", TestName = "{m}(static readonly field)")]
    [TestCase("public abstract event System.EventHandler? Changed", TestName = "{m}(event)")]
    [TestCase("System.Int32 Size { public abstract get; public abstract init; }", TestName = "{m}(init accessor)")]
    [TestCase("System.Int32 Item[System.Int32 index] { public abstract get; }", TestName = "{m}(indexer)")]
    [TestCase(
        "public static System.Void Split(in System.Int32 whole [System.Runtime.CompilerServices.IsReadOnlyAttribute()], ref System.Int32 rest, out System.Int32 count)",
        TestName = "{m}(in, ref and out, and a parameter attribute)")]
    [TestCase(
        "public abstract System.String? Find(System.String name, System.Int32 limit = 10)",
        TestName = "{m}(nullable annotation and default value)")]
    [TestCase("public static System.Void Lookup() [System.ObsoleteAttribute(\"Use Find\")]", TestName = "{m}(attribute)")]
    [TestCase(
        "public virtual TChoice Pick<TChoice (NotNullableValueTypeConstraint, DefaultConstructorConstraint) : System.ValueType>"
            + "(TChoice[] choices [System.ParamArrayAttribute()])",
        TestName = "{m}(generic constraint and params)")]
    [TestCase(
        "public static System.Collections.Generic.IEnumerable`1<System.Int32> Counts()",
        TestName = "{m}(an iterator, without the compiler's state machine attribute)")]
    [TestCase("public static readonly System.TimeSpan Tick [System.ObsoleteAttribute(\"Use Step\")]", TestName = "{m}(attribute on a field)")]
    [TestCase(
        "protected Signatures() [System.ComponentModel.EditorBrowsableAttribute((System.ComponentModel.EditorBrowsableState)1)]",
        TestName = "{m}(attribute on a constructor)")]
    [TestCase("System.Int32 Length { public get; } [System.ObsoleteAttribute(\"Use Size\")]", TestName = "{m}(attribute on a property)")]
    [TestCase("public event System.EventHandler? Altered [System.ObsoleteAttribute(\"Use Changed\")]", TestName = "{m}(attribute on an event)")]
    public void MembersOf_AType_ShowsEachPartOfASignature(string expectedLine)
    {
        var members = PublicApiListing.MembersOf(typeof(ApiFixtures.Signatures));

        Assert.That(members, Has.Member(expectedLine));
    }

    [Test]
    public void MembersOf_ATypeThatOverrides_MarksTheOverrides()
    {
        var members = PublicApiListing.MembersOf(typeof(ApiFixtures.Offer));

        Assert.That(members, Has.Member("public override System.String? Find(System.String name, System.Int32 limit = 10)"));
    }

    // The runtime calls an implicit implementation virtual and final; a caller cannot override it, and C#
    // writes no modifier.
    [Test]
    public void MembersOf_ATypeThatImplementsAnInterface_ListsTheImplementationWithNoDispatchModifier()
    {
        var members = PublicApiListing.MembersOf(typeof(ApiFixtures.Price));

        Assert.That(members, Has.Member("System.Int32 Unit { public get; }"));
    }

    [Test]
    public void Of_Types_ListsOnlyTypesOtherAssembliesCanSee()
    {
        Type[] types =
        [
            typeof(ApiFixtures.Signatures),
            typeof(ApiFixtures.Signatures).GetNestedType("Inherited", System.Reflection.BindingFlags.NonPublic)!,
            typeof(ApiFixtures.Signatures.Hidden),
            typeof(ApiFixtures.HiddenNested),
            typeof(ApiFixtures.HiddenNested.PublicInsideHidden),
        ];

        var headers = PublicApiListing.Of(types).Split('\n').Where(line => line.Length > 0 && line[0] != ' ');

        string[] visibleToOtherAssemblies =
        [
            "public abstract class Economicon.Core.Tests.ApiFixtures+Signatures [System.Reflection.DefaultMemberAttribute(\"Item\")]",
            "protected class Economicon.Core.Tests.ApiFixtures+Signatures+Inherited",
        ];
        Assert.That(headers, Is.EqualTo(visibleToOtherAssemblies));
    }

    [TestCase(typeof(ApiFixtures), "public static class Economicon.Core.Tests.ApiFixtures")]
    [TestCase(typeof(ApiFixtures.Side), "public enum Economicon.Core.Tests.ApiFixtures+Side : System.Enum")]
    [TestCase(typeof(ApiFixtures.IPriced<>), "public interface Economicon.Core.Tests.ApiFixtures+IPriced`1<TUnit (Covariant)>")]
    [TestCase(
        typeof(ApiFixtures.Price),
        "public struct Economicon.Core.Tests.ApiFixtures+Price : System.ValueType, Economicon.Core.Tests.ApiFixtures+IPriced`1<System.Int32>"
            + " [System.Runtime.CompilerServices.IsReadOnlyAttribute()]")]
    [TestCase(
        typeof(ApiFixtures.Offer),
        "public sealed class Economicon.Core.Tests.ApiFixtures+Offer : Economicon.Core.Tests.ApiFixtures+Signatures"
            + " [System.Reflection.DefaultMemberAttribute(\"Item\")]")]
    public void Of_AType_StartsWithItsKindNameBaseAndInterfaces(Type type, string expectedHeader)
    {
        var header = PublicApiListing.Of([type]).Split('\n')[0];

        Assert.That(header, Is.EqualTo(expectedHeader));
    }

    [Test]
    public void Of_ATypeWithMembers_IndentsThemUnderItsHeader()
    {
        var listing = PublicApiListing.Of([typeof(ApiFixtures.Side)]);

        const string Expected =
            "public enum Economicon.Core.Tests.ApiFixtures+Side : System.Enum\n"
            + "    public System.Int32 value__\n"
            + "    public const Economicon.Core.Tests.ApiFixtures+Side Buy = 0\n"
            + "    public const Economicon.Core.Tests.ApiFixtures+Side Sell = 1";
        Assert.That(listing, Is.EqualTo(Expected));
    }

    [Test]
    public void Of_TypesInAnyOrder_ListsThemByNameWithABlankLineBetween()
    {
        Type[] types = [typeof(ApiFixtures.Side), typeof(ApiFixtures.Price), typeof(ApiFixtures)];

        var listing = PublicApiListing.Of(types);

        Assert.That(PublicApiListing.Of(types.Reverse()), Is.EqualTo(listing));
        Assert.That(listing, Does.StartWith("public static class Economicon.Core.Tests.ApiFixtures\n\npublic struct Economicon.Core.Tests.ApiFixtures+Price"));
    }
}
