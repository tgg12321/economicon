// SPDX-License-Identifier: AGPL-3.0-only

using System.Xml.Linq;

namespace Economicon.Quality.Tests;

/// <summary>
/// The projects a project reaches through the ProjectReference items written in project files, read without
/// building. A reference the code never uses still counts, and one behind a condition counts too.
/// </summary>
internal static class ProjectReferences
{
    /// <summary>The names of every project reached from <paramref name="project"/>, itself left out.</summary>
    public static IReadOnlyCollection<string> ReachedFrom(string project)
    {
        var reached = new HashSet<string>(StringComparer.Ordinal);
        Follow(project, reached);
        return [.. reached.Select(path => Path.GetFileNameWithoutExtension(path)).Order(StringComparer.Ordinal)];
    }

    private static void Follow(string project, HashSet<string> reached)
    {
        var folder = Path.GetDirectoryName(project)!;
        var references = XDocument.Load(project).Descendants("ProjectReference")
            .Select(reference => Path.GetFullPath(Path.Combine(folder, reference.Attribute("Include")!.Value)));

        foreach (var reference in references.Where(reached.Add))
        {
            Follow(reference, reached);
        }
    }
}
