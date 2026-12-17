// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using Microsoft.CodeAnalysis;
using NUnit.Framework;

namespace Economicon.Analyzers.Tests;

/// <summary>
/// quality/BannedSymbols.Sim.txt holds every route around System.Math a simulation assembly could take. The
/// banned-API rule silently ignores a line whose symbol it cannot resolve, and a message is read only by the
/// person who hits it, so these read the list itself against the compiler: every symbol resolves, every
/// overload of a banned function is listed too, nothing is listed twice, every floating-point function is
/// banned or kept on purpose, and no message sends a reader to an FMath function that is not there.
/// SimBannedMathCallTests proves a build actually stops on them.
/// </summary>
public class SimBannedSymbolsTests
{
    /// <summary>
    /// What tier A may still call on double, float and Half (progress.md, T1): a single IEEE 754-2019
    /// operation, a comparison, a bit pattern, or a conversion whose answer is defined on every machine.
    /// </summary>
    private static readonly string[] MembersTierAKeeps =
    [
        "Sqrt", "Abs", "CopySign", "Sign", "Clamp",
        "Min", "Max", "MinNumber", "MaxNumber", "MinMagnitude", "MaxMagnitude",
        "MinMagnitudeNumber", "MaxMagnitudeNumber",
        "Floor", "Ceiling", "Truncate", "Round",
        "ScaleB", "ILogB", "BitIncrement", "BitDecrement", "Ieee754Remainder",
        "IsFinite", "IsNaN", "IsInfinity", "IsPositiveInfinity", "IsNegativeInfinity", "IsNormal",
        "IsSubnormal", "IsInteger", "IsEvenInteger", "IsOddInteger", "IsPow2", "IsRealNumber",
        "IsNegative", "IsPositive",
        "ConvertToInteger", "CreateChecked", "CreateSaturating", "CreateTruncating", "Parse", "TryParse",
    ];

    /// <summary>The bans the list held before tier A had a math library of its own.</summary>
    private static readonly string[] TheBansFromBeforeFloatMath =
    [
        "P:System.DateTime.Now", "P:System.DateTime.UtcNow", "P:System.DateTime.Today",
        "P:System.DateTimeOffset.Now", "P:System.DateTimeOffset.UtcNow",
        "P:System.Environment.TickCount", "P:System.Environment.TickCount64",
        "P:System.Environment.ProcessorCount",
        "T:System.Diagnostics.Stopwatch", "T:System.Random", "M:System.Guid.NewGuid",
        "T:System.Math", "T:System.MathF", "T:System.Numerics.Vector`1",
        "T:System.Threading.Tasks.Parallel", "M:System.Threading.Tasks.Task.Run(System.Action)",
        "T:System.Threading.ThreadLocal`1", "T:System.Console",
    ];

    /// <summary>
    /// The tier A fixture that calls the members this list keeps, which SimBannedMathCallTests builds. It is
    /// read here because the list of kept members is here: a member added to the list and left out of the
    /// fixture would be kept without anything proving a tier A project can still call it.
    /// </summary>
    private static readonly string TheFixtureCallingTheKeptMembers = File.ReadAllText(
        Path.Combine(RepoRoot(), "tests", "Economicon.Quality.Tests", "SimBannedMathCallTests.cs"));

    private static readonly string[] TheLines =
        File.ReadAllLines(Path.Combine(RepoRoot(), "quality", "BannedSymbols.Sim.txt"));

    private static readonly string[] TheBans = [.. TheLines.Where(IsABan)];

    private static readonly string[] TheSymbols = [.. TheBans.Select(SymbolOf)];

    private static readonly Compilation WhatTheCompilerSees = StampedCompilation.Of("", tier: null);

    [Test]
    public void EveryMemberTierAKeeps_IsOneTheFixtureCallsAtBothWidths()
    {
        var uncalled = MembersTierAKeeps.Where(member => !IsCalledAtBothWidths(member));

        Assert.That(uncalled, Is.Empty);
    }

    [Test]
    public void EveryLine_IsACommentOrABannedSymbolWithAMessage()
    {
        var unreadable = TheLines.Where(line => !IsACommentOrBlank(line) && !IsABan(line));

        Assert.That(unreadable, Is.Empty);
    }

    [Test]
    public void NoSymbol_IsBannedTwice()
    {
        var twice = TheSymbols.GroupBy(symbol => symbol, StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key);

        Assert.That(twice, Is.Empty);
    }

    [Test]
    public void TheBansFromBeforeTheMathLibrary_AreAllStillListed()
    {
        Assert.That(TheSymbols, Is.SupersetOf(TheBansFromBeforeFloatMath));
    }

    [Test]
    public void EveryBannedSymbol_IsOneTheCompilerResolves()
    {
        var unresolved = TheSymbols.Where(symbol =>
            DocumentationCommentId.GetSymbolsForDeclarationId(symbol, WhatTheCompilerSees).IsEmpty);

        Assert.That(unresolved, Is.Empty, "A ban that resolves to no symbol stops nothing.");
    }

