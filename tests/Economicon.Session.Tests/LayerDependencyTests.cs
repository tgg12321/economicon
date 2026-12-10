// SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Session.Tests;

/// <summary>
/// The dependency rule of design section 3: an engine assembly may reference only the layers below its own.
/// </summary>
public class LayerDependencyTests
{
    private const string EnginePrefix = "Economicon.";

    // The headless stack, bottom to top (Economicon.Persistence goes between Sim and Net when it exists).
    // Checked here because Economicon.Session, the top, brings every layer into this project's output folder.
    private static readonly string[] HeadlessStack =
        ["Economicon.Core", "Economicon.Content", "Economicon.Sim", "Economicon.Net", "Economicon.Session"];

    [TestCaseSource(nameof(HeadlessStack))]
    public void CompiledReferences_OfAHeadlessStackAssembly_AreOnlyEngineAssembliesBelowIt(string assemblyName)
    {
        // The assembly file the tests run against, read as metadata: what the compiler wrote into it.
        using var assembly = new PEReader(File.OpenRead(Path.Combine(AppContext.BaseDirectory, assemblyName + ".dll")));
        var metadata = assembly.GetMetadataReader();

        var engineReferences = metadata.AssemblyReferences
            .Select(reference => metadata.GetString(metadata.GetAssemblyReference(reference).Name))
            .Where(name => name.StartsWith(EnginePrefix, StringComparison.Ordinal));

        Assert.That(engineReferences, Is.SubsetOf(LayersBelow(assemblyName)));
    }

    // The compiler records only the references the code uses, so an empty layer's project references are
    // invisible in its metadata; the build's resolved dependencies show them all.
    [TestCaseSource(nameof(HeadlessStack))]
    public void DeclaredReferences_OfAHeadlessStackAssembly_AreOnlyEngineAssembliesBelowIt(string assemblyName)
    {
        using var resolved = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Economicon.Session.Tests.deps.json")));
        var library = resolved.RootElement.GetProperty("targets").EnumerateObject().Single().Value.EnumerateObject()
            .Single(candidate => candidate.Name.StartsWith(assemblyName + "/", StringComparison.Ordinal));

        var engineReferences = DependencyNames(library.Value)
            .Where(name => name.StartsWith(EnginePrefix, StringComparison.Ordinal));

        Assert.That(engineReferences, Is.SubsetOf(LayersBelow(assemblyName)));
    }

    private static IEnumerable<string> LayersBelow(string assemblyName) =>
        HeadlessStack.TakeWhile(layer => !string.Equals(layer, assemblyName, StringComparison.Ordinal));

    // A library with no dependencies has no "dependencies" property at all.
    private static List<string> DependencyNames(JsonElement library) =>
        library.TryGetProperty("dependencies", out var dependencies)
            ? dependencies.EnumerateObject().Select(dependency => dependency.Name).ToList()
            : [];
}
