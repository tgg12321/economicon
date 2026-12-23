// SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using NUnit.Framework;

namespace Economicon.Mods.Tests;

/// <summary>
/// How far into a mod's assembly the loader reaches, read from the loader's own compiled code rather than by
/// running it: the modules a mod brings are the ones it declares, so nothing is found by scanning (design
/// section 4.6). A behavioural test cannot prove this on its own - a loader that enumerated every type and
/// then kept only the declared ones would pass those - so this one reads what the loader is able to call.
/// </summary>
[TestFixture]
public sealed class PackCodeReachTests
{
    // Every way the runtime offers to walk an assembly's or a module's types. A loader that calls none of
    // them can only reach the types it was handed, which is the declaration and nothing else.
    private static readonly string[] WalkingAnAssemblysTypes =
    [
        "System.Reflection.Assembly.GetTypes",
        "System.Reflection.Assembly.GetExportedTypes",
        "System.Reflection.Assembly.GetForwardedTypes",
        "System.Reflection.Assembly.get_DefinedTypes",
        "System.Reflection.Assembly.get_ExportedTypes",
        "System.Reflection.Assembly.GetType",
        "System.Reflection.Assembly.GetModule",
        "System.Reflection.Assembly.GetModules",
        "System.Reflection.Assembly.get_Modules",
        "System.Reflection.Assembly.CreateInstance",
        "System.Reflection.Module.GetTypes",
        "System.Reflection.Module.FindTypes",
        "System.Reflection.Module.GetType",
    ];

    [Test]
    public void TheLoader_CanCallNothingThatWalksTheTypesOfAnAssembly()
    {
        var called = MembersEconomiconModsCalls();

        Assert.Multiple(() =>
        {
            // A reader that saw nothing would make the check below pass for the wrong reason, so first show it
            // finds a call the loader certainly makes.
            Assert.That(
                called,
                Does.Contain("System.Runtime.Loader.AssemblyLoadContext.LoadFromStream"),
                "the member references were not read; the check below proves nothing");
            Assert.That(called.Intersect(WalkingAnAssemblysTypes, StringComparer.Ordinal), Is.Empty);
        });
    }

    /// <summary>
    /// Every member outside the assembly that Economicon.Mods names, as Namespace.Type.Member: what its code
    /// is able to call at all.
    /// </summary>
    private static IReadOnlyList<string> MembersEconomiconModsCalls()
    {
        using var file = new PEReader(
            File.OpenRead(Path.Combine(AppContext.BaseDirectory, "Economicon.Mods.dll")));
        var metadata = file.GetMetadataReader();

        return [.. metadata.MemberReferences
            .Select(metadata.GetMemberReference)
            .Where(member => member.Parent.Kind == HandleKind.TypeReference)
            .Select(member =>
                $"{NameOf(metadata, (TypeReferenceHandle)member.Parent)}.{metadata.GetString(member.Name)}")];
    }

    private static string NameOf(MetadataReader metadata, TypeReferenceHandle handle)
    {
        var type = metadata.GetTypeReference(handle);
        var space = metadata.GetString(type.Namespace);
        var name = metadata.GetString(type.Name);
        return space.Length == 0 ? name : $"{space}.{name}";
    }
}
