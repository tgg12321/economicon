// SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Economicon.Analyzers;

/// <summary>
/// The search for floating point in one source document, for ECON0100. It walks the document from the top
/// down and stops at the outermost thing that is floating point, so each place floating point enters the
/// assembly is reported once: a declaration carries the error for everything written inside it, and a read of
/// something this assembly declared carries none, because its declaration already does.
/// </summary>
internal sealed class FloatingPointInSource
{
    // What a message calls the member a floating-point value came from: the member's name with the type it
    // is on, and nothing else - "double.Epsilon", not the member's own type in front of it.
    private static readonly SymbolDisplayFormat MemberName = new(
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypes,
        memberOptions: SymbolDisplayMemberOptions.IncludeContainingType,
        miscellaneousOptions: SymbolDisplayMiscellaneousOptions.UseSpecialTypes);

    private readonly SemanticModelAnalysisContext _document;
    private readonly FloatingPointType _floating;
    private readonly DiagnosticDescriptor _rule;

    private FloatingPointInSource(
        SemanticModelAnalysisContext document, FloatingPointType floating, DiagnosticDescriptor rule)
    {
        _document = document;
        _floating = floating;
        _rule = rule;
    }

    /// <summary>Reports every place floating point enters <paramref name="document"/>.</summary>
    public static void Report(
        SemanticModelAnalysisContext document, FloatingPointType floating, DiagnosticDescriptor rule) =>
        new FloatingPointInSource(document, floating, rule)
            .Walk(document.SemanticModel.SyntaxTree.GetRoot(document.CancellationToken), explained: false);

    // explained is true inside a declaration whose own type is floating point, where a value converted to
    // that type says nothing the declaration has not said already: `double Rate => 1` is one mistake, not
    // two. It never hides a conversion to a type nothing declared, because a declaration that made one
    // possible is itself reported.
    private void Walk(SyntaxNode node, bool explained)
    {
        // Design section 5: an explicit conversion out to a floating-point type is the presentation boundary,
        // so the conversion's own signature and the arithmetic inside it are where floating point belongs.
        // src/Economicon.Core/Fixed64.Display.cs is that conversion, and it passes by this and nothing else.
        if (this.IsConversionOutForDisplay(node))
        {
            return;
        }

        if (this.ReportedAsDeclaration(node, out var declaredType))
        {
            // Nothing is left to find under a declaration whose own type is floating point, except in a body
            // the declaration does not explain: a method that returns a double can still hold a second
            // mistake, while a field's initializer is only ever the type it was declared as.
            if (declaredType is not null)
            {
                this.WalkChildrenExcept(node, declaredType, explained: true);
            }

            return;
        }

        if (this.ReportedAsExpression(node, explained))
        {
            return;
        }

        this.WalkChildrenExcept(node, skipped: null, explained);
    }

    private void WalkChildrenExcept(SyntaxNode node, SyntaxNode? skipped, bool explained)
    {
        foreach (var child in node.ChildNodes())
        {
            if (child != skipped)
            {
                this.Walk(child, explained);
            }
        }
    }

    // True when the node declares something whose type is floating point. declaredType is the type syntax
    // already reported, for the caller to walk past, or null when the declaration holds nothing else to look
    // at (a variable's initializer, a parameter's default) and the whole of it is reported.
    private bool ReportedAsDeclaration(SyntaxNode node, out TypeSyntax? declaredType)
    {
        declaredType = null;

        switch (node)
        {
            case VariableDeclarationSyntax variables when this.TypeOf(variables.Type) is { } type:
                this.ReportVariables(variables, type);
                return true;
            case ParameterSyntax parameter when this.TypeOf(parameter.Type) is { } type:
                this.Report(
                    parameter.Identifier.GetLocation(),
                    $"The parameter '{parameter.Identifier.ValueText}' is a {FloatingPointType.Name(type)}, "
                    + "which tier L state must not be");
                return true;
            case ForEachStatementSyntax loop when this.TypeOf(loop.Type) is { } type:
                this.Report(
                    loop.Identifier.GetLocation(),
                    $"The loop variable '{loop.Identifier.ValueText}' is a {FloatingPointType.Name(type)}, "
                    + "which tier L state must not be");
                declaredType = loop.Type;
                return true;
            default:
                return this.ReportedAsMember(node, out declaredType);
        }
    }

