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

    private const string Pack = "sample";
    private const string File = "things.json";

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
        var faults = new List<DefFault>();

        var bound = registry.Binder().Bind(ThingType, TheThing(), faults);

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

        Assert.That(() => binder.Bind(ThingType, TheThing(), []),
            Throws.ArgumentException.With.Message.Contains("sample:thing"));
    }

    private static DefValue TheThing() => DefFile.Read(Pack, File, OneThing).Single();
}
