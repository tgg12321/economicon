// SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using Economicon.Core;

namespace Economicon.Quality.Tests;

/// <summary>
/// The determinism tier a build stamped on an assembly, read out of the file's metadata. Read rather than
/// loaded: a mod built outside the checkout references its own copies of the engine, which the test process
/// must not bring in beside the ones it already holds, and a loaded file cannot be deleted on Windows.
/// </summary>
internal static class TierStamp
{
    private const string StampAttribute = "SimAssemblyAttribute";

    /// <summary>
    /// The tier stamped on the assembly at <paramref name="assemblyFile"/>, or null for a file carrying no
    /// stamp, which is what a presentation assembly is (design section 5).
    /// </summary>
    public static SimTier? Of(string assemblyFile)
    {
        using var file = new PEReader(File.OpenRead(assemblyFile));
        var metadata = file.GetMetadataReader();

        return metadata.GetAssemblyDefinition().GetCustomAttributes()
            .Select(metadata.GetCustomAttribute)
            .Where(attribute => string.Equals(NameOfAttribute(attribute, metadata), StampAttribute, StringComparison.Ordinal))
            .Select(attribute => (SimTier?)TierIn(attribute, metadata))
            .SingleOrDefault();
    }

    // The attribute is defined in Economicon.Core, which a stamped assembly references, so its constructor is
    // a reference to a member of another assembly rather than one of this file's own definitions.
    private static string? NameOfAttribute(CustomAttribute attribute, MetadataReader metadata) =>
        attribute.Constructor.Kind == HandleKind.MemberReference
        && metadata.GetMemberReference((MemberReferenceHandle)attribute.Constructor).Parent is { Kind: HandleKind.TypeReference } parent
            ? metadata.GetString(metadata.GetTypeReference((TypeReferenceHandle)parent).Name)
            : null;

    // A custom attribute's arguments are a blob: a two-byte prolog, then each fixed argument in turn. This
    // attribute takes one, an enum, which is written as its underlying int (ECMA-335 II.23.3).
    private static SimTier TierIn(CustomAttribute attribute, MetadataReader metadata)
    {
        var arguments = metadata.GetBlobReader(attribute.Value);
        _ = arguments.ReadUInt16();
        return (SimTier)arguments.ReadInt32();
    }
}