    private bool ReportedAsMember(SyntaxNode node, out TypeSyntax? declaredType)
    {
        declaredType = null;

        switch (node)
        {
            case PropertyDeclarationSyntax property when this.TypeOf(property.Type) is { } type:
                this.ReportNamed(property.Identifier, "property", type);
                declaredType = property.Type;
                return true;
            case MethodDeclarationSyntax method when this.TypeOf(method.ReturnType) is { } type:
                this.ReportReturn($"'{method.Identifier.ValueText}'", method.Identifier, type);
                declaredType = method.ReturnType;
                return true;
            case DelegateDeclarationSyntax @delegate when this.TypeOf(@delegate.ReturnType) is { } type:
                this.ReportReturn(
                    $"the delegate '{@delegate.Identifier.ValueText}'", @delegate.Identifier, type);
                declaredType = @delegate.ReturnType;
                return true;
            case IndexerDeclarationSyntax indexer when this.TypeOf(indexer.Type) is { } type:
                this.Report(
                    indexer.Type.GetLocation(),
                    $"The indexer's type is a {FloatingPointType.Name(type)}, which tier L state must not be");
                declaredType = indexer.Type;
                return true;
            case ConversionOperatorDeclarationSyntax conversion when this.TypeOf(conversion.Type) is { } type:
                // The explicit one is the presentation boundary and never reaches here. An implicit one lets a
                // double out wherever one is expected, with nothing written at the call site to see.
                this.Report(
                    conversion.Type.GetLocation(),
                    $"The conversion operator to {FloatingPointType.Name(type)} is implicit, which the "
                    + "presentation boundary must not be");
                declaredType = conversion.Type;
                return true;
            case OperatorDeclarationSyntax @operator when this.TypeOf(@operator.ReturnType) is { } type:
                this.ReportReturn(
                    $"'operator {@operator.OperatorToken.ValueText}'", @operator.OperatorToken, type);
                declaredType = @operator.ReturnType;
                return true;
            default:
                return false;
        }
    }

    private void ReportVariables(VariableDeclarationSyntax variables, ITypeSymbol type)
    {
        var kind = variables.Parent switch
        {
            FieldDeclarationSyntax => "field",
            EventFieldDeclarationSyntax => "event",
            _ => "local",
        };

        foreach (var variable in variables.Variables)
        {
            this.ReportNamed(variable.Identifier, kind, type);
        }
    }

    private void ReportNamed(SyntaxToken name, string kind, ITypeSymbol type) =>
        this.Report(
            name.GetLocation(),
            $"The {kind} '{name.ValueText}' is a {FloatingPointType.Name(type)}, "
            + "which tier L state must not be");

    private void ReportReturn(string named, SyntaxToken at, ITypeSymbol type) =>
        this.Report(
            at.GetLocation(),
            $"The return type of {named} is a {FloatingPointType.Name(type)}, which tier L state must not be");

    private bool ReportedAsExpression(SyntaxNode node, bool explained)
    {
        // Parentheses and a plain assignment hold a floating-point value without being one themselves: what
        // they hold is what the error is about.
        if (node is not ExpressionSyntax expression
            || node.IsKind(SyntaxKind.ParenthesizedExpression)
            || node.IsKind(SyntaxKind.SimpleAssignmentExpression))
        {
            return false;
        }

        var found = _document.SemanticModel.GetTypeInfo(expression, _document.CancellationToken);
        if (_floating.Mentions(found.Type))
        {
            // A read of something this assembly declared is not reported: its declaration is. The walk goes
            // on inside it, because a type argument or a literal written there is its own mistake.
            return !this.IsDeclaredHere(expression) && this.ReportExpression(expression, found.Type!);
        }

        if (explained || !_floating.Mentions(found.ConvertedType))
        {
            return false;
        }

        this.Report(
            expression.GetLocation(),
            $"The conversion to {FloatingPointType.Name(found.ConvertedType!)}, which tier L code must not "
            + "hold");

        return true;
    }

