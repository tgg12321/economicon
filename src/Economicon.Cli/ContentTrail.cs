// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;
using static System.FormattableString;

// The file a trail is written to, told apart from the world's own hash trail of the same name in the sim.
using HashTrail = Economicon.Core.HashTrail;

namespace Economicon.Cli;

/// <summary>
/// The content trail, the one <c>econ hash-trail content</c> writes: the content fingerprint of the engine's
/// own generated pack, once as that pack alone and once with the mod pack over it, each as one line carrying
/// the number and the three parts it is made of. CI compares the two lines between Windows, Linux, macOS and
/// the native build: a number that comes out differently on one of them means the content a run is made of
/// reads differently there, and the parts beside it say which of the three parts moved.
/// <para>
/// It is the engine's own fixture that is fingerprinted here and not the sample packs, because the fixture is
/// 20,000 defs against the samples' handful and its defs carry every field kind the canonical form writes,
/// which are the shapes at risk between operating systems, CPUs and the build games ship as. It is generated
/// from one fixed seed, so it is the same bytes on every machine. The sample packs are compared too, as the
/// other two lines of the same file, written beside this one by CI (questions.md, A12 and A13).
/// </para>
/// </summary>
internal static class ContentTrail
{
    /// <summary>The trail's name, the word the verb is given and the pack its sections are named in.</summary>
    public const string Name = "content";

    // The generated defs of both packs hold no modifier and no effect, so an empty catalogue is what a load
    // of them takes (ContentLoad.Of).
    private static readonly RuleValueCatalogue NoRuleValues = new([]);

    /// <summary>
    /// The trail's sections: the pack on its own, then the same pack with a mod over it. Both read this
    /// machine's one bench fixture, written the first time anything asks for it.
    /// </summary>
    public static HashTrailSection[] Sections() =>
    [
        new($"{Name}:one-pack", trail => WriteFingerprint(trail, new ContentReadLoad().Sources)),
        new($"{Name}:pack-and-mod", trail => WriteFingerprint(trail, new PatchedContentLoad().Sources)),
    ];

    private static void WriteFingerprint(HashTrail trail, ImmutableArray<string> sources)
    {
        var defTypes = ModuleDefTypes.Of(new ContentReadModule());
        using var packs = PackSet.Open(sources);
        var load = ContentLoad.Of(packs, defTypes, NoRuleValues);
        if (!load.Ok)
        {
            throw new InvalidOperationException(
                $"The trail's own content under '{string.Join("', '", sources)}' did not load: "
                    + $"{load.Errors[0]}");
        }

        var fingerprint = ContentFingerprint.Of(
            load, packs, defTypes, ModuleCatalog.OfTheEngine.IdsWithVersions, []);

        // The number first, then the packs, the modules and the defs the content part was taken over, and
        // the content hash last: a comparison that stops on this line reads the three parts in the order the
        // fingerprint folds them in, and the count says the hash really covered the content.
        var pieces = new List<string> { Invariant($"value=0x{fingerprint.Value:X16}") };
        foreach (var pack in fingerprint.Packs)
        {
            pieces.Add(Invariant($"pack={pack.Id}/{pack.Version}"));
        }

        foreach (var module in fingerprint.Modules)
        {
            pieces.Add(Invariant($"module={module.Id}/{module.Version}"));
        }

        pieces.Add(Invariant($"defs={load.Defs.Length}"));
        pieces.Add(Invariant($"hash=0x{fingerprint.ContentHash:X16}"));

        trail.Line(pieces.ToArray());
    }
}