    [Test]
    public void EveryStaticMethodOfDoubleSingleAndHalf_IsBannedOrAMemberTierAKeeps()
    {
        var unclassified = FloatingPointTypes().SelectMany(UnclassifiedMembersOf);

        Assert.That(unclassified, Is.Empty, "A new floating-point function is banned or kept on purpose.");
    }

    [Test]
    public void EveryBannedFunctionOfDouble_IsBannedOnTheGenericMathInterfaceDeclaringIt()
    {
        var reachable = GenericMathMembersMirroringABan().Where(id => !TheSymbols.Contains(id, StringComparer.Ordinal));

        Assert.That(reachable, Is.Empty, "Generic math calls the same function through the interface.");
    }

    [Test]
    public void EveryOverloadOfABannedMathFunction_IsBannedToo()
    {
        var missed = TypesTheMathBansName().SelectMany(OverloadsLeftOutOf);

        Assert.That(missed, Is.Empty, "A call that picks an overload nobody listed is not stopped.");
    }

    [Test]
    public void EveryMessageNamingAMathFunction_NamesOneFloatMathDeclaresAtThatWidth()
    {
        var functions = FloatMathApi();

        var wrong = TheBans
            .Select(ban => (Function: FunctionNamedIn(ban), Width: WidthWantedBy(ban), Line: ban))
            .Where(named => named.Function is not null)
            .Where(named => !functions.Contains((named.Function!, named.Width)))
            .Select(named => named.Line);

        Assert.That(wrong, Is.Empty, "A replacement the reader cannot call is worse than none.");
    }

    private static bool IsACommentOrBlank(string line) =>
        line.Length == 0 || line.StartsWith("//", StringComparison.Ordinal);

    private static bool IsABan(string line) =>
        !IsACommentOrBlank(line)
        && line.Length > 4
        && line[1] == ':'
        && line[0] is 'M' or 'T' or 'P' or 'N'
        && line.IndexOf(';', StringComparison.Ordinal) > 3
        && !line.EndsWith(';');

    private static string SymbolOf(string line) => line[..line.IndexOf(';', StringComparison.Ordinal)];

    private static string MessageOf(string line) => line[(line.IndexOf(';', StringComparison.Ordinal) + 1)..];

    private static INamedTypeSymbol[] FloatingPointTypes() =>
        [.. TheSpecialFloatingPointTypes
            .Select(WhatTheCompilerSees.GetSpecialType)
            .Append(WhatTheCompilerSees.GetTypeByMetadataName("System.Half")!)];

    private static IEnumerable<string> UnclassifiedMembersOf(INamedTypeSymbol type)
    {
        var banned = BannedMembersOf($"System.{type.Name}");

        return StaticMethodNames(type)
            .Where(name => !banned.Contains(name))
            .Where(name => !MembersTierAKeeps.Contains(name, StringComparer.Ordinal))
            .Select(name => $"{type.Name}.{name}");
    }

    /// <summary>
    /// The overloads of a banned function the list leaves out. A ban names one signature, so a call that
    /// picks any other overload of the same function compiles.
    /// </summary>
    private static IEnumerable<string> OverloadsLeftOutOf(string typeName)
    {
        var banned = BannedMembersOf(typeName);

        return CallableMethodsOf(typeName)
            .Where(method => banned.Contains(method.Name))
            .Select(method => method.GetDocumentationCommentId()!)
            .Where(id => !TheSymbols.Contains(id, StringComparer.Ordinal));
    }

    /// <summary>
    /// The static members of the generic-math interfaces double implements that carry the name of a function
    /// this list bans on double. A tier A method constrained to one of these interfaces reaches the platform
    /// function through the interface, which a ban on double alone does not stop.
    /// </summary>
    private static IEnumerable<string> GenericMathMembersMirroringABan()
    {
        var banned = BannedMembersOf("System.Double");

        return WhatTheCompilerSees.GetSpecialType(SpecialType.System_Double)
            .AllInterfaces
            .Select(contract => contract.OriginalDefinition)
            .SelectMany(contract => contract.GetMembers().OfType<IMethodSymbol>())
            .Where(member => member.IsStatic
                && member.DeclaredAccessibility == Accessibility.Public
                && member.MethodKind == MethodKind.Ordinary
                && banned.Contains(member.Name))
            .Select(member => member.GetDocumentationCommentId()!);
    }

    /// <summary>The names, without parameters, of the members this list bans on a type.</summary>
    private static HashSet<string> BannedMembersOf(string typeName)
    {
        var prefix = $"M:{typeName}.";

        return
        [
            .. TheSymbols
                .Where(symbol => symbol.StartsWith(prefix, StringComparison.Ordinal))
                .Select(symbol => NameWithoutParameters(symbol[prefix.Length..])),
        ];
    }

