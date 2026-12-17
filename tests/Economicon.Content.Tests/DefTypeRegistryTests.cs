// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// The registry a game, the sample pack and a mod all register their def types through: the one way a loader
/// learns what a def type is, and the place a def type that cannot be loaded is refused outright.
/// </summary>
public class DefTypeRegistryTests
{
    private static readonly NamespacedId ThingType = Things.Type;

    private const string OneThing = """
        [
          {
            "type": "sample:thing",
            "id": "sample:thing-001",
            "count": 7,
            "rate": 0.1,
            "enabled": true,
            "label": "a thing",
            "needs": "sample:thing-002",
            "steps": [1, 2, 3],
            "part": { "weight": 2.5, "limit": 9 }
          }
        ]
        """;

    [Test]
    public void Bind_ADefOfARegisteredType_IsBoundByItsTypeId()
    {
        var registry = Things.Registered();
        var faults = new List<ContentError>();

        var bound = registry.Binder().BindOne(ThingType, Things.Id, TheThing(), faults);

        Assert.That(faults, Is.Empty);
        Assert.That(((ThingDef)bound!.Value).Count, Is.EqualTo(7));
    }

    [Test]
    public void Add_ATypeIdAlreadyRegistered_ThrowsNamingIt()
    {
        var registry = Things.Registered();

        Assert.That(() => registry.Add<PartDef>(ThingType, ThingDefs.Default),
            Throws.ArgumentException.With.Message.Contains("sample:thing"));
    }

    [Test]
    public void Bind_ATypeIdNobodyRegistered_ThrowsRatherThanBindingIt()
    {
        var binder = new DefTypeRegistry().Binder();

        Assert.That(() => binder.BindOne(ThingType, Things.Id, TheThing(), []),
            Throws.ArgumentException.With.Message.Contains("sample:thing"));
    }

    [TestCase("Dictionary", TestName = "a field of a type no def file can write")]
    public void Add_AFieldOfATypeNoDefFileCanWrite_ThrowsNamingTheDefTypeTheFieldAndTheCSharpType(string csharpType)
    {
        Assert.That(() => new DefTypeRegistry().Add<Unbindable.BagDef>(ThingType, UnbindableDefs.Default),
            Throws.ArgumentException
                .With.Message.Contains("BagDef")
                .And.Message.Contains("'bag'")
                .And.Message.Contains(csharpType));
    }

    [TestCase(TypeArgs = [typeof(HashSet<string>)])]
    [TestCase(TypeArgs = [typeof(SortedSet<string>)])]
    [TestCase(TypeArgs = [typeof(ISet<string>)])]
    [TestCase(TypeArgs = [typeof(IReadOnlySet<string>)])]
    public void Add_ASetField_ThrowsNamingTheFieldAndAskingForAnOrderedList<T>()
    {
        Assert.That(() => new DefTypeRegistry().Add<CollectionFieldDef<T>>(ThingType, CollectionFieldDefs.Default),
            Throws.ArgumentException
                .With.Message.Contains("'items'")
                .And.Message.Contains(typeof(T).Name)
                .And.Message.Contains("ordered list")
                .And.Message.Contains("every run"));
    }

    // The items as the file above writes them, a repeat included, so a list that sorts or drops one differs.
    private static readonly string[] TheWrittenOrder = ["z", "a", "m", "a"];

    [TestCase(TypeArgs = [typeof(string[])])]
    [TestCase(TypeArgs = [typeof(List<string>)])]
    [TestCase(TypeArgs = [typeof(IList<string>)])]
    [TestCase(TypeArgs = [typeof(IReadOnlyList<string>)])]
    [TestCase(TypeArgs = [typeof(IReadOnlyCollection<string>)])]
    [TestCase(TypeArgs = [typeof(IEnumerable<string>)])]
    public void Add_AnOrderedListField_RegistersAndBindsInWrittenOrder<T>()
        where T : IEnumerable<string>
    {
        var registry = new DefTypeRegistry();
        registry.Add<CollectionFieldDef<T>>(ThingType, CollectionFieldDefs.Default);
        var written = new WrittenFields(ContentFiles.ReadWithoutFault("""
            [{ "items": ["z", "a", "m", "a"] }]
            """).Root.Child(0));
        var faults = new List<ContentError>();

        var bound = registry.Binder().BindOne(ThingType, Things.Id, written, faults);

        Assert.That(faults, Is.Empty);
        Assert.That(((CollectionFieldDef<T>)bound!.Value).Items.ToArray(), Is.EqualTo(TheWrittenOrder));
    }

