// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using NUnit.Framework;

namespace Economicon.Core.Tests;

public class PublicApiListingTests
{
    private const string PricedPair = "Economicon.Core.Tests.ApiFixtures+IPriced`1<System.ValueTuple`2<System.Int32, System.Int32>>";
    private const string StockOfPairs = "Economicon.Core.Tests.ApiFixtures+Stockroom+Stock`1<System.ValueTuple`2<System.Int32, System.Int32>>";
    private const string Markings = "Economicon.Core.Tests.ApiFixtures+Markings+";
    private const string NamesOf = " [System.Runtime.CompilerServices.TupleElementNamesAttribute";
    private const string Pair = "System.Collections.Generic.KeyValuePair`2";
    private const string Interop = "System.Runtime.InteropServices.";
    private const string Compiler = "System.Runtime.CompilerServices.";
    private const string MaybeNullWhenNotFound = " [System.Diagnostics.CodeAnalysis.MaybeNullWhenAttribute((Boolean)False)]";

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
    [TestCase("public const System.String? Region = null", TestName = "{m}(nullable constant with no value)")]
    [TestCase(
        "public static System.Void Search() [System.ComponentModel.EditorBrowsableAttribute((System.ComponentModel.EditorBrowsableState)1)]"
            + " [System.ObsoleteAttribute(\"Use Find\")]",
        TestName = "{m}(two attributes, in ordinal order)")]
    [TestCase("public sealed override System.String ToString()", TestName = "{m}(sealed override)")]
    public void MembersOf_AType_ShowsEachPartOfASignature(string expectedLine)
    {
        var members = PublicApiListing.MembersOf(typeof(ApiFixtures.Signatures));

        Assert.That(members, Has.Member(expectedLine));
    }

    // Each case is one part of a type's name: nullable annotations at every depth, array rank, generic
    // arguments, pointers.
    [TestCase("System.Int32 Item[System.Int32 row, System.Int32 column] { public abstract get; }", TestName = "{m}(two index parameters)")]
    [TestCase("System.String? Note { public abstract get; }", TestName = "{m}(nullable property)")]
    [TestCase(
        "public abstract System.Int32[,]? Grid(System.String?[] names)",
        TestName = "{m}(array rank, nullable array and nullable element)")]
    [TestCase(
        "public abstract System.Collections.Generic.IReadOnlyDictionary`2<System.String, System.String?>? Index()",
        TestName = "{m}(two generic arguments, nullable generic type and nullable argument)")]
    [TestCase(
        "public abstract System.Boolean TryFind(System.Nullable`1<System.Int32> id, out System.String? name)",
        TestName = "{m}(nullable value type, and nullable by reference)")]
    [TestCase(
        "public abstract System.Nullable`1<System.Int32>* Skip(System.Nullable`1<System.Int32>* cursor)",
        TestName = "{m}(pointer to a generic type)")]
    [TestCase(
        "public abstract System.String? [System.Diagnostics.CodeAnalysis.NotNullIfNotNullAttribute(\"name\")] Trim(System.String? name)",
        TestName = "{m}(attribute on the return value)")]
    [TestCase(
        "public abstract event System.EventHandler`1<Economicon.Core.Tests.ApiFixtures+EntryEventArgs`1<System.String?>>? Posted",
        TestName = "{m}(event with a nullable type argument)")]
    public void MembersOf_AType_ShowsEachPartOfATypeName(string expectedLine)
    {
        var members = PublicApiListing.MembersOf(typeof(ApiFixtures.ILedger<,>));

        Assert.That(members, Has.Member(expectedLine));
    }

