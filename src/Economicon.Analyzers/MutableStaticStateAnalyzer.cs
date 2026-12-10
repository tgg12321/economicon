// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Economicon.Analyzers;

/// <summary>
/// ECON0102, design section 5: simulation code holds no mutable static state. A static is shared by every
/// world in the process and outlives a run, so a tick that reads one can depend on what ran before it, and a
/// <c>[ThreadStatic]</c> on which thread did the work. The rule applies to every assembly the tier stamp
/// marks, tier L and tier A alike.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class MutableStaticStateAnalyzer : DiagnosticAnalyzer
{
    /// <summary>The rule's ID, which is what a build prints and what a test asserts on.</summary>
    public const string Id = "ECON0102";

    private const string ThreadStaticAttribute = "System.ThreadStaticAttribute";

    private const string GeneratedCodeAttribute = "System.CodeDom.Compiler.GeneratedCodeAttribute";

    private const string TheWorldHoldsIt = "State belongs to a world: hold it there and pass it in. ";

    private const string SharedByEveryWorld =
        "a static is shared by every world in the process and outlives a run, so what a tick computes can "
        + "depend on what ran before it. " + TheWorldHoldsIt
        + "A table that never changes can be a const, a readonly field of a value type, or an immutable "
        + "collection such as ImmutableArray or FrozenDictionary.";

    private const string ASubscriberListGrows =
        "a static is shared by every world in the process and outlives a run, and a subscriber list is "
        + "replaced every time something subscribes. " + TheWorldHoldsIt
        + "Systems hear what happened through the world, not through a static subscriber list.";

    private const string OnePerThread =
        "each thread gets its own copy, so what a tick computes can depend on which thread did the work. "
        + TheWorldHoldsIt + "Scratch space a thread needs is handed to the work as an argument.";

    private static readonly DiagnosticDescriptor Rule = DeterminismRule.Describe(
        Id,
        "Simulation code holds no mutable static state",
        "{0}, which a tier {1} simulation assembly must not have: {2}");

    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Rule];

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        // The rule holds no state between callbacks, so it may run on as many threads as the compiler has.
        // Both calls are written here in every rule rather than in one shared place: the analyzer rules
        // RS1026 and RS1025 look for them in Initialize itself.
        context.EnableConcurrentExecution();

        // Source a tool wrote is held to the rule too: a static a generator writes is as shared as one a
        // person typed. The one exception is a whole type a generator outside the engine declares, which
        // ReportFields and ReportProperty pass over: see TheToolsOwnType.
        context.ConfigureGeneratedCodeAnalysis(
            GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics);

        // The tier and the types the rule asks about are found once per compilation, and a project that sets
        // no tier is left alone without visiting its syntax at all.
        context.RegisterCompilationStartAction(start =>
        {
            var tier = SimTierOfAssembly.Of(start.Compilation);
            if (tier is null)
            {
                return;
            }

            var state = new StaticsOfOneCompilation(
                tier,
                UnchangeableTypes.In(start.Compilation),
                start.Compilation.GetTypeByMetadataName(ThreadStaticAttribute),
                start.Compilation.GetTypeByMetadataName(GeneratedCodeAttribute));

            start.RegisterSyntaxNodeAction(node => state.ReportFields(node), SyntaxKind.FieldDeclaration);
            start.RegisterSyntaxNodeAction(
                node => state.ReportProperty(node), SyntaxKind.PropertyDeclaration);
            start.RegisterSyntaxNodeAction(
                node => state.ReportEvents(node),
                SyntaxKind.EventFieldDeclaration,
                SyntaxKind.EventDeclaration);
        });
    }

    // What the rule found and why it cannot stand, which together are the message. Both are strings because
    // the diagnostic's message format is where they are joined. A struct rather than a record, because
    // netstandard2.0, which a compiler extension targets, has no IsExternalInit for a record's setters.
    private readonly struct Finding(string clause, string reason)
    {
        public string Clause => clause;

        public string Reason => reason;
    }

    // The tier and the symbols one compilation resolved, so a field is judged without reading metadata again.
    private sealed class StaticsOfOneCompilation(
        string tier,
        UnchangeableTypes types,
        INamedTypeSymbol? threadStatic,
        INamedTypeSymbol? generatedCode)
    {
        public void ReportFields(SyntaxNodeAnalysisContext context)
        {
            var declaration = (FieldDeclarationSyntax)context.Node;
            foreach (var variable in declaration.Declaration.Variables)
            {
                if (context.SemanticModel.GetDeclaredSymbol(variable, context.CancellationToken)
                    is not IFieldSymbol field)
                {
                    continue;
                }

                if (TheToolsOwnType(field))
                {
                    continue;
                }

                if (WhatIsWrongWith(field) is { } found)
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        Rule, variable.Identifier.GetLocation(), found.Clause, tier, found.Reason));
                }
            }
        }

        public void ReportProperty(SyntaxNodeAnalysisContext context)
        {
            // A static abstract member is a contract a type must meet rather than state of its own, which
            // is how the framework's generic maths interfaces are written.
            var declaration = (PropertyDeclarationSyntax)context.Node;
            if (context.SemanticModel.GetDeclaredSymbol(declaration, context.CancellationToken)
                is not IPropertySymbol { IsStatic: true, IsAbstract: false } property
                || TheToolsOwnType(property))
            {
                return;
            }

            if (WhatIsWrongWith(property, declaration) is { } found)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Rule, declaration.Identifier.GetLocation(), found.Clause, tier, found.Reason));
            }
        }

        public void ReportEvents(SyntaxNodeAnalysisContext context)
        {
            // An event's subscriber list is replaced every time something subscribes, whatever holds it, so
            // the declaration is the whole finding: neither the event's type nor its accessors can make it
            // anything but state.
            if (!IsStatic(context.Node))
            {
                return;
            }

            foreach (var name in EventNames(context.Node))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Rule,
                    name.GetLocation(),
                    $"'{name.ValueText}' is a static event",
                    tier,
                    ASubscriberListGrows));
            }
        }

        // A property that computes its answer holds nothing; one the compiler gives a field of its own holds
        // whatever its type does, exactly as a field written out by hand.
        private Finding? WhatIsWrongWith(IPropertySymbol property, PropertyDeclarationSyntax declaration)
        {
            if (property.SetMethod is not null)
            {
                return new Finding(
                    $"'{property.Name}' is a static property with a setter", SharedByEveryWorld);
            }

            return IsComputed(declaration) || !types.CanChange(property.Type)
                ? null
                : new Finding(
                    $"'{property.Name}' is a static property of {Named(property.Type)}, "
                    + HowItChanges(property.Type),
                    SharedByEveryWorld);
        }

        private Finding? WhatIsWrongWith(IFieldSymbol field)
        {
            if (field.IsConst || !field.IsStatic)
            {
                return null;
            }

            if (IsThreadStatic(field))
            {
                return new Finding($"'{field.Name}' is a [ThreadStatic] field", OnePerThread);
            }

            if (!field.IsReadOnly)
            {
                return new Finding(
                    $"'{field.Name}' is a static field that can be reassigned", SharedByEveryWorld);
            }

            return types.CanChange(field.Type)
                ? new Finding(
                    $"'{field.Name}' is a static field of {Named(field.Type)}, {HowItChanges(field.Type)}",
                    SharedByEveryWorld)
                : null;
        }

        // A type a generator outside the engine declared, which nobody in the assembly can change: the
        // serializer context System.Text.Json writes for a content pack's def types holds its options, a
        // JsonEncodedText per field name and its own Default, all static, and a mod that brings def types
        // would otherwise have to ship them in a second assembly with no tier stamp
        // (work/m3-defs-binding/questions.md, Q1, answered by the owner). The engine's own generators add
        // members to a type a person declared partial, so the type around them carries no stamp and the rule
        // still reads every static they write.
        private bool TheToolsOwnType(ISymbol member) =>
            generatedCode is not null
            && Enclosing(member.ContainingType).Any(
                type => type.GetAttributes().Any(
                    attribute =>
                        SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, generatedCode)));

        private static IEnumerable<INamedTypeSymbol> Enclosing(INamedTypeSymbol? type)
        {
            for (; type is not null; type = type.ContainingType)
            {
                yield return type;
            }
        }

        private bool IsThreadStatic(IFieldSymbol field) =>
            threadStatic is not null
            && field.GetAttributes().Any(
                attribute => SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, threadStatic));
    }

    // The names an event declaration declares: one for each variable of a field-like event, and the
    // declaration's own for an event written with accessors.
    private static IEnumerable<SyntaxToken> EventNames(SyntaxNode node) => node switch
    {
        EventFieldDeclarationSyntax fields =>
            fields.Declaration.Variables.Select(variable => variable.Identifier),
        EventDeclarationSyntax declared => [declared.Identifier],
        _ => [],
    };

    private static bool IsStatic(SyntaxNode node) =>
        node is MemberDeclarationSyntax member
        && member.Modifiers.Any(SyntaxKind.StaticKeyword)
        && !member.Modifiers.Any(SyntaxKind.AbstractKeyword);

    // A property is computed when it answers with an expression or a body of its own rather than with a
    // field the compiler gave it.
    private static bool IsComputed(PropertyDeclarationSyntax declaration) =>
        declaration.ExpressionBody is not null
        || declaration.AccessorList?.Accessors.Any(
            accessor => accessor.Body is not null || accessor.ExpressionBody is not null) == true;

    // An array is singled out from every other changeable type because what changes is not the field but the
    // elements behind it, which is the case the C# reference warns about and the one a reader misses.
    private static string HowItChanges(ITypeSymbol type) =>
        type is IArrayTypeSymbol
            ? "whose elements can be changed through it"
            : "which can change after it is created";

    private static string Named(ITypeSymbol type) =>
        type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
}