    private bool ReportExpression(ExpressionSyntax expression, ITypeSymbol type)
    {
        var name = FloatingPointType.Name(type);
        this.Report(expression.GetLocation(), expression switch
        {
            LiteralExpressionSyntax literal =>
                $"The literal '{literal.Token.Text}' is a {name}, which tier L code must not hold",
            CastExpressionSyntax => $"The conversion to {name}, which tier L code must not hold",
            BinaryExpressionSyntax or PrefixUnaryExpressionSyntax or PostfixUnaryExpressionSyntax
                or AssignmentExpressionSyntax =>
                "Floating-point arithmetic, which tier L code must not hold",
            _ when this.SymbolOf(expression) is ITypeSymbol =>
                $"A {name} is named in {Construct(expression.Parent)}, a construct this rule does not "
                + "classify, which tier L code must not hold",
            MemberAccessExpressionSyntax or InvocationExpressionSyntax or ElementAccessExpressionSyntax
                or SimpleNameSyntax =>
                $"'{this.NameOfSymbol(expression)}' is a {name}, which tier L code must not hold",
            _ => $"A {name} appears in {Construct(expression)}, a construct this rule does not classify, "
                + "which tier L code must not hold",
        });

        return true;
    }

    private bool IsConversionOutForDisplay(SyntaxNode node) =>
        node is ConversionOperatorDeclarationSyntax conversion
        && conversion.ImplicitOrExplicitKeyword.IsKind(SyntaxKind.ExplicitKeyword)
        && this.TypeOf(conversion.Type) is not null;

    private bool IsDeclaredHere(ExpressionSyntax expression)
    {
        var symbol = this.SymbolOf(expression);

        return symbol is ILocalSymbol or IParameterSymbol or IFieldSymbol or IPropertySymbol or IEventSymbol
                or IMethodSymbol
            && SymbolEqualityComparer.Default.Equals(
                symbol.ContainingAssembly, _document.SemanticModel.Compilation.Assembly);
    }

    // The floating-point type the syntax stands for, or null when it is not one. var reads as the type it was
    // inferred to be, which is how `var rate = 1.5;` is a double declaration and not an untyped one.
    private ITypeSymbol? TypeOf(TypeSyntax? type)
    {
        if (type is null)
        {
            return null;
        }

        var found = _document.SemanticModel.GetTypeInfo(type, _document.CancellationToken).Type;

        return _floating.Mentions(found) ? found : null;
    }

    private ISymbol? SymbolOf(ExpressionSyntax expression) =>
        _document.SemanticModel.GetSymbolInfo(expression, _document.CancellationToken).Symbol;

    private string NameOfSymbol(ExpressionSyntax expression) =>
        this.SymbolOf(expression) is { } symbol
            ? symbol.ToDisplayString(MemberName)
            : expression.ToString();

    // What a message calls a construct the rule does not name itself: the compiler's own word for it, as
    // words - "a switch expression", "an object creation expression" - so the error says where to look.
    private static string Construct(SyntaxNode? node)
    {
        if (node is null)
        {
            return "an unnamed construct";
        }

        var kind = node.Kind().ToString();
        var words = string.Concat(kind.Select(Spaced)).Trim().ToLowerInvariant();

        return $"{(IsVowel(words[0]) ? "an" : "a")} {words}";
    }

    private static string Spaced(char letter) => char.IsUpper(letter) ? $" {letter}" : $"{letter}";

    private static bool IsVowel(char letter) => "aeiou".IndexOf(letter) >= 0;

    private void Report(Location where, string finding) =>
        _document.ReportDiagnostic(Diagnostic.Create(_rule, where, finding));
}