    // Each pair differs only in a constraint that neither the runtime's flags nor a signature shows: the type
    // parameter is used by no parameter or return type.
    [TestCase(
        "public abstract System.Void Struct<TUnit (NotNullableValueTypeConstraint, DefaultConstructorConstraint) : System.ValueType>()",
        TestName = "{m}(struct)")]
    [TestCase(
        "public abstract System.Void Unmanaged<TUnit (NotNullableValueTypeConstraint, DefaultConstructorConstraint) : System.ValueType"
            + " [System.Runtime.CompilerServices.IsUnmanagedAttribute()]>()",
        TestName = "{m}(unmanaged)")]
    [TestCase("public abstract System.Void Unconstrained<TUnit>()", TestName = "{m}(no constraint)")]
    [TestCase("public abstract System.Void NotNull<TUnit : notnull>()", TestName = "{m}(notnull)")]
    [TestCase("public abstract System.Void Reference<TUnit (ReferenceTypeConstraint)>()", TestName = "{m}(class)")]
    [TestCase("public abstract System.Void NullableReference<TUnit (ReferenceTypeConstraint) : class?>()", TestName = "{m}(class?)")]
    [TestCase(
        "public abstract System.Void NotNullPriced<TUnit : notnull, Economicon.Core.Tests.ApiFixtures+IPriced`1<System.Int32>>()",
        TestName = "{m}(notnull before a type constraint)")]
    public void MembersOf_AType_ShowsEachConstraintOnATypeParameterNoSignatureUses(string expectedLine)
    {
        var members = PublicApiListing.MembersOf(typeof(ApiFixtures.IConstrained));

        Assert.That(members, Has.Member(expectedLine));
    }

    // Each case is one part of the nullable annotations on a constraint type, which reflection does not show.
    // The first two differ only in the `?`; the last two have it where the compiler wrote it once for the
    // whole method, not on the constraint.
    [TestCase("public abstract System.Void Disposable<TUnit : System.IDisposable>()", TestName = "{m}(not nullable)")]
    [TestCase("public abstract System.Void NullableDisposable<TUnit : System.IDisposable?>()", TestName = "{m}(nullable)")]
    [TestCase(
        "public abstract System.Void NullableArgument<TUnit : Economicon.Core.Tests.ApiFixtures+IPriced`1<System.String?>>()",
        TestName = "{m}(nullable type argument)")]
    [TestCase(
        "public abstract System.Void NullableThroughout<TUnit : Economicon.Core.Tests.ApiFixtures+IPriced`1<System.String?>?>()",
        TestName = "{m}(nullable type with a nullable argument)")]
    [TestCase(
        "public abstract System.Void ValueTypeArgument<TUnit : System.Collections.Generic.IReadOnlyDictionary`2<System.Int32, System.String?>>()",
        TestName = "{m}(nullable argument after a value type)")]
    [TestCase(
        "public abstract System.Void NullableValueTypeArgument<TUnit : Economicon.Core.Tests.ApiFixtures+IPriced`1<"
            + "System.Nullable`1<System.Collections.Generic.KeyValuePair`2<System.String, System.String?>>>>()",
        TestName = "{m}(nullable argument inside a nullable generic value type)")]
    [TestCase(
        "public abstract System.Void PointerArgument<TUnit : System.Collections.Generic.IReadOnlyDictionary`2<"
            + "System.Nullable`1<System.Int32>*[], System.String?>>()",
        TestName = "{m}(nullable argument after an array of pointers)")]
    [TestCase(
        "public abstract System.Void StructParameterArgument<TKey (NotNullableValueTypeConstraint, DefaultConstructorConstraint) : System.ValueType,"
            + " TUnit : System.Collections.Generic.IReadOnlyDictionary`2<TKey, System.String?>>()",
        TestName = "{m}(nullable argument after a type parameter that is a value type)")]
    [TestCase(
        "public abstract System.Void NamedTupleArgument<TUnit : Economicon.Core.Tests.ApiFixtures+IPriced`1<"
            + "System.ValueTuple`2<System.String?, System.Int32>>" + NamesOf + "(new String[2] { \"Name\", \"Count\" })]>()",
        TestName = "{m}(nullable tuple element, beside the attribute that holds the tuple's names)")]
    [TestCase(
        "public abstract System.Void OwnTypeParameter<TUnit (ReferenceTypeConstraint) : System.IEquatable`1<TUnit?>>()",
        TestName = "{m}(the method's own type parameter, nullable)")]
    [TestCase(
        "public abstract System.Void DisposableAmongNullables<TUnit : System.IDisposable>(System.String? first, System.String? second)",
        TestName = "{m}(not nullable in a method of nullables)")]
    [TestCase(
        "public abstract System.Void NullableDisposableAmongNullables<TUnit : System.IDisposable?>(System.String? first, System.String? second)",
        TestName = "{m}(nullable in a method of nullables)")]
    [TestCase(
        "public abstract System.Void StructAmongNullables<TUnit (NotNullableValueTypeConstraint, DefaultConstructorConstraint) : System.ValueType>"
            + "(System.String? first, System.String? second)",
        TestName = "{m}(struct in a method of nullables)")]
    public void MembersOf_AType_ShowsEachNullableAnnotationOnAConstraintType(string expectedLine)
    {
        var members = PublicApiListing.MembersOf(typeof(ApiFixtures.IAnnotatedConstraints));

        Assert.That(members, Has.Member(expectedLine));
    }

