// SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.CodeAnalysis;

namespace Economicon.Analyzers;

/// <summary>
/// The collection types ECON0101 asks about, found once per compilation because finding a type by name reads
/// metadata. A type is in the list when the framework promises no order for it: a hash table's order is
/// "undefined" (<c>Dictionary</c>), its elements are "in no particular order" (<c>HashSet</c>), or the
/// documentation says nothing at all about order, which is the same promise. The sorted collections are left
/// out: they document the order they keep. Also here is the other side of the question, whether a value is
/// being handed on as a plain sequence, which is how an unordered collection leaves the type that names it.
/// </summary>
internal sealed class UnorderedCollections
{
    // The hash-keyed families of the framework, by metadata name. The generic interfaces are in the list
    // because a value whose static type is one of them promises no order either, whatever it holds; the
    // sorted collections stay out, so SortedDictionary passed as IDictionary is reported where it is read as
    // an unordered thing rather than where it is a sorted one.
    private static readonly string[] PromiseNoOrder =
    [
        "System.Collections.Generic.Dictionary`2",
        "System.Collections.Generic.HashSet`1",
        "System.Collections.Generic.IDictionary`2",
        "System.Collections.Generic.IReadOnlyDictionary`2",
        "System.Collections.Generic.ISet`1",
        "System.Collections.Generic.IReadOnlySet`1",
        "System.Collections.Concurrent.ConcurrentDictionary`2",
        "System.Collections.Immutable.ImmutableDictionary`2",
        "System.Collections.Immutable.ImmutableHashSet`1",
        "System.Collections.Frozen.FrozenDictionary`2",
        "System.Collections.Frozen.FrozenSet`1",
        "System.Collections.Hashtable",
        "System.Collections.IDictionary",
    ];

    // What a collection becomes when it is handed on as something to walk through rather than to look up in.
    // Every one of them is an order the caller cannot know, so handing an unordered collection to one is the
    // same enumeration one step removed.
    private static readonly string[] PlainSequences =
    [
        "System.Collections.Generic.IEnumerable`1",
        "System.Collections.Generic.ICollection`1",
        "System.Collections.Generic.IReadOnlyCollection`1",
        "System.Collections.IEnumerable",
        "System.Collections.ICollection",
    ];

    private readonly INamedTypeSymbol[] _unordered;
    private readonly INamedTypeSymbol[] _sequences;
    private readonly INamedTypeSymbol? _enumerable;

    private UnorderedCollections(Compilation compilation)
    {
        _unordered = Resolved(compilation, PromiseNoOrder);
        _sequences = Resolved(compilation, PlainSequences);
        _enumerable = compilation.GetTypeByMetadataName("System.Collections.IEnumerable");
    }

    /// <summary>The types as <paramref name="compilation"/> resolves them.</summary>
    public static UnorderedCollections In(Compilation compilation) => new(compilation);

    /// <summary>
    /// True when the framework promises no order for <paramref name="type"/>: one of the hash-keyed families,
    /// a type derived from one, or a view or enumerator nested in one (<c>Dictionary.KeyCollection</c>).
    /// </summary>
    public bool PromiseNoOrderFor(ITypeSymbol? type)
    {
        for (var walked = type; walked is not null; walked = walked.BaseType)
        {
            if (IsOneOfTheFamilies(walked) || IsOneOfTheFamilies(walked.ContainingType))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// True when <paramref name="type"/> is a sequence to walk through and nothing more, so a collection
    /// handed on as one has handed on its order with it.
    /// </summary>
    public bool IsAPlainSequence(ITypeSymbol? type) =>
        type is not null
        && _sequences.Any(sequence => SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, sequence));

    /// <summary>True when a value of <paramref name="type"/> can be walked through at all.</summary>
    public bool CanBeWalkedThrough(ITypeSymbol? type) =>
        type is not null
        && _enumerable is not null
        && (SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, _enumerable)
            || type.AllInterfaces.Any(
                implemented => SymbolEqualityComparer.Default.Equals(implemented, _enumerable)));

    private bool IsOneOfTheFamilies(ITypeSymbol? type) =>
        type is not null
        && _unordered.Any(family => SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, family));

    private static INamedTypeSymbol[] Resolved(Compilation compilation, IEnumerable<string> names) =>
        names.Select(compilation.GetTypeByMetadataName).OfType<INamedTypeSymbol>().ToArray();
}
