// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Content.Tests;

/// <summary>
/// The def type that carries rules, registered the way a game, a sample pack or a mod registers one, and the
/// one call that binds a def file's first def to it.
/// </summary>
internal static class Rules
{
    /// <summary>The type ID <see cref="RuleDef"/> is registered under.</summary>
    public static readonly NamespacedId Type = new("sample:ruled");

    /// <summary>The ID of the def these tests bind, as its file would name it.</summary>
    public static readonly NamespacedId Id = new("sample:ruled-001");

    /// <summary>A registry that knows <see cref="RuleDef"/> and nothing else.</summary>
    public static DefTypeRegistry Registered()
    {
        var registry = new DefTypeRegistry();
        registry.Add<RuleDef>(Type, ThingDefs.Default);
        return registry;
    }

    /// <summary>The first def of a file, bound as the rule-bearing def type.</summary>
    public static BoundDef? Bind(string text, ICollection<ContentError> faults) =>
        Registered().Binder().BindOne(
            Type, Id, new WrittenFields(ContentFiles.ReadWithoutFault(text).Root.Child(0)), faults);
}