    // Each case is one shape of tuple element names on a constraint type, which reflection does not show. The
    // first two differ only in the names; the last has two constraints that are the same type but for them.
    [TestCase("public abstract System.Void Range<TUnit : " + PricedPair + NamesOf + "(new String[2] { \"Low\", \"High\" })]>()", TestName = "{m}(names)")]
    [TestCase("public abstract System.Void Bounds<TUnit : " + PricedPair + NamesOf + "(new String[2] { \"Min\", \"Max\" })]>()", TestName = "{m}(other names)")]
    [TestCase("public abstract System.Void Pair<TUnit : " + PricedPair + ">()", TestName = "{m}(no names)")]
    [TestCase(
        "public abstract System.Void HalfNamed<TUnit : " + PricedPair + NamesOf + "(new String[2] { \"Low\", null })]>()",
        TestName = "{m}(one element with no name)")]
    [TestCase(
        "public abstract System.Void RangeAndBounds<TUnit : " + PricedPair + NamesOf + "(new String[2] { \"Low\", \"High\" })],"
            + " System.IEquatable`1<System.ValueTuple`2<System.Int32, System.Int32>>" + NamesOf + "(new String[2] { \"Min\", \"Max\" })]>()",
        TestName = "{m}(two constraints, each with its own names)")]
    public void MembersOf_AType_ShowsTheTupleElementNamesOnAConstraintType(string expectedLine)
    {
        var members = PublicApiListing.MembersOf(typeof(ApiFixtures.INamedConstraints));

        Assert.That(members, Has.Member(expectedLine));
    }

    // A member's names are an attribute reflection shows. Only a type's header leaves that attribute out, to
    // write it after the base type.
    [Test]
    public void MembersOf_ATypeWithATupleMember_ListsItsElementNames()
    {
        var members = PublicApiListing.MembersOf(typeof(ApiFixtures.Pricelist.PairStock));

        Assert.That(members, Has.Member("System.ValueTuple`2<System.Int32, System.Int32> Unit { public get; }" + NamesOf + "(new String[2] { \"Low\", \"High\" })]"));
    }

    // Each pair differs only in a `?` on a type argument of the struct inside Nullable<T>, on a field, a
    // property, a return value and a parameter. The last two have no such argument and no annotation.
    [TestCase("public static readonly System.Nullable`1<" + Pair + "<System.String, System.String?>> Bid", TestName = "{m}(field, nullable argument)")]
    [TestCase("public static readonly System.Nullable`1<" + Pair + "<System.String, System.String>> Ask", TestName = "{m}(field)")]
    [TestCase("System.Nullable`1<" + Pair + "<System.String, System.String?>> Best { public abstract get; }", TestName = "{m}(property, nullable argument)")]
    [TestCase("System.Nullable`1<" + Pair + "<System.String, System.String>> Last { public abstract get; }", TestName = "{m}(property)")]
    [TestCase(
        "public abstract System.Nullable`1<" + Pair + "<System.String, System.String?>> Match(System.Nullable`1<" + Pair + "<System.String, System.String>> wanted)",
        TestName = "{m}(return value, nullable argument)")]
    [TestCase(
        "public abstract System.Nullable`1<" + Pair + "<System.String, System.String>> Fill(System.Nullable`1<" + Pair + "<System.String, System.String?>> wanted)",
        TestName = "{m}(parameter, nullable argument)")]
    [TestCase(
        "public abstract System.Boolean TryMatch(out System.Nullable`1<" + Pair + "<System.String, System.String?>> found)",
        TestName = "{m}(parameter passed by reference, nullable argument)")]
    [TestCase("public static readonly System.Nullable`1<System.Int32> Depth", TestName = "{m}(nullable value type with no type argument)")]
    [TestCase("public static readonly System.Nullable`1<" + Pair + "<System.Int32, System.Int32>> Spread", TestName = "{m}(no reference type argument)")]
    public void MembersOf_AType_ShowsEachNullableAnnotationInsideANullableGenericStruct(string expectedLine)
    {
        var members = PublicApiListing.MembersOf(typeof(ApiFixtures.Quotes));

        Assert.That(members, Has.Member(expectedLine));
    }

