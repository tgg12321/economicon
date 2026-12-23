// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Mods;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The part of <c>econ content validate</c> that says what a run on this content would be made with: the
/// fingerprint of the load and the three parts it is made of, which is how two machines, two saves or a
/// joining client are compared (work/m3-fingerprint/goal.md).
/// </summary>
internal static partial class ContentCommand
{
    /// <summary>
    /// What a run on this content would be made with, for the verb that validates a pack set. Left out where
    /// nothing said what fields a def has, and where the content has faults: the canonical form the number is
    /// hashed over is only defined for content that loaded (<see cref="CanonicalContent.Of"/>), and a number
    /// over content the loader refused would say two runs agree on content neither can run.
    /// </summary>
    private static ContentFingerprinted? Fingerprinted(
        ContentOptions asked,
        PackSet packs,
        ContentLoad? load,
        LoadedCode? code,
        DefTypeRegistry? defTypes,
        IReadOnlyList<FingerprintedModule> modules)
    {
        if (asked.Verb != ContentVerb.Validate || load is not { Ok: true } || defTypes is null)
        {
            return null;
        }

        // The code part comes from the same load a run's does (LoadedCode.Of), which hashes the bytes every
        // assembly was loaded from and makes no module out of any of them: the modules part stays the host's
        // own catalog, so the number is a run's number for a host holding these modules (progress.md, T6).
        var taken = ContentFingerprint.Of(load, packs, defTypes, modules, code?.Fingerprinted ?? []);
        return new ContentFingerprinted(
            taken.ToString(),
            [.. taken.Packs.Select(pack => new VersionedId(pack.Id, pack.Version.ToString()))],
            [.. taken.Modules.Select(
                module => new VersionedId(module.Id.ToString(), module.Version.ToString()))],
            FormattableString.Invariant($"0x{taken.ContentHash:X16}"));
    }

    /// <summary>
    /// The fingerprint as one line. The three parts it is made of are in the <c>--json</c> output, which is
    /// what a tool comparing two runs reads; the text line is the number a person quotes.
    /// </summary>
    private static string OneLineOf(ContentReport report) => report.Fingerprint is { } fingerprint
        ? $"fingerprint: {fingerprint.Value}"
        : "fingerprint: not taken, " + (report.Ok
            ? "no def types reached this run"
            : "the content has faults");
}