    [Test]
    public void Add_AFieldOfANumberTypeTheEngineDoesNotUse_ThrowsNamingThatType()
    {
        Assert.That(() => new DefTypeRegistry().Add<Unbindable.WholeNumberDef>(ThingType, UnbindableDefs.Default),
            Throws.ArgumentException.With.Message.Contains("'count'").And.Message.Contains("Int32"));
    }

    [Test]
    public void Add_AnOptionalFieldOfANullableNumber_ThrowsNamingThatType()
    {
        Assert.That(() => new DefTypeRegistry().Add<Unbindable.MaybeCountDef>(ThingType, UnbindableDefs.Default),
            Throws.ArgumentException.With.Message.Contains("'count'").And.Message.Contains("Nullable"));
    }

    [Test]
    public void Add_AnUnloadableFieldInsideANestedRecord_ThrowsNamingTheWholePathToIt()
    {
        Assert.That(() => new DefTypeRegistry().Add<Unbindable.HolderDef>(ThingType, UnbindableDefs.Default),
            Throws.ArgumentException.With.Message.Contains("'part.count'").And.Message.Contains("Int32"));
    }

    [Test]
    public void Add_ANestedRecordThatContainsItself_ThrowsRatherThanWalkingForever()
    {
        Assert.That(() => new DefTypeRegistry().Add<Unbindable.SelfDef>(ThingType, UnbindableDefs.Default),
            Throws.ArgumentException.With.Message.Contains("'inner'").And.Message.Contains("SelfDef"));
    }

    [Test]
    public void Add_AFieldThatIsNeitherRequiredNorNullable_ThrowsSoNoFileCanLeaveItOutSilently()
    {
        Assert.That(() => new DefTypeRegistry().Add<Unbindable.LooseDef>(ThingType, UnbindableDefs.Default),
            Throws.ArgumentException.With.Message.Contains("'count'").And.Message.Contains("required"));
    }

    // A def field holding a rule says which result the rule must give, by the kind of rule it is declared
    // as; the value of a modifier or an effect takes that from the value it changes instead.
    [Test]
    public void Add_AFieldHoldingAModifiersValue_ThrowsAskingForAKindOfRuleThatSaysWhatItGives()
    {
        Assert.That(() => new DefTypeRegistry().Add<Unbindable.TargetValueDef>(ThingType, UnbindableDefs.Default),
            Throws.ArgumentException
                .With.Message.Contains("'amount'")
                .And.Message.Contains(nameof(TargetFormula))
                .And.Message.Contains(nameof(StepFormula)));
    }

    [Test]
    public void Add_ADefTypeWhoseAssemblyDeclaredNoMetadata_ThrowsAskingForTheDeclaration()
    {
        Assert.That(() => new DefTypeRegistry().Add<Unbindable.UndeclaredDef>(ThingType, UnbindableDefs.Default),
            Throws.ArgumentException
                .With.Message.Contains("UndeclaredDef")
                .And.Message.Contains("JsonSerializable"));
    }

    [Test]
    public void Add_SomethingThatIsNotARecordOfFields_ThrowsNamingIt()
    {
        Assert.That(() => new DefTypeRegistry().Add<string>(ThingType, UnbindableDefs.Default),
            Throws.ArgumentException.With.Message.Contains("String"));
    }

    [Test]
    public void Add_AFieldUnderANameTheLoaderOrPatchingReserves_ThrowsNamingTheDefTypeAndTheName()
    {
        Assert.Multiple(() =>
        {
            RefusesTheName<Unbindable.TypeNameDef>("type");
            RefusesTheName<Unbindable.IdNameDef>("id");
            RefusesTheName<Unbindable.ParentNameDef>("parent");
            RefusesTheName<Unbindable.AddNameDef>("add");
            RefusesTheName<Unbindable.ReplaceNameDef>("replace");
            RefusesTheName<Unbindable.PatchNameDef>("patch");
            RefusesTheName<Unbindable.RemoveNameDef>("remove");
        });
    }

    private static void RefusesTheName<TDef>(string reserved)
        where TDef : class
        => Assert.That(() => new DefTypeRegistry().Add<TDef>(ThingType, UnbindableDefs.Default),
            Throws.ArgumentException
                .With.Message.Contains(typeof(TDef).Name)
                .And.Message.Contains($"'{reserved}'"),
            reserved);

    private static WrittenFields TheThing() =>
        new(ContentFiles.ReadWithoutFault(OneThing).Root.Child(0));
}