    // Each case is a member as it is declared, where the runtime's NullabilityInfoContext says otherwise.
    [TestCase(
        "public abstract System.Collections.Generic.IReadOnlyDictionary`2<TKey, System.String?>"
            + " Keyed<TKey (NotNullableValueTypeConstraint, DefaultConstructorConstraint) : System.ValueType>()",
        TestName = "{m}(nullable argument after a type parameter that is a value type)")]
    [TestCase(
        "public abstract System.Collections.Generic.IReadOnlyDictionary`2<System.Int32*[], System.String?> Addressed()",
        TestName = "{m}(nullable argument after an array of pointers)")]
    [TestCase(
        "public abstract System.Boolean TryFind(out System.String name" + MaybeNullWhenNotFound + ")",
        TestName = "{m}(not nullable, under an attribute that says when it is null)")]
    [TestCase(
        "public abstract System.Boolean TryFindOptional(out System.String? name" + MaybeNullWhenNotFound + ")",
        TestName = "{m}(nullable, under an attribute that says when it is null)")]
    [TestCase("public abstract TItem First<TItem>(TItem fallback)", TestName = "{m}(type parameter)")]
    [TestCase("public abstract TItem? FirstOrDefault<TItem>(TItem? fallback)", TestName = "{m}(nullable type parameter)")]
    public void MembersOf_AType_ShowsEachNullableAnnotationAsDeclared(string expectedLine)
    {
        var members = PublicApiListing.MembersOf(typeof(ApiFixtures.ICatalogue));

        Assert.That(members, Has.Member(expectedLine));
    }

    // The compiler wrote the parameters' annotations once, on the indexer's accessor. In the last case that
    // is not the annotation of the indexer's own type, which is the one of the type around it.
    [TestCase(typeof(ApiFixtures.IShelves), "System.String? Item[System.String? shelf, System.String? row] { public abstract get; }", TestName = "{m}(getter)")]
    [TestCase(typeof(ApiFixtures.ILabels), "System.String? Item[System.String? shelf, System.String? row] { public abstract set; }", TestName = "{m}(setter only)")]
    [TestCase(typeof(ApiFixtures.ITags), "System.String? Item[System.String shelf, System.String row] { public abstract get; }", TestName = "{m}(not nullable, in a nullable indexer)")]
    public void MembersOf_ATypeWithAnIndexer_ShowsTheNullableAnnotationsOfItsParameters(Type type, string expectedLine)
    {
        var members = PublicApiListing.MembersOf(type);

        Assert.That(members, Has.Member(expectedLine));
    }

