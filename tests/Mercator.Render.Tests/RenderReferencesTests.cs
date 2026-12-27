// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Mercator.Render.Tests;

public class RenderReferencesTests
{
    [Test]
    public void MercatorRender_DeclaresAReferenceToMercatorPlatformMercatorCoreAndMercatorContent()
    {
        // What the build resolved for each project the tests run against: a project's own references, those
        // its code does not use yet included.
        using var resolved = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Mercator.Render.Tests.deps.json")));

        var render = resolved.RootElement.GetProperty("targets").EnumerateObject().Single().Value.EnumerateObject()
            .Single(library => library.Name.StartsWith("Mercator.Render/", StringComparison.Ordinal));

        Assert.That(
            string.Join(", ", render.Value.GetProperty("dependencies").EnumerateObject().Select(reference => reference.Name)),
            // Mercator.Platform for the GPU device, Mercator.Core for the structured log the renderer
            // writes its backend, GPU and refused targets to, Mercator.Content for the layered lookup a
            // texture's picture comes out of (PackArt).
            Is.EqualTo("Mercator.Content, Mercator.Core, Mercator.Platform"));
    }
}
