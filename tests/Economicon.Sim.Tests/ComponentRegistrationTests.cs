// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using Economicon.Content;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// A module registers an entity component by ID through the builder it registers systems and table stores
/// with. A component shares the one ID space of the world's stores, and holds only types whose bytes are the
/// same on every machine: anything else is a load error naming what to fix (design sections 4.3 and 4.6).
/// </summary>
public class ComponentRegistrationTests
{
    // What registering a component asks of its type: a test that is generic over the type passes it on.
    private const DynamicallyAccessedMemberTypes Fields =
        DynamicallyAccessedMemberTypes.PublicFields | DynamicallyAccessedMemberTypes.NonPublicFields;

    private static readonly NamespacedId Shared = new("a:same");

    [Test]
    public void AddComponent_UnderAnId_HandsTheModuleAComponentOfThatId()
    {
        using var host = new WorldHost();
        Component<Cargo>? made = null;
        var module = new RegisteringModule(
            "a:port", builder => made = builder.AddComponent<Cargo>(new NamespacedId("a:cargo")));

        host.Build([module]);

        Assert.That(made!.Id, Is.EqualTo(new NamespacedId("a:cargo")));
    }

    // Whole numbers of every width, the engine's fixed-point number and an entity's ID are what state is
    // made of; a struct of them with no gap between its fields is held as it is.
    [TestCase(TypeArgs = [typeof(long)])]
    [TestCase(TypeArgs = [typeof(byte)])]
    [TestCase(TypeArgs = [typeof(Fixed64)])]
    [TestCase(TypeArgs = [typeof(EntityId)])]
    [TestCase(TypeArgs = [typeof(Cargo)])]
    [TestCase(TypeArgs = [typeof(EveryWidth)])]
    public void Build_WithAComponentOfWholeNumbersAndIds_Loads<[DynamicallyAccessedMembers(Fields)] T>()
        where T : unmanaged
    {
        using var host = new WorldHost();
        var module = new RegisteringModule("a:port", builder => builder.AddComponent<T>(new NamespacedId("a:held")));

        Assert.That(() => host.Build([module]), Throws.Nothing);
    }

    // A world that is single-machine (tier A) carries decimal numbers as the IEEE 754 bits they are: one of
    // them alone, or a vector of them in a sequential struct with no gap between its fields
    // (work/m2-tier-a-stores/goal.md, "Component fields").
    [TestCase(TypeArgs = [typeof(double)])]
    [TestCase(TypeArgs = [typeof(float)])]
    [TestCase(TypeArgs = [typeof(Velocity)])]
    public void Build_WithAComponentOfDecimalNumbers_Loads<[DynamicallyAccessedMembers(Fields)] T>()
        where T : unmanaged
    {
        using var host = new WorldHost();
        var module = new RegisteringModule("a:port", builder => builder.AddComponent<T>(new NamespacedId("a:held")));

        Assert.That(() => host.Build([module]), Throws.Nothing);
    }

    [Test]
    public void Build_WithTwoComponentsOfTheSameId_FailsNamingThatIdAndBothModules()
    {
        using var host = new WorldHost();
        var builder = host.Builder(
        [
            new RegisteringModule("a:port", builder => builder.AddComponent<Cargo>(Shared)),
            new RegisteringModule("a:yard", builder => builder.AddComponent<long>(Shared)),
        ]);

        var failure = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(failure.Message, Does.Contain("'a:same'").And.Contain("'a:port'").And.Contain("'a:yard'"));
    }

    // A component is a store of the world like a table is (design section 4.3), so the two cannot share an ID:
    // the hash trail and a system's declared reads and writes name a store by its ID alone.
    [Test]
    public void Build_WithAComponentAndATableStoreOfTheSameId_FailsNamingThatIdAndTheModule()
    {
        using var host = new WorldHost();
        var builder = host.Builder(
        [
            new RegisteringModule("a:port", builder =>
            {
                builder.AddTableStore(Shared, rowCount: 2, typeof(long));
                builder.AddComponent<Cargo>(Shared);
            }),
        ]);

        var failure = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(failure.Message, Does.Contain("store").And.Contain("'a:same'").And.Contain("'a:port'"));
    }