    // Each case is one part of a function pointer type; the first is the one the others differ from. A function
    // pointer has no parameters to hold `in` and `out`, so they are modifiers of the type, and so is every way
    // of calling it but the four oldest.
    [TestCase("public static readonly delegate*<System.Int32, System.Int32> Step", TestName = "{m}(parameter and return type)")]
    [TestCase("public static readonly delegate*<System.Int32, System.Int64> Widen", TestName = "{m}(another return type)")]
    [TestCase("public static readonly delegate*<System.Int64, System.Int32> Narrow", TestName = "{m}(another parameter type)")]
    [TestCase("public static readonly delegate*<System.Int32, System.Int32, System.Int32> Add", TestName = "{m}(two parameters)")]
    [TestCase("public static readonly delegate*<System.Int32> Count", TestName = "{m}(no parameter)")]
    [TestCase("public static readonly delegate*<ref System.Int32, System.Int32> Advance", TestName = "{m}(parameter passed by reference)")]
    [TestCase("public static readonly delegate*<ref System.Int32 modreq(" + Interop + "InAttribute), System.Int32> Peek", TestName = "{m}(in)")]
    [TestCase("public static readonly delegate*<ref System.Int32 modreq(" + Interop + "OutAttribute), System.Int32> Reset", TestName = "{m}(out)")]
    [TestCase(
        "public static readonly delegate*<ref System.Int32 modopt(" + Compiler + "RequiresLocationAttribute), System.Int32> Read",
        TestName = "{m}(ref readonly parameter)")]
    [TestCase("public static readonly delegate*<System.Int32, ref System.Int32> Locate", TestName = "{m}(returned by reference)")]
    [TestCase(
        "public static readonly delegate*<System.Int32, ref System.Int32 modreq(" + Interop + "InAttribute)> Inspect",
        TestName = "{m}(returned by readonly reference)")]
    [TestCase("public static readonly delegate* unmanaged<System.Int32, System.Int32> Native", TestName = "{m}(unmanaged)")]
    [TestCase(
        "public static readonly delegate* unmanaged[" + Compiler + "CallConvCdecl]<System.Int32, System.Int32> NativeCdecl",
        TestName = "{m}(calling convention)")]
    [TestCase(
        "public static readonly delegate* unmanaged[" + Compiler + "CallConvStdcall]<System.Int32, System.Int32> NativeStdcall",
        TestName = "{m}(another calling convention)")]
    [TestCase(
        "public static readonly delegate* unmanaged[" + Compiler + "CallConvSuppressGCTransition, " + Compiler + "CallConvCdecl]"
            + "<System.Int32, System.Int32> NativeInline",
        TestName = "{m}(two calling conventions, which are modifiers of the return type)")]
    [TestCase("public static readonly delegate*<System.String, System.String> Copy", TestName = "{m}(reference types)")]
    [TestCase("public static readonly delegate*<System.String?, System.String> Format", TestName = "{m}(nullable parameter)")]
    [TestCase("public static readonly delegate*<System.String, System.String?> Find", TestName = "{m}(nullable return type)")]
    [TestCase(
        "public static readonly delegate*<delegate*<System.String?, System.String>, delegate*<System.String, System.String?>>[]? Chain",
        TestName = "{m}(function pointers in a function pointer in a nullable array)")]
    [TestCase("public static readonly delegate*<System.String?, System.String>* Cursor", TestName = "{m}(pointer to a function pointer)")]
    [TestCase(
        "delegate* unmanaged[" + Compiler + "CallConvStdcall]<System.String?, System.String> Formatter { public abstract get; }",
        TestName = "{m}(calling convention on a property)")]
    [TestCase(
        "public abstract delegate*<System.String, System.String?> Swap(delegate*<System.String?, System.String> format)",
        TestName = "{m}(return value and parameter)")]
    [TestCase(
        "public abstract delegate* unmanaged[" + Compiler + "CallConvCdecl]<System.Int32, System.Void> Hook("
            + "delegate* unmanaged[" + Compiler + "CallConvCdecl]<System.Int32, System.Void> native)",
        TestName = "{m}(calling convention on a return value and a parameter)")]
    [TestCase(
        "public abstract event System.EventHandler`1<Economicon.Core.Tests.ApiFixtures+EntryEventArgs`1<"
            + "delegate* unmanaged[" + Compiler + "CallConvCdecl]<System.Int32, System.Int32>[]>>? Hooked",
        TestName = "{m}(calling convention inside an event's type)")]
    public void MembersOf_AType_ShowsEachPartOfAFunctionPointer(string expectedLine)
    {
        var members = PublicApiListing.MembersOf(typeof(ApiFixtures.Hooks));

        Assert.That(members, Has.Member(expectedLine));
    }

