// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Content;
using SampleBasePack;

namespace Economicon.Sim.Tests;

/// <summary>
/// A pack written for one test that patches the count of the sample pack's first thing: the smallest edit a
/// mod makes to content a running world reads, and what a reload has to put in use.
/// </summary>
internal sealed class ThingCountPack : IDisposable
{
    private const string PackId = "count";

    private readonly DirectoryInfo _folder;

    private ThingCountPack(DirectoryInfo folder) => _folder = folder;

    /// <summary>Where the pack's files were written, to be opened after the sample pack's own folder.</summary>
    internal string Folder => _folder.FullName;

    /// <summary>A pack patching the first thing's count to <paramref name="count"/>, and nothing else.</summary>
    internal static ThingCountPack Writing(long count)
    {
        var folder = Directory.CreateTempSubdirectory("econ-thing-count-pack");
        File.WriteAllText(
            Path.Combine(folder.FullName, PackManifest.FileName),
            $$"""
            { "id": "{{PackId}}", "version": "1.0.0", "gameVersions": "(,)", "dependencies": ["sample"] }
            """);
        Directory.CreateDirectory(Path.Combine(folder.FullName, "defs"));
        File.WriteAllText(
            Path.Combine(folder.FullName, "defs", "things.json"),
            string.Create(
                CultureInfo.InvariantCulture,
                $$"""
                [{
                  "type": "{{BasePack.ThingType}}",
                  "id": "{{BasePack.FirstThing}}",
                  "patch": { "count": {{count}} }
                }]
                """));
        return new ThingCountPack(folder);
    }

    public void Dispose() => _folder.Delete(recursive: true);
}
