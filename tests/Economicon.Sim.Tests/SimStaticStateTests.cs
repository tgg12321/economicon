// SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

public class SimStaticStateTests
{
    // A field signature is a header byte and then the type: 0x06 says "field", and the byte after it is the
    // type's own code (ECMA-335, II.23.2.4 FieldSig and II.23.1.16 ElementType).
    private const byte FieldSignature = 0x06;

    // Boolean through Float64, then String: the codes of the types a readonly field hands out by copy.
    private const byte FirstPrimitive = 0x02;
    private const byte LastPrimitive = 0x0D;
    private const byte StringType = 0x0E;

    // All state belongs to a World, and many worlds run in one process (the determinism rule): a static field
    // that can be assigned, or one holding something whose insides can change, would be shared by every world
    // in the process and would make one world's results depend on another's. The rule this test holds the
    // assembly to is the strict one - a static field is a constant, or a readonly number, character, boolean
    // or string. Anything else (an array, a list, an object, a struct of its own) fails, and whoever has a
    // reason for one says so here.
    [Test]
    public void EconomiconSim_HoldsNoStaticStateAWorldCouldReachOrChange()
    {
        using var assembly = new PEReader(File.OpenRead(Path.Combine(AppContext.BaseDirectory, "Economicon.Sim.dll")));
        var metadata = assembly.GetMetadataReader();

        var state = metadata.FieldDefinitions
            .Select(metadata.GetFieldDefinition)
            .Where(field => field.Attributes.HasFlag(FieldAttributes.Static) && !IsOneUnchangingValue(field, metadata))
            .Select(field => metadata.GetString(field.Name));

        Assert.That(state, Is.Empty);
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