    // The first case is the one the others differ from. `ref readonly` is the compiler's attribute on the property.
    [TestCase("System.Int32 Total { public abstract get; }", TestName = "{m}(by value)")]
    [TestCase("ref System.Int32 Running { public abstract get; }", TestName = "{m}(by reference)")]
    [TestCase("ref System.Int32 Opening { public abstract get; } [" + Compiler + "IsReadOnlyAttribute()]", TestName = "{m}(by readonly reference)")]
    public void MembersOf_AType_ShowsWhichPropertiesReturnByReference(string expectedLine)
    {
        var members = PublicApiListing.MembersOf(typeof(ApiFixtures.ICounters));

        Assert.That(members, Has.Member(expectedLine));
    }

    // Only a ref struct can have a field by reference, and the build refuses a visible instance field (CA1051),
    // so the type is built here. `readonly ref` is a field that cannot be pointed elsewhere.
    [Test]
    public void MembersOf_ATypeWithFieldsByReference_WritesRefBeforeTheirType()
    {
        var module = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("Counters"), AssemblyBuilderAccess.Run)
            .DefineDynamicModule("Counters");
        var type = module.DefineType("Counter", TypeAttributes.Public | TypeAttributes.Sealed, typeof(ValueType));
        type.SetCustomAttribute(new CustomAttributeBuilder(typeof(IsByRefLikeAttribute).GetConstructor([])!, []));
        type.DefineField("Total", typeof(int), FieldAttributes.Public);
        type.DefineField("Running", typeof(int).MakeByRefType(), FieldAttributes.Public);
        type.DefineField("Closing", typeof(int).MakeByRefType(), FieldAttributes.Public | FieldAttributes.InitOnly);

        var members = PublicApiListing.MembersOf(type.CreateType());

