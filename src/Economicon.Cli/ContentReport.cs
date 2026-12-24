// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace Economicon.Cli;

/// <summary>
/// What <c>econ content</c> prints with <c>--json</c>: the packs in load order, the answer for one path when
/// one was asked about, and the faults. Both lists are bounded, each with what it holds in all, what was
/// passed over and how much of it is shown (.claude/rules/visibility.md).
/// </summary>
internal sealed record ContentReport
{
    /// <summary>Whether the packs could be read and ordered.</summary>
    public required bool Ok { get; init; }

    /// <summary>The version of the game the packs were checked against, or null when none was given.</summary>
    public required string? GameVersion { get; init; }

    /// <summary>
    /// Whether each pack's compatible game versions were checked, which needs the running game's version:
    /// without one the check is not run rather than silently passed.
    /// </summary>
    public required bool GameVersionsChecked { get; init; }

    /// <summary>
    /// Whether the packs' defs were read and bound, which needs the def types to be known and a pack set
    /// that could be read and ordered: without either the check is not run rather than silently passed.
    /// </summary>
    public required bool DefsChecked { get; init; }

    /// <summary>The packs in load order. Left out where a path was asked about rather than a pack set.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PackListing? Packs { get; init; }

    /// <summary>
    /// The code packs of the set and what became of each assembly they name. Left out where the code was not
    /// asked about: every other verb reads content and loads no pack's code.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CodeListing? Code { get; init; }

    /// <summary>The layered answer for one path. Left out where no path was asked about.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public LayeredFileAnswer? File { get; init; }

    /// <summary>The compiled rules the set's defs carry. Left out where the rules were not asked about.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public RuleListing? Rules { get; init; }

    /// <summary>
    /// The one def that was asked about. Left out where no def was asked about, and where the set holds no
    /// def of that name.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DefPrinted? Def { get; init; }

    /// <summary>
    /// The defs of the def types the engine itself brings - a world's settings and the starting value of
    /// each registered tunable - as this set loaded them, so the check says what a world built from these
    /// packs would run on and which pack every number came from. Left out for every verb but
    /// <c>validate</c>.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DefListing? EngineDefs { get; init; }

    /// <summary>
    /// The screens, themes and text tables this set's packs declared, each with the pack it came from, so an
    /// agent reads what a game on these packs would open and draw without a window
    /// (.claude/rules/visibility.md). Left out for every verb but <c>validate</c>.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PresentationListing? Presentation { get; init; }

    /// <summary>
    /// The dense ID of every loaded def beside its <c>pack:name</c>, in dense-ID order. Left out where the
    /// table was not asked about.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IdListing? Ids { get; init; }

    /// <summary>
    /// The schemas written, each def type with its file. Left out where no schemas were asked for.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SchemaListing? Schemas { get; init; }

    /// <summary>
    /// The folder the loaded content was written to and the packs written there. Left out where no write was
    /// asked for, and where the content has faults and so has no canonical form.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ContentWritten? Written { get; init; }

    /// <summary>
    /// What a run on this content would be made with, and the three parts it is made of. Left out where no
    /// pack set was validated, where nothing said what fields a def has, and where the content has faults and
    /// so has no canonical form to hash.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ContentFingerprinted? Fingerprint { get; init; }

    /// <summary>Every fault of the pack set.</summary>
    public required FaultListing Errors { get; init; }
}
