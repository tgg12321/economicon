// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Reflection;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// Checks the seven fixed-size numerics families against the .NET API, without building a fixture.
/// The reference XML supplies the initial signatures; reflection keeps every overload checked on net10.0.
/// Arithmetic reductions are conservatively banned until their ordering is proved across CPUs.
/// </summary>
public class SimBannedNumericsTests
{
    private const string VectorBans =
        "Cos Exp Hypot Log Log2 Sin SinCos DegreesToRadians RadiansToDegrees FusedMultiplyAdd "
        + "MultiplyAddEstimate ClampNative MaxNative MinNative Lerp Normalize Length Distance "
        + "DistanceSquared LengthSquared Dot Sum Transform";

    // These are component operations, comparisons, bit operations, or data movement. Cross uses
    // explicit products and subtraction for Vector2/3; Vector4.Cross uses MultiplyAddEstimate.
    // SquareRoot is correctly rounded.
    // Hashing and text formatting are outside this arithmetic policy; their separate sim rules apply.
    private const string VectorKeeps =
        "Abs Add All AllWhereAllBitsSet AndNot Any AnyWhereAllBitsSet BitwiseAnd BitwiseOr Clamp "
        + "ConditionalSelect CopySign CopyTo Count CountWhereAllBitsSet Create CreateScalar CreateScalarUnsafe "
        + "Divide Equals EqualsAll EqualsAny GetHashCode GreaterThan GreaterThanAll GreaterThanAny "
        + "GreaterThanOrEqual GreaterThanOrEqualAll GreaterThanOrEqualAny IndexOf IndexOfWhereAllBitsSet "
        + "IsEvenInteger IsFinite IsInfinity IsInteger IsNaN IsNegative IsNegativeInfinity IsNormal "
        + "IsOddInteger IsPositive IsPositiveInfinity IsSubnormal IsZero LastIndexOf LastIndexOfWhereAllBitsSet "
        + "LessThan LessThanAll LessThanAny LessThanOrEqual LessThanOrEqualAll LessThanOrEqualAny "
        + "Load LoadAligned LoadAlignedNonTemporal LoadUnsafe Max MaxMagnitude MaxMagnitudeNumber MaxNumber "
        + "Min MinMagnitude MinMagnitudeNumber MinNumber Multiply Negate None NoneWhereAllBitsSet "
        + "OnesComplement op_Addition op_BitwiseAnd op_BitwiseOr op_Division op_Equality op_ExclusiveOr "
        + "op_Inequality op_LeftShift op_Multiply op_OnesComplement op_RightShift op_Subtraction "
        + "op_UnaryNegation op_UnaryPlus op_UnsignedRightShift Round Shuffle SquareRoot Subtract ToString "
        + "Truncate TryCopyTo Xor";

    private static readonly string[] Lines = File.ReadAllLines(
        Path.Combine(Worktree.Root, "quality", "BannedSymbols.Sim.txt"));

