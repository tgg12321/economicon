// SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace Economicon.Testing;

/// <summary>
/// The static fields of a built assembly that something could change, for a test that holds an assembly to
/// design section 5: all state belongs to a world, and many worlds run in one process, so a static field that
/// can be assigned, or one holding something whose insides can change, would be shared by every world in the
/// process and would make one world's results depend on another's.
/// </summary>
/// <remarks>
/// The rule this holds an assembly to is the strict one: a static field is a constant, or a readonly number,
/// character, boolean or string. Anything else (an array, a list, an object, a struct of its own) is returned,
/// and whoever has a reason for one says so in the test. Economicon.Analyzers' ECON0102 holds the
/// tier-stamped assemblies to the rule as they compile; an assembly with no tier stamp, such as
/// Economicon.Net, has this check alone.
/// </remarks>
public static class StaticState
{
    // A field signature is a header byte and then the type: 0x06 says "field", and the byte after it is the
    // type's own code (ECMA-335, II.23.2.4 FieldSig and II.23.1.16 ElementType).
    private const byte FieldSignature = 0x06;

    // Boolean through Float64, then String: the codes of the types a readonly field hands out by copy.
    private const byte FirstPrimitive = 0x02;
    private const byte LastPrimitive = 0x0D;
    private const byte StringType = 0x0E;

    /// <summary>
    /// The names of the static fields of <paramref name="assemblyFileName"/>, which is read from the folder
    /// the calling test runs in, that are not one unchanging value. Empty is a pass.
    /// </summary>
    public static IReadOnlyList<string> FieldsThatCouldChange(string assemblyFileName)
    {
        ArgumentException.ThrowIfNullOrEmpty(assemblyFileName);

        using var assembly = new PEReader(
            File.OpenRead(Path.Combine(AppContext.BaseDirectory, assemblyFileName)));
        var metadata = assembly.GetMetadataReader();

        return metadata.FieldDefinitions
            .Select(metadata.GetFieldDefinition)
            .Where(field => field.Attributes.HasFlag(FieldAttributes.Static) && !IsOneUnchangingValue(field, metadata))
            .Select(field => metadata.GetString(field.Name))
            .ToList();
    }

    private static bool IsOneUnchangingValue(FieldDefinition field, MetadataReader metadata)
    {
        if (field.Attributes.HasFlag(FieldAttributes.Literal))
        {
            return true;
        }

        if (!field.Attributes.HasFlag(FieldAttributes.InitOnly))
        {
            return false;
        }

        var signature = metadata.GetBlobBytes(field.Signature);
        return signature.Length == 2
            && signature[0] == FieldSignature
            && (signature[1] is >= FirstPrimitive and <= LastPrimitive || signature[1] == StringType);
    }
}
