// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// A publication copies values that mean the same on every machine, so a decimal column or a decimal
/// component is refused when the world is built rather than at the tick that would copy it
/// (work/m2-tier-a-stores/goal.md, "Looking at it").
/// </summary>
public class DecimalPublicationTests
{
    private const int DecimalColumn = 1;

    private static readonly NamespacedId Module = new("a:mod");
    private static readonly NamespacedId Drift = new("a:drift");
    private static readonly NamespacedId Rate = new("a:rate");
    private static readonly NamespacedId View = new("a:view");

    /// <summary>
    /// Catches a build that takes a decimal column as a column of whole numbers: the copy reads it as an
    /// exact fraction and every tick of the running world throws instead, naming a type the declaration
    /// never mentioned.
    /// </summary>
    [TestCase(typeof(double), TestName = "a column of the wider decimal numbers")]
    [TestCase(typeof(float), TestName = "a column of the narrower decimal numbers")]
    public void Build_OfAPublicationOfADecimalColumn_IsRefusedNamingTheStoreAndTheColumn(Type held)
    {
        using var host = new WorldHost();

        var refusal = Assert.Throws<WorldLoadException>(() => host.Build([
            new RegisteringModule("a:mod", builder =>
            {
                builder.AddTableStore(Drift, 1, typeof(long), held);
                builder.AddPublication(new PublicationDeclaration(View, new PublishedColumn(Drift, DecimalColumn)));
            })]));

        Assert.That(
            refusal!.Message,
            Does.Contain($"'{View}'").And.Contain($"'{Module}'").And.Contain($"'{Drift}'")
                .And.Contain("column 1")
                .And.Contain(held.ToString())
                .And.Contain(typeof(Fixed64).ToString()));
    }

    /// <summary>
    /// Catches a build that lets a decimal component through: the copy reads it as an exact fraction, so a
    /// view would be handed values whose bits mean something else entirely.
    /// </summary>
    [TestCase(typeof(double), TestName = "a component of the wider decimal numbers")]
    [TestCase(typeof(float), TestName = "a component of the narrower decimal numbers")]
    public void Build_OfAPublicationOfADecimalComponent_IsRefusedNamingTheComponent(Type held)
    {
        using var host = new WorldHost();

        var refusal = Assert.Throws<WorldLoadException>(() => host.Build([
            new RegisteringModule("a:mod", builder =>
            {
                AddComponentOf(builder, held);
                builder.AddPublication(new PublicationDeclaration(View) { Components = [Rate] });
            })]));

        Assert.That(
            refusal!.Message,
            Does.Contain($"'{View}'").And.Contain($"'{Module}'").And.Contain($"'{Rate}'")
                .And.Contain(held.ToString()));
    }

    private static void AddComponentOf(ModuleBuilder builder, Type held)
    {
        if (held == typeof(double))
        {
            builder.AddComponent<double>(Rate);
            return;
        }

        builder.AddComponent<float>(Rate);
    }
}
