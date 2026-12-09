// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Economicon.Analyzers;

/// <summary>
/// What ECON0101 makes of one operation: the places where the order a hash table happens to hold its items
/// in reaches the program, and in what words. There are four of them - a <c>foreach</c>, a call that walks
/// through the collection for the caller (every LINQ operator, and a constructor that copies one), a spread
/// into a collection expression, and the collection handed on as a plain sequence. Looking a key up, adding,
/// removing and counting are not among them: none of them depends on the order.
/// </summary>
internal static class UnorderedEnumeration
{
    private const string AnEnumeratorByHand = "GetEnumerator";

    /// <summary>
    /// What <paramref name="operation"/> does with an unordered collection, in the words of a report, with
    /// the place to point at. Empty when it does nothing of the kind.
    /// </summary>
    public static List<(string What, Location Where)> FindingsIn(
        IOperation operation, UnorderedCollections collections) => operation switch
        {
            IForEachLoopOperation loop => Walked(loop.Collection, collections, "is enumerated"),
            ISpreadOperation spread => Walked(spread.Operand, collections, "is spread into a collection"),
            IInvocationOperation call => InACall(call, collections),
            IObjectCreationOperation made =>
                HandedToACallThatWalksIt(made.Arguments, Named(made.Type), collections),
            IReturnOperation { ReturnedValue: { } returned } => HandedOn(returned, collections),
            ISimpleAssignmentOperation assignment => HandedOn(assignment.Value, collections),
            IVariableDeclaratorOperation { Initializer.Value: { } initial } => HandedOn(initial, collections),
            ISymbolInitializerOperation initializer => HandedOn(initializer.Value, collections),
            _ => [],
        };

    private static List<(string What, Location Where)> InACall(
        IInvocationOperation call, UnorderedCollections collections)
    {
        var walksItForTheCaller = TheReceiverItWalks(call, collections);

        return walksItForTheCaller.Count > 0
            ? walksItForTheCaller
            : HandedToACallThatWalksIt(call.Arguments, $"'{call.TargetMethod.Name}'", collections);
    }

    // A call on the collection itself that hands its order out: its enumerator, asked for by hand, and a
    // member that copies the collection into a sequence of its own in whatever order it walks it in
    // (ConcurrentDictionary.ToArray).
    private static List<(string What, Location Where)> TheReceiverItWalks(
        IInvocationOperation call, UnorderedCollections collections)
    {
        var receiver = call.Instance;
        var phrase = receiver is null ? null : Describe(receiver, collections);

        if (phrase is null)
        {
            return [];
        }

        var byHand = string.Equals(call.TargetMethod.Name, AnEnumeratorByHand, StringComparison.Ordinal);
        var copied = call.TargetMethod.ReturnType is IArrayTypeSymbol
            || collections.IsAPlainSequence(call.TargetMethod.ReturnType);

        return (byHand, copied) switch
        {
            (true, _) => [(Sentence(phrase, "is asked for its enumerator"), call.Syntax.GetLocation())],
            (_, true) =>
            [
                (Sentence(phrase, $"is copied by '{call.TargetMethod.Name}' in its own order"),
                    call.Syntax.GetLocation()),
            ],
            _ => [],
        };
    }

    private static List<(string What, Location Where)> HandedToACallThatWalksIt(
        ImmutableArray<IArgumentOperation> arguments, string called, UnorderedCollections collections)
    {
        List<(string What, Location Where)> findings = [];

        foreach (var argument in arguments)
        {
            var phrase = collections.IsAPlainSequence(argument.Parameter?.Type)
                ? Describe(argument.Value, collections)
                : null;

            if (phrase is not null)
            {
                findings.Add((
                    Sentence(phrase, $"is handed to {called} to be enumerated"),
                    argument.Value.Syntax.GetLocation()));
            }
        }

        return findings;
    }

    // The collection leaving the type that names it: returned, assigned or stored as a plain sequence, whose
    // reader cannot know it is walking a hash table.
    private static List<(string What, Location Where)> HandedOn(
        IOperation expression, UnorderedCollections collections)
    {
        var became = expression.SemanticModel?.GetTypeInfo(expression.Syntax).ConvertedType;
        var phrase = collections.IsAPlainSequence(became) ? Describe(expression, collections) : null;

        return phrase is null
            ? []
            :
            [
                (Sentence(phrase, $"is handed on as {Named(became)} to be enumerated"),
                    expression.Syntax.GetLocation()),
            ];
    }

    private static List<(string What, Location Where)> Walked(
        IOperation collection, UnorderedCollections collections, string verb)
    {
        var phrase = Describe(collection, collections);

        return phrase is null ? [] : [(Sentence(phrase, verb), collection.Syntax.GetLocation())];
    }

    // What the expression is, as a report should name it. A view onto a collection (Keys, Values) is named by
    // the member it was read from, because the view's own type says nothing useful: ConcurrentDictionary.Keys
    // is an ICollection, which is where its order would otherwise disappear.
    private static string? Describe(IOperation expression, UnorderedCollections collections)
    {
        var bare = Bare(expression);

        if (bare is IMemberReferenceOperation member
            && collections.PromiseNoOrderFor(member.Member.ContainingType)
            && collections.CanBeWalkedThrough(member.Type))
        {
            return $"the {member.Member.Name} collection of a {Named(member.Member.ContainingType)}";
        }

        return collections.PromiseNoOrderFor(bare.Type) ? $"a {Named(bare.Type)}" : null;
    }

    // The compiler wraps a collection in a conversion wherever it is used as something else, and parentheses
    // are their own operation; neither changes what is being walked through.
    private static IOperation Bare(IOperation expression) => expression switch
    {
        IConversionOperation conversion => Bare(conversion.Operand),
        IParenthesizedOperation parenthesized => Bare(parenthesized.Operand),
        _ => expression,
    };

    private static string Named(ITypeSymbol? type) =>
        type?.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat) ?? "a collection";

    private static string Sentence(string phrase, string verb) =>
        $"{char.ToUpperInvariant(phrase[0])}{phrase.Substring(1)} {verb}";
}
