// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;

namespace Economicon.Platform.WindowAndInput.Tests;

/// <summary>
/// A folder pack of binding defs written for one test under the machine's temporary folder, removed on
/// dispose. The defs are written as a modder writes them, and loaded through the two public calls a mod's
/// pack goes through, so what a test sees is what a pack of someone's own would get.
/// </summary>
internal sealed class BindingPack : IDisposable
{
    /// <summary>The pack ID the test pack declares, which every def in it names itself under.</summary>
    public const string Id = "input-test";

    /// <summary>The def type of the pack's own defs that are not bindings.</summary>
    public const string OtherType = Id + ":other";

    private const string Prefix = "economicon-input-binding-tests-";

    private readonly string _folder;

    private BindingPack(string folder) => _folder = folder;

    /// <summary>Writes a pack whose one def file holds <paramref name="defs"/>, a JSON list of defs.</summary>
    public static BindingPack Holding(string defs)
    {
        var folder = Path.Combine(Path.GetTempPath(), $"{Prefix}{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(folder, "defs"));
        File.WriteAllText(
            Path.Combine(folder, PackManifest.FileName),
            $$"""{ "id": "{{Id}}", "version": "1.0.0", "gameVersions": "(,)" }""");
        File.WriteAllText(Path.Combine(folder, "defs", "bindings.json"), defs);
        return new BindingPack(folder);
    }

    /// <summary>
    /// Loads the packs in <paramref name="folders"/> with <paramref name="bindings"/> as the load's own
    /// check, which is how a host attaches the binding table to a load: a def whose device or input names
    /// nothing is a fault of the load. Several folders are several sources of one pack set, so the packs
    /// committed under <c>testmods/packs</c> and a pack written for one test come in the same way, and
    /// nothing here says which of them stands in for a game's own content.
    /// </summary>
    public static ContentLoad Load(InputBindings bindings, params string[] folders)
    {
        var registry = new DefTypeRegistry();
        registry.Add<InputBindingDef>(InputBindings.DefType, BindingDefs.Default);
        registry.Add<OtherDef>(new NamespacedId(OtherType), BindingDefs.Default);
        using var packs = PackSet.Open([.. folders]);
        return ContentLoad.Of(packs, registry, new RuleValueCatalogue([]), bindings.Load);
    }

    /// <summary>Loads this one pack, as <see cref="Load"/> loads any.</summary>
    public ContentLoad LoadInto(InputBindings bindings) => Load(bindings, _folder);

    public void Dispose()
    {
        // A recursive delete cannot be undone, so it runs only on a path this class made: under the
        // machine's temporary folder, named with this class's own prefix (CLAUDE.md, on deleting files).
        var mine = Path.Combine(Path.GetTempPath(), Prefix);
        if (!_folder.StartsWith(mine, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Not deleting '{_folder}': it is not a folder this test made.");
        }

        Directory.Delete(_folder, recursive: true);
    }
}
