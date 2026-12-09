// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using Microsoft.CodeAnalysis;

namespace Economicon.Analyzers;

/// <summary>
/// What ECON0100 counts as floating point: the IEEE-754 binary types wherever one is named - on its own, as
/// an array's element, a pointer's target or a type argument, so <c>double[]</c>, <c>List&lt;double&gt;</c>
/// and <c>double?</c> are all floating-point state - and any type that holds one in its fields without
/// naming it, which is what <c>System.Numerics.Vector3</c>, a type that inherits float state and a game's
/// own struct are.
/// </summary>
internal sealed class FloatingPointType
{
    // Half is binary16 and carries the same hazard as float and double, so leaving it out would be a hole the
    // rule cannot see rather than a boundary it reports. decimal is not one of these: its arithmetic is
    // base-10 and specified by the language, which is why src/Economicon.Core/ChromeTrace.cs uses one to
    // scale a tick count without a float.
    private const string BinaryHalf = "System.Half";

    // The framework's value types that carry floating point where the walk cannot read it. A reference
    // assembly strips a struct's private fields - measured this session: the targeting pack leaves
    // System.Numerics.Complex as one private int named _dummyPrimitive, and the compiler's own reference
    // assembly of Economicon.Core leaves Fixed64 with no fields at all - so for these the name is the only
    // thing left to go by. NFloat is the worst of them: it is a float on a 32-bit machine and a double on a
    // 64-bit one, so even its width differs between machines.
    private static readonly string[] HiddenFloatBearing =
    [
        "System.Numerics.Complex",
        "System.Runtime.InteropServices.NFloat",
        "System.Drawing.PointF",
        "System.Drawing.SizeF",
        "System.Drawing.RectangleF",
    ];

    // How many types deep the walk reads a field's type. Nothing in the engine comes near it - Fixed64 is one
    // long, one deep - it bounds what the rule costs a build, and a type nested deeper is reported as one the
    // rule cannot see inside rather than taken as holding nothing.
    private const int Deepest = 8;

    private readonly INamedTypeSymbol? _half;
    private readonly INamedTypeSymbol[] _hidden;

    // One answer per type, because a type is asked about once per declaration and once per expression of it,
    // and Fixed64 alone is thousands of those in one build. The rule runs on as many threads as the compiler
    // has, so this is shared between them.
    private readonly ConcurrentDictionary<ITypeSymbol, string?> _described =
        new(SymbolEqualityComparer.Default);

    private FloatingPointType(INamedTypeSymbol? half, INamedTypeSymbol[] hidden)
    {
        _half = half;
        _hidden = hidden;
    }

    /// <summary>The floating-point types as the compilation being analysed knows them.</summary>
    public static FloatingPointType In(Compilation compilation) =>
        new(
            compilation.GetTypeByMetadataName(BinaryHalf),
            [.. HiddenFloatBearing.Select(compilation.GetTypeByMetadataName).OfType<INamedTypeSymbol>()]);

    /// <summary>
    /// What a message calls the floating point <paramref name="type"/> is or holds, or null when it holds
    /// none: <c>double</c>, <c>Vector3, which holds floating point in Vector3.X</c>, or a type the rule
    /// cannot read the inside of.
    /// </summary>
    public string? Describe(ITypeSymbol? type) =>
        type is null ? null : _described.GetOrAdd(type, this.Description);

    /// <summary>Whether <paramref name="type"/> is a floating-point type or is written in terms of one.</summary>
    public bool Mentions(ITypeSymbol? type) => type switch
    {
        IArrayTypeSymbol array => this.Mentions(array.ElementType),
        IPointerTypeSymbol pointer => this.Mentions(pointer.PointedAtType),
        INamedTypeSymbol named => this.IsOne(named) || named.TypeArguments.Any(this.Mentions),
        _ => false,
    };