        string[] fields = ["public System.Int32 Total", "public readonly ref System.Int32 Closing", "public ref System.Int32 Running"];
        Assert.That(members, Is.EqualTo(fields));
    }

    // The method's type parameter and the copy of the outer type's are both at position 0.
    [Test]
    public void MembersOf_ATypeInsideAGenericType_ListsAMethodsOwnTypeParameter()
    {
        var members = PublicApiListing.MembersOf(typeof(ApiFixtures.IDepot<>.IBay));

        Assert.That(members, Has.Member("public abstract System.Void Stow<TCrate : notnull>()"));
    }

    [Test]
    public void MembersOf_ATypeWithAStaticAbstractMember_WritesStaticBeforeAbstract()
    {
        var members = PublicApiListing.MembersOf(typeof(ApiFixtures.ILedger<,>));

        Assert.That(members, Has.Member("public static abstract System.Int32 Tare()"));
    }

    // Private members of every kind sit beside the visible ones in the fixture, and an accessor is never
    // listed a second time as a method.
    [Test]
    public void MembersOf_ATypeWithPrivateMembersOfEveryKind_ListsOnlyWhatADerivedClassCanReach()
    {
        var members = PublicApiListing.MembersOf(typeof(ApiFixtures.Till));

        string[] visibleToOtherAssemblies =
        [
            "System.Int32 Coins { public get; }",
            "System.Int32 Notes { public get; protected set; }",
            "protected internal const System.Int32 Capacity = 100",
            "protected static readonly System.TimeSpan Shift",
            "public System.Void Take(System.Int32 coins)",
            "public Till(System.Int32 coins)",
            "public event System.EventHandler? Emptied",
        ];
        Assert.That(members, Is.EqualTo(visibleToOtherAssemblies));
    }

    // The golden file must not depend on the culture of the machine that runs the gate. The repo's builds run
    // culture-invariant, so the test makes a culture of its own; NUnit puts the thread's culture back afterwards.
    [Test]
    public void MembersOf_ATypeUnderACultureWithACommaForDecimals_WritesAConstantWithAPoint()
    {
        var commaForDecimals = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        commaForDecimals.NumberFormat.NumberDecimalSeparator = ",";
        CultureInfo.CurrentCulture = commaForDecimals;

        var members = PublicApiListing.MembersOf(typeof(ApiFixtures.Signatures));

        Assert.That(members, Has.Member("public const System.Double Rate = 1.5"));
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
    [TestCase(
        typeof(ApiFixtures.ILedger<,>),
        "public interface Economicon.Core.Tests.ApiFixtures+ILedger`2<TKey, TEntry (ReferenceTypeConstraint) :"
            + " Economicon.Core.Tests.ApiFixtures+IPriced`1<System.Int32>, System.IEquatable`1<TEntry>> :"
            + " Economicon.Core.Tests.ApiFixtures+IPriced`1<TKey>, System.IEquatable`1<TKey>"
            + " [System.Reflection.DefaultMemberAttribute(\"Item\")]")]
    [TestCase(typeof(ApiFixtures.Till.Drawer), "protected internal class Economicon.Core.Tests.ApiFixtures+Till+Drawer")]
    [TestCase(typeof(ApiFixtures.Warehouse.IBin<>), "public interface Economicon.Core.Tests.ApiFixtures+Warehouse+IBin`1<TItem : notnull>")]
    [TestCase(
        typeof(ApiFixtures.Warehouse.IRack<>),
        "public interface Economicon.Core.Tests.ApiFixtures+Warehouse+IRack`1<TItem (ReferenceTypeConstraint)>")]
    [TestCase(
        typeof(ApiFixtures.Warehouse.IShelf<>),
        "public interface Economicon.Core.Tests.ApiFixtures+Warehouse+IShelf`1<TItem (ReferenceTypeConstraint) : class?>")]
    [TestCase(
        typeof(ApiFixtures.Stockroom.NamedStock),
        "public sealed class Economicon.Core.Tests.ApiFixtures+Stockroom+NamedStock :"
            + " Economicon.Core.Tests.ApiFixtures+Stockroom+Stock`1<System.String>")]
    [TestCase(
        typeof(ApiFixtures.Stockroom.OptionallyNamedStock),
        "public sealed class Economicon.Core.Tests.ApiFixtures+Stockroom+OptionallyNamedStock :"
            + " Economicon.Core.Tests.ApiFixtures+Stockroom+Stock`1<System.String?>")]
    [TestCase(
        typeof(ApiFixtures.Stockroom.INamed),
        "public interface Economicon.Core.Tests.ApiFixtures+Stockroom+INamed : Economicon.Core.Tests.ApiFixtures+IPriced`1<System.String>")]
    [TestCase(
        typeof(ApiFixtures.Stockroom.IOptionallyNamed),
        "public interface Economicon.Core.Tests.ApiFixtures+Stockroom+IOptionallyNamed :"
            + " Economicon.Core.Tests.ApiFixtures+IPriced`1<System.String?>")]
    [TestCase(
        typeof(ApiFixtures.IDepot<>),
        "public interface Economicon.Core.Tests.ApiFixtures+IDepot`1<TItem (ReferenceTypeConstraint) : class?, System.IDisposable?>")]
    [TestCase(
        typeof(ApiFixtures.IDepot<>.IBay),
        "public interface Economicon.Core.Tests.ApiFixtures+IDepot`1+IBay<TItem (ReferenceTypeConstraint) : class?, System.IDisposable?>")]
    [TestCase(
        typeof(ApiFixtures.IDepot<>.IBay.IBin),
        "public interface Economicon.Core.Tests.ApiFixtures+IDepot`1+IBay+IBin<TItem (ReferenceTypeConstraint) : class?, System.IDisposable?>")]
    [TestCase(
        typeof(ApiFixtures.IDepot<>.IBay.ICrate<>),
        "public interface Economicon.Core.Tests.ApiFixtures+IDepot`1+IBay+ICrate`1<TItem (ReferenceTypeConstraint) : class?, System.IDisposable?,"
            + " TLabel : notnull>")]
    [TestCase(
        typeof(ApiFixtures.IPort<,>.IQuay),
        "public interface Economicon.Core.Tests.ApiFixtures+IPort`2+IQuay<TShip (ReferenceTypeConstraint) : class?, System.IDisposable?,"
            + " TBerth (ReferenceTypeConstraint) : class?>")]
    [TestCase(
        typeof(ApiFixtures.IYard<>.ILot),
        "public interface Economicon.Core.Tests.ApiFixtures+IYard`1+ILot<TItem (ReferenceTypeConstraint) : System.IDisposable>")]
    [TestCase(
        typeof(ApiFixtures.Pricelist.IRange),
        "public interface Economicon.Core.Tests.ApiFixtures+Pricelist+IRange : " + PricedPair + NamesOf + "(new String[2] { \"Low\", \"High\" })]")]
    [TestCase(
        typeof(ApiFixtures.Pricelist.IBounds),
        "public interface Economicon.Core.Tests.ApiFixtures+Pricelist+IBounds : " + PricedPair + NamesOf + "(new String[2] { \"Min\", \"Max\" })]")]
    [TestCase(typeof(ApiFixtures.Pricelist.IPair), "public interface Economicon.Core.Tests.ApiFixtures+Pricelist+IPair : " + PricedPair)]
    [TestCase(
        typeof(ApiFixtures.Pricelist.RangeStock),
        "public sealed class Economicon.Core.Tests.ApiFixtures+Pricelist+RangeStock : " + StockOfPairs
            + NamesOf + "(new String[2] { \"Low\", \"High\" })], " + PricedPair)]
    [TestCase(
        typeof(ApiFixtures.Pricelist.PairStock),
        "public sealed class Economicon.Core.Tests.ApiFixtures+Pricelist+PairStock : " + StockOfPairs
            + ", " + PricedPair + NamesOf + "(new String[2] { \"Low\", \"High\" })]")]
    [TestCase(
        typeof(ApiFixtures.Markings.MarkedRenamed),
        "public sealed class " + Markings + "MarkedRenamed : " + Markings + "MarkedNamed, "
            + Markings + "IMarked`1<System.ValueTuple`2<System.Int32, System.Int32>>" + NamesOf + "(new String[2] { \"A\", \"B\" })]")]
    [TestCase(typeof(ApiFixtures.Markings.MarkedAsNamed), "public sealed class " + Markings + "MarkedAsNamed : " + Markings + "MarkedNamed")]
    [TestCase(
        typeof(ApiFixtures.Markings.MarkedOptional),
        "public sealed class " + Markings + "MarkedOptional : " + Markings + "MarkedPlain, " + Markings + "IMarked`1<System.String?>")]
    [TestCase(typeof(ApiFixtures.Markings.MarkedAsPlain), "public sealed class " + Markings + "MarkedAsPlain : " + Markings + "MarkedPlain")]
    public void Of_AType_StartsWithItsKindNameBaseAndInterfaces(Type type, string expectedHeader)
    {
        var header = PublicApiListing.Of([type]).Split('\n')[0];

        Assert.That(header, Is.EqualTo(expectedHeader));
    }

    // What an assembly compiled without nullable annotations holds: nothing on the type parameter, the type
    // or anything around it. The gate refuses a file that switches the annotations off, so the type is built here.
    [Test]
    public void Of_ATypeWithNoNullableMetadata_WritesNoNullabilityConstraint()
    {
        var module = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("Unannotated"), AssemblyBuilderAccess.Run)
            .DefineDynamicModule("Unannotated");
        var type = module.DefineType("Unannotated`2", TypeAttributes.Public);
        var item = type.DefineGenericParameters("TKey", "TItem")[1];
        item.SetGenericParameterAttributes(GenericParameterAttributes.ReferenceTypeConstraint);

        var header = PublicApiListing.Of([type.CreateType()]).Split('\n')[0];

        Assert.That(header, Is.EqualTo("public class Unannotated`2<TKey, TItem (ReferenceTypeConstraint)>"));
    }

    // A type built at run time has no rows that say which interfaces it lists itself. Its header then has the
    // ones reflection shows on it and not on its base type.
    [Test]
    public void Of_ATypeWithNoMetadataTables_ListsTheInterfacesItsBaseTypeDoesNotBring()
    {
        var module = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("Tableless"), AssemblyBuilderAccess.Run)
            .DefineDynamicModule("Tableless");
        var type = module.DefineType(
            "Tableless",
            TypeAttributes.Public,
            typeof(ApiFixtures.Markings.MarkedNamed),
            [typeof(ApiFixtures.Markings.IMarked<string>)]);

        var header = PublicApiListing.Of([type.CreateType()]).Split('\n')[0];

        Assert.That(header, Is.EqualTo("public class Tableless : " + Markings + "MarkedNamed, " + Markings + "IMarked`1<System.String>"));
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