    [TestCaseSource(nameof(NumericsTypes))]
    public void EveryNumericsBan_ResolvesToAPublicMember(
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicMethods)] Type type)
    {
        var prefix = $"M:{type.FullName}.";
        var ids = MethodsOf(type).Select(DocumentationId).ToHashSet(StringComparer.Ordinal);
        var lines = Lines.Where(line => line.StartsWith(prefix, StringComparison.Ordinal)).ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(lines, Is.Not.Empty);
            Assert.That(lines.Select(SymbolOf).Where(id => !ids.Contains(id)), Is.Empty,
                "An unresolved documentation ID silently bans nothing.");
            Assert.That(lines.Select(SymbolOf).Distinct(StringComparer.Ordinal).Count(), Is.EqualTo(lines.Length));
            Assert.That(lines.Where(line => !line.Contains("FMath", StringComparison.Ordinal)), Is.Empty);
        });
    }

    [TestCaseSource(nameof(Families))]
    public void EveryPublicMethod_IsDeliberatelyBannedOrKeptIncludingEveryOverload(
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicMethods)] Type type,
        string bannedNames, string keptNames)
    {
        var bans = Lines.Where(line => line.StartsWith($"M:{type.FullName}.", StringComparison.Ordinal))
            .Select(SymbolOf).ToHashSet(StringComparer.Ordinal);
        var banned = bannedNames.Split(' ').ToHashSet(StringComparer.Ordinal);
        var kept = keptNames.Split(' ').ToHashSet(StringComparer.Ordinal);
        var methods = MethodsOf(type).ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(methods.Where(method => !banned.Contains(method.Name) && !kept.Contains(method.Name))
                .Select(DocumentationId), Is.Empty, "Classify new public methods explicitly.");
            Assert.That(methods.Where(method => banned.Contains(method.Name) && !IsScalarScaling(method))
                .Select(DocumentationId).Where(id => !bans.Contains(id)), Is.Empty,
                "Every overload and operator route must be stopped.");
            Assert.That(methods.Where(method => kept.Contains(method.Name) || IsScalarScaling(method))
                .Select(DocumentationId).Where(bans.Contains), Is.Empty,
                "Keep the reviewed deterministic operations available.");
            Assert.That(banned.Where(name => !methods.Any(method => string.Equals(method.Name, name, StringComparison.Ordinal))), Is.Empty,
                "A misspelled family name must fail too.");
        });
    }

    private static Type[] NumericsTypes() =>
    [
        typeof(Vector2), typeof(Vector3), typeof(Vector4), typeof(Quaternion),
        typeof(Plane), typeof(Matrix3x2), typeof(Matrix4x4),
    ];

    private static IEnumerable<TestCaseData> Families() =>
    [
        new(typeof(Vector2), VectorBans + " Reflect TransformNormal", VectorKeeps + " Cross"),
        new(typeof(Vector3), VectorBans + " Reflect TransformNormal", VectorKeeps + " Cross"),
        new(typeof(Vector4), VectorBans + " Cross", VectorKeeps),
        new(typeof(Quaternion),
            "CreateFromAxisAngle CreateFromRotationMatrix CreateFromYawPitchRoll Slerp Lerp Multiply op_Multiply Divide op_Division "
            + "Concatenate Dot Inverse Length LengthSquared Normalize",
            "Add Conjugate Create Equals GetHashCode Negate op_Addition op_Equality "
            + "op_Inequality op_Subtraction op_UnaryNegation Subtract ToString"),
        new(typeof(Plane), "CreateFromVertices Dot DotCoordinate DotNormal Normalize Transform",
            "Create Equals GetHashCode op_Equality op_Inequality ToString"),
        new(typeof(Matrix3x2), "CreateRotation CreateSkew Lerp",
            "Add Create CreateScale CreateTranslation Equals GetDeterminant GetElement GetHashCode GetRow "
            + "Invert Multiply Negate op_Addition op_Equality op_Inequality op_Multiply op_Subtraction "
            + "op_UnaryNegation Subtract ToString WithElement WithRow"),
        new(typeof(Matrix4x4),
            "CreateFromAxisAngle CreateFromYawPitchRoll CreateRotationX CreateRotationY CreateRotationZ "
            + "CreatePerspectiveFieldOfView CreatePerspectiveFieldOfViewLeftHanded Lerp Invert Multiply "
            + "op_Multiply CreateReflection CreateShadow CreateBillboard CreateBillboardLeftHanded "
            + "CreateConstrainedBillboard CreateConstrainedBillboardLeftHanded CreateLookAt CreateLookAtLeftHanded "
            + "CreateLookTo CreateLookToLeftHanded CreateWorld Decompose",
            "Add Create CreateFromQuaternion CreateOrthographic CreateOrthographicLeftHanded "
            + "CreateOrthographicOffCenter CreateOrthographicOffCenterLeftHanded CreatePerspective "
            + "CreatePerspectiveLeftHanded CreatePerspectiveOffCenter CreatePerspectiveOffCenterLeftHanded "
            + "CreateScale CreateTranslation CreateViewport CreateViewportLeftHanded Equals GetDeterminant "
            + "GetElement GetHashCode GetRow Negate op_Addition op_Equality op_Inequality op_Subtraction "
            + "op_UnaryNegation Subtract ToString Transform Transpose WithElement WithRow"),
    ];

    private static IEnumerable<MethodInfo> MethodsOf(
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicMethods)] Type type) =>
        type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(method => !method.IsSpecialName || method.Name.StartsWith("op_", StringComparison.Ordinal));

    // The named Multiply overload family is banned in full, matching the existing all-overloads gate.
    // The scalar operator remains available: a single product neither reduces nor conditionally fuses.
    private static bool IsScalarScaling(MethodInfo method) =>
        string.Equals(method.Name, "op_Multiply", StringComparison.Ordinal)
        && method.GetParameters().Any(parameter => parameter.ParameterType == typeof(float));

    private static string SymbolOf(string line) => line[..line.IndexOf(';', StringComparison.Ordinal)];

    private static string DocumentationId(MethodInfo method)
    {
        var parameters = method.GetParameters();
        return $"M:{method.DeclaringType!.FullName}.{method.Name}"
            + (parameters.Length == 0 ? "" : $"({string.Join(",", parameters.Select(parameter => TypeId(parameter.ParameterType)))})");
    }

    private static string TypeId(Type type)
    {
        if (type.IsByRef)
        {
            return TypeId(type.GetElementType()!) + "@";
        }

        if (type.IsPointer)
        {
            return TypeId(type.GetElementType()!) + "*";
        }

        if (type.IsArray)
        {
            return TypeId(type.GetElementType()!) + "[]";
        }

        if (type.IsGenericType)
        {
            var name = type.GetGenericTypeDefinition().FullName!;
            return name[..name.IndexOf('`', StringComparison.Ordinal)]
                + $"{{{string.Join(",", type.GetGenericArguments().Select(TypeId))}}}";
        }

        return type.FullName!;
    }
}
