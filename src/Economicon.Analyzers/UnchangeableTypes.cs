// SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.CodeAnalysis;

namespace Economicon.Analyzers;

/// <summary>
/// Whether a value of a type can still change after it is created, which is the question ECON0102 asks of
/// every static that is not a constant. <c>readonly</c> fixes the reference and nothing more - "the modifier
/// doesn't prevent the instance data of the field from being modified through the read-only field" - while
/// "a field that is a <c>readonly</c> value type is immutable", because a value type carries its data itself
/// (C# reference, <c>readonly</c>). So a struct is judged by the fields it carries, and a class only by what
/// its own documentation promises.
/// </summary>
internal sealed class UnchangeableTypes
{
    // The namespaces whose types the framework documents as immutable: ImmutableArray "can't be changed once
    // it's created" and the frozen collections are "immutable, read-only". They are answered before a
    // struct's fields are looked at, because ImmutableArray holds the very array it promises never to change.
    // Only the top-level types count: ImmutableDictionary.Builder lives in the same namespace and exists to
    // be changed.
    private static readonly string[] ImmutableFamilies =
    [
        "System.Collections.Immutable",
        "System.Collections.Frozen",
    ];

    private readonly INamedTypeSymbol? _searchValues;

    private UnchangeableTypes(Compilation compilation) =>
        _searchValues = compilation.GetTypeByMetadataName("System.Buffers.SearchValues`1");

    /// <summary>The types as <paramref name="compilation"/> resolves them.</summary>
    public static UnchangeableTypes In(Compilation compilation) => new(compilation);

    /// <summary>
    /// True when a value of <paramref name="type"/> can be changed after it is created, so a static holding
    /// one is state rather than a constant. A type the rule cannot take as unchangeable counts as changeable:
    /// a build check cannot see inside a class another assembly compiled.
    /// </summary>
    public bool CanChange(ITypeSymbol? type) =>
        CanChange(type, new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default));

    private bool CanChange(ITypeSymbol? type, HashSet<ITypeSymbol> walked)
    {
        // Source the compiler could not bind says nothing about determinism, and an error of its own already
        // says what is wrong with it.
        if (type is null || type.TypeKind == TypeKind.Error)
        {
            return false;
        }

        if (CarriesItsValueItself(type.SpecialType) || type.TypeKind == TypeKind.Enum)
        {
            return false;
        }

        if (type is IArrayTypeSymbol || type.TypeKind == TypeKind.Pointer
            || type.TypeKind == TypeKind.FunctionPointer || type.TypeKind == TypeKind.Dynamic)
        {
            return true;
        }

        // A delegate cannot be changed once it is made: combining two returns "a new delegate with an
        // invocation list that concatenates the invocation lists" (Delegate.Combine) rather than changing
        // either. What its target does with state the target holds is that state's own business, and the
        // logging package's generator holds one in a static field of every assembly that declares a log
        // method. A static event, whose subscriber list really is replaced as the run goes on, is reported
        // where it is declared (ECON0102) and not here.
        if (type.TypeKind == TypeKind.Delegate)
        {
            return false;
        }

        if (IsOneOfTheFamilies(type))
        {
            return !IsDocumentedImmutable(type, walked);
        }

        return !type.IsValueType || AFieldCanChange(type, walked);
    }

    // A struct is as unchangeable as the fields it carries: a long cannot change, an array it points at can.
    // A struct cannot contain itself (CS0523), so the walked set is only there to keep a malformed assembly
    // from turning a cycle into a stack overflow inside the compiler.
    private bool AFieldCanChange(ITypeSymbol type, HashSet<ITypeSymbol> walked)
    {
        if (!walked.Add(type))
        {
            return false;
        }

        foreach (var member in type.GetMembers())
        {
            if (member is IFieldSymbol { IsStatic: false, IsConst: false } field
                && CanChange(field.Type, walked))
            {
                return true;
            }
        }

        return false;
    }

    // A documented-immutable collection promises only that it will not change itself: what it holds can
    // still change under it, so an ImmutableArray of dictionaries is as much shared state as a dictionary.
    private bool IsDocumentedImmutable(ITypeSymbol type, HashSet<ITypeSymbol> walked) =>
        IsOneOfTheFamilies(type)
        && type is INamedTypeSymbol family
        && !family.TypeArguments.Any(held => CanChange(held, walked));

    private bool IsOneOfTheFamilies(ITypeSymbol type) =>
        (type is INamedTypeSymbol { ContainingType: null } named
            && Array.IndexOf(ImmutableFamilies, named.ContainingNamespace.ToDisplayString()) >= 0)
        || (_searchValues is not null
            && SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, _searchValues));

    // The types that are their value: a number, a character, a string, or a pointer-sized integer. A string
    // is here because it is immutable; the rest because they hold no reference at all.
    private static bool CarriesItsValueItself(SpecialType special) => special switch
    {
        SpecialType.System_Boolean or SpecialType.System_Char or SpecialType.System_SByte
            or SpecialType.System_Byte or SpecialType.System_Int16 or SpecialType.System_UInt16
            or SpecialType.System_Int32 or SpecialType.System_UInt32 or SpecialType.System_Int64
            or SpecialType.System_UInt64 or SpecialType.System_Decimal or SpecialType.System_Single
            or SpecialType.System_Double or SpecialType.System_String or SpecialType.System_IntPtr
            or SpecialType.System_UIntPtr => true,
        _ => false,
    };
}