    /// <summary>
    /// The types the mathematics bans name. Task.Run, banned before this list covered mathematics, is left
    /// out: only one of its overloads is listed, which is a question about that ban and not about these.
    /// </summary>
    private static IEnumerable<string> TypesTheMathBansName() =>
        TheSymbols.Except(TheBansFromBeforeFloatMath, StringComparer.Ordinal)
            .Where(symbol => symbol.StartsWith("M:", StringComparison.Ordinal))
            .Select(TypeNameOf)
            .Distinct(StringComparer.Ordinal);

    /// <summary>
    /// The type a banned member names. A documentation id carries the type's generic arity, which is part of
    /// the name the compiler knows it by, and the method's own arity, which is not.
    /// </summary>
    private static string TypeNameOf(string symbol)
    {
        var member = symbol["M:".Length..];
        var parameters = member.IndexOf('(', StringComparison.Ordinal);
        var name = parameters < 0 ? member : member[..parameters];
        var methodArity = name.IndexOf("``", StringComparison.Ordinal);
        var withoutArity = methodArity < 0 ? name : name[..methodArity];

        return withoutArity[..withoutArity.LastIndexOf('.')];
    }

    /// <summary>
    /// A banned member stripped back to its name: a documentation id carries the parameters, and a generic
    /// method's type-parameter count, neither of which is part of the name the compiler reports.
    /// </summary>
    private static bool IsCalledAtBothWidths(string member) =>
        TheFixtureCallingTheKeptMembers.Contains($"double.{member}", StringComparison.Ordinal)
        && TheFixtureCallingTheKeptMembers.Contains($"float.{member}", StringComparison.Ordinal);

    private static string NameWithoutParameters(string member)
    {
        var parameters = member.AsSpan().IndexOfAny(ParameterMarks);

        return parameters < 0 ? member : member[..parameters];
    }

    private static IEnumerable<IMethodSymbol> CallableMethodsOf(string typeName) =>
        (WhatTheCompilerSees.GetTypeByMetadataName(typeName)
            ?? throw new InvalidOperationException($"A ban names {typeName}, which the compiler cannot find."))
        .GetMembers()
        .OfType<IMethodSymbol>()
        .Where(method => method.DeclaredAccessibility == Accessibility.Public
            && method.MethodKind == MethodKind.Ordinary);

    private static IEnumerable<string> StaticMethodNames(INamedTypeSymbol type) =>
        type.GetMembers()
            .OfType<IMethodSymbol>()
            .Where(method => method.IsStatic
                && method.DeclaredAccessibility == Accessibility.Public
                && method.MethodKind == MethodKind.Ordinary)
            .Select(method => method.Name)
            .Distinct(StringComparer.Ordinal);

    /// <summary>The FMath function a message sends the reader to, or null when it names none.</summary>
    private static string? FunctionNamedIn(string line)
    {
        var message = MessageOf(line);
        var named = message.IndexOf("FMath.", StringComparison.Ordinal);
        if (named < 0)
        {
            return null;
        }

        var name = message[(named + "FMath.".Length)..];
        var end = name.AsSpan().IndexOfAnyExcept(Letters);

        return end < 0 ? name : name[..end];
    }

    /// <summary>
    /// The width the reader of this message is left holding: a message that tells him to widen wants the
    /// double function, and any other sends him to the function at the banned member's own width.
    /// </summary>
    private static string WidthWantedBy(string line) =>
        MessageOf(line).Contains("widen to double", StringComparison.Ordinal)
        || line.StartsWith("M:System.Double.", StringComparison.Ordinal)
            ? "double"
            : "float";

    /// <summary>FMath's declared public API: each function's name and the width it is declared at.</summary>
    private static HashSet<(string Name, string Width)> FloatMathApi()
    {
        var folder = Path.Combine(RepoRoot(), "src", "Economicon.FloatMath");
        const string Prefix = "static Economicon.FloatMath.FMath.";

        return
        [
            .. ThePublicApiFiles
                .SelectMany(file => File.ReadAllLines(Path.Combine(folder, file)))
                .Where(line => line.StartsWith(Prefix, StringComparison.Ordinal))
                .Select(line => line[Prefix.Length..])
                .Select(declaration => (
                    declaration[..declaration.IndexOf('(', StringComparison.Ordinal)],
                    declaration.Contains("(float", StringComparison.Ordinal) ? "float" : "double")),
        ];
    }

    private static string RepoRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Economicon.slnx")))
        {
            folder = folder.Parent;
        }

        return folder?.FullName
            ?? throw new InvalidOperationException($"No Economicon.slnx above {AppContext.BaseDirectory}.");
    }

    private static readonly SpecialType[] TheSpecialFloatingPointTypes =
        [SpecialType.System_Double, SpecialType.System_Single];

    private static readonly string[] ThePublicApiFiles = ["PublicAPI.Shipped.txt", "PublicAPI.Unshipped.txt"];

    private static readonly SearchValues<char> ParameterMarks = SearchValues.Create("(`");

    private static readonly SearchValues<char> Letters =
        SearchValues.Create("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789");
}