    // The bug this catches: a mod's component silently taking the ID of an engine store, whichever order the
    // two modules register in.
    [TestCase(false)]
    [TestCase(true)]
    public void Build_WithAComponentUnderTheIdOfAnotherModulesStore_FailsNamingThatIdAndBothModules(bool storeLast)
    {
        using var host = new WorldHost();
        IModule store = new LedgerModule("a:bank", "a:same");
        IModule component = new RegisteringModule("b:mod", builder => builder.AddComponent<Cargo>(Shared));
        var builder = host.Builder(storeLast ? [component, store] : [store, component]);

        var failure = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(failure.Message, Does.Contain("'a:same'").And.Contain("'a:bank'").And.Contain("'b:mod'"));
    }

    // Each of these would give two machines, or two runs on one, different bytes for the same value: a
    // decimal number whose bytes the runtime lays out as it likes, a gap between fields that holds whatever
    // was in memory (over a decimal field as much as a whole one), a field order the runtime chooses, and
    // types whose own fields the engine does not look into.
    [TestCase("Decimal", TypeArgs = [typeof(Priced)])]
    [TestCase("padding", TypeArgs = [typeof(Gapped)])]
    [TestCase("padding", TypeArgs = [typeof(Drift)])]
    [TestCase("order", TypeArgs = [typeof(Reordered)])]
    [TestCase("Boolean", TypeArgs = [typeof(Flagged)])]
    [TestCase("Cargo", TypeArgs = [typeof(Nested)])]
    [TestCase("enum", TypeArgs = [typeof(Mood)])]
    public void Build_WithAComponentTypeStorageCannotHold_FailsNamingTheModuleTheIdTheTypeAndWhy<
        [DynamicallyAccessedMembers(Fields)] T>(string why)
        where T : unmanaged
    {
        using var host = new WorldHost();
        var builder = host.Builder(
            [new RegisteringModule("b:mod", builder => builder.AddComponent<T>(new NamespacedId("b:odd")))]);

        var failure = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(failure.Message, Does.Contain("'b:mod'").And.Contain("'b:odd'")
            .And.Contain(typeof(T).ToString()).And.Contain(why));
    }

    // The refusal names every type a field may hold, so whoever reads it knows what to write instead. The bug
    // this catches: a type added to what a field holds and left out of the refusal, or named there and not
    // held.
    [Test]
    public void Build_WithAComponentFieldOfATypeStorageCannotHold_NamesEveryTypeAFieldHolds()
    {
        using var host = new WorldHost();
        var builder = host.Builder(
            [new RegisteringModule("b:mod", builder => builder.AddComponent<Priced>(new NamespacedId("b:odd")))]);

        var failure = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(failure.Message, Does.Contain(typeof(sbyte).ToString()).And.Contain(typeof(ulong).ToString())
            .And.Contain("System.Double").And.Contain("System.Single")
            .And.Contain(typeof(Fixed64).ToString()).And.Contain(typeof(EntityId).ToString())
            .And.Contain(typeof(ContentRef).ToString()));
    }

    private enum Mood
    {
        Calm,
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct Cargo(long Tons, int Crates, int Hold);

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct EveryWidth(
        long A, ulong B, Fixed64 C, EntityId D, int E, uint F, short G, ushort H, sbyte I, byte J, short K);

    private readonly record struct Priced(decimal Amount);

    // A decimal field over a gap: 4 bytes of value, then 4 the runtime pads with to align the one that
    // follows.
    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct Drift(float Rate, double Since);

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct Gapped(int Small, long Large);

    [StructLayout(LayoutKind.Auto)]
    private readonly record struct Reordered(int Small, long Large, int Other);

    private readonly record struct Flagged(bool Laden);

    private readonly record struct Nested(Cargo Inner);
}