    /// <summary>The type as a message should say it: <c>double</c>, <c>double[]</c>, <c>List&lt;double&gt;</c>.</summary>
    public static string Name(ITypeSymbol type) =>
        type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);

    private string? Description(ITypeSymbol type)
    {
        if (this.Mentions(type))
        {
            return Name(type);
        }

        return this.HeldIn(type, depth: 0, Walked()) switch
        {
            Held.CannotSee => $"{Name(type)}, a type this rule cannot see inside",
            Held.Some when this.FirstFieldHolding(type) is { } field =>
                $"{Name(type)}, which holds floating point in {field.ContainingType.Name}.{field.Name}",
            Held.Some => $"{Name(type)}, which holds floating point",
            _ => null,
        };
    }

    private Held HeldIn(ITypeSymbol? type, int depth, HashSet<ITypeSymbol> walked)
    {
        // Source the compiler could not bind says nothing about determinism, and an error of its own already
        // says what is wrong with it.
        if (type is null || type.TypeKind == TypeKind.Error)
        {
            return Held.None;
        }

        if (this.Mentions(type) || this.IsHiddenFloatBearing(type))
        {
            return Held.Some;
        }

        // dynamic is whatever it turns out to be when the game runs, so the rule has nothing to read.
        if (type.TypeKind == TypeKind.Dynamic || depth > Deepest)
        {
            return Held.CannotSee;
        }

        if (type is IArrayTypeSymbol array)
        {
            return this.HeldIn(array.ElementType, depth + 1, walked);
        }

        if (type is IPointerTypeSymbol pointer)
        {
            return this.HeldIn(pointer.PointedAtType, depth + 1, walked);
        }

        return this.HeldInWhatItIsMadeOf(type, depth, walked);
    }

    private Held HeldInWhatItIsMadeOf(ITypeSymbol type, int depth, HashSet<ITypeSymbol> walked)
    {
        // What a collection or a tuple holds is state the holder carries, exactly as List<double> is.
        if (type is INamedTypeSymbol named)
        {
            foreach (var argument in named.TypeArguments)
            {
                var held = this.HeldIn(argument, depth + 1, walked);
                if (held != Held.None)
                {
                    return held;
                }
            }
        }

        // A struct cannot contain itself (CS0523) and a field of a class is not followed, so the walked set
        // is only there to keep a malformed assembly from turning a cycle into a stack overflow.
        if (!ReadsFieldsOf(type, depth) || !walked.Add(type))
        {
            return Held.None;
        }

        foreach (var field in InstanceFields(type))
        {
            var held = this.HeldIn(field.Type, depth + 1, walked);
            if (held != Held.None)
            {
                return held;
            }
        }

        return Held.None;
    }

    // Whose fields the walk reads. A value type carries its state inside itself, so its fields are the whole
    // of it, however deeply they nest. A reference type is read only where it was declared: a field of one
    // holds a reference rather than the state itself, and a floating-point field of a class a tier L
    // assembly compiles is reported where that field is declared. A type that carries its own value (a
    // number, a string) and an enum, an interface, a delegate or a type parameter have no fields to read;
    // a value of one of those still has to come from a declaration this rule reads the type of.
    private static bool ReadsFieldsOf(ITypeSymbol type, int depth) =>
        type.TypeKind is TypeKind.Struct or TypeKind.Class
        && type.SpecialType == SpecialType.None
        && (type.IsValueType || depth == 0);

    // A type's own instance fields and the ones it inherits: floating point on a base type is state the
    // derived type carries just the same. An auto-property's backing field is one of these, which is how a
    // property that holds floating point is found.
    private static IEnumerable<IFieldSymbol> InstanceFields(ITypeSymbol type)
    {
        for (ITypeSymbol? at = type; at is not null; at = at.BaseType)
        {
            foreach (var member in at.GetMembers())
            {
                if (member is IFieldSymbol { IsStatic: false, IsConst: false } field)
                {
                    yield return field;
                }
            }
        }
    }

    // The field a message names, which is the first one the walk found floating point in. A type whose
    // floating point is hidden from the build has none to name, and the message then says only that it
    // holds some.
    private IFieldSymbol? FirstFieldHolding(ITypeSymbol type) =>
        ReadsFieldsOf(type, depth: 0)
            ? InstanceFields(type)
                .FirstOrDefault(field => this.HeldIn(field.Type, depth: 1, Walked()) != Held.None)
            : null;

    private bool IsHiddenFloatBearing(ITypeSymbol type) =>
        _hidden.Any(known => SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, known));

    private bool IsOne(INamedTypeSymbol type) =>
        type.SpecialType is SpecialType.System_Single or SpecialType.System_Double
        || SymbolEqualityComparer.Default.Equals(type, _half);

    private static HashSet<ITypeSymbol> Walked() => new(SymbolEqualityComparer.Default);

    // What one walk of a type found: nothing, floating point somewhere inside, or a type the walk could not
    // read, which is reported rather than taken as holding nothing.
    private enum Held
    {
        None,
        Some,
        CannotSee,
    }
}
