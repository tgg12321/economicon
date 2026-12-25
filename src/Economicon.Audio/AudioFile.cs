// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;

namespace Economicon.Audio;

/// <summary>
/// What a sound or a music def's file field may name, where that file lies in the packs, and the faults a
/// def earns when it names something the engine will not play. Sounds and music go through exactly the same
/// path, so a mod overrides either of them by shipping a file at the same place
/// (.claude/rules/moddability.md).
/// </summary>
internal static class AudioFile
{
    /// <summary>The folder a pack's sound files live in, under the pack the def's ID names.</summary>
    public const string Folder = "audio/";

    /// <summary>The uncompressed sound file the engine reads.</summary>
    public const string Suffix = ".wav";

    /// <summary>
    /// The compressed sound file the engine reads, which every sound editor exports
    /// (work/engine-audio/progress.md, T5).
    /// </summary>
    public const string CompressedSuffix = ".ogg";

    /// <summary>The path a def's file sits at, which a later pack ships to replace that sound.</summary>
    public static string PathOf(NamespacedId id, string file) => $"{Folder}{id.Pack}/{file}";

    /// <summary>
    /// Why <paramref name="file"/> is not a sound file name, or nothing at all when it is one. A file name,
    /// not a path: a def's folder is the one its own ID names, so a def that reached out of it with a folder
    /// or '..' would break the override rule the whole lookup rests on.
    /// </summary>
    public static string? ReasonItIsNotAFileName(string file) => file switch
    {
        "" => "Expected a sound file name.",
        _ when file.AsSpan().ContainsAny('/', '\\') => $"'{file}' names a folder; expected a file name alone.",
        _ when !file.EndsWith(Suffix, StringComparison.Ordinal)
            && !file.EndsWith(CompressedSuffix, StringComparison.Ordinal) =>
            $"'{file}' is not a {Suffix} or {CompressedSuffix} file, which is all the engine reads.",
        _ => null,
    };

    /// <summary>
    /// Opens <paramref name="file"/> for reading forwards with the reader <paramref name="name"/>'s
    /// extension names, which <see cref="ReasonItIsNotAFileName"/> has already held to the two the engine
    /// reads.
    /// </summary>
    public static SoundOpen Open(Stream file, string name) =>
        name.EndsWith(CompressedSuffix, StringComparison.Ordinal)
            ? OggVorbisBlocks.Open(file)
            : WavBlocks.Open(file);

    /// <summary>A fault on one of a def's own fields, which is the line a modder has to fix.</summary>
    public static ContentError Fault(BoundDef def, ContentErrorKind kind, string field, string message) =>
        new(kind, ContentStage.Checks, def.WhereOf(field) ?? def.Where, $"Sound '{def.Id}', {field}: {message}")
        {
            Ids = [def.TypeId.ToString(), def.Id.ToString(), field],
        };

    /// <summary>
    /// The fault the lookup gave, with its kind and its place kept; only the sentence grows, to name the def
    /// that wanted the file and the path its ID asked for.
    /// </summary>
    public static ContentError CouldNotRead(BoundDef def, string path, ContentError error) =>
        Reading(def, path, error, error.Stage, error.Where);

    /// <summary>
    /// The same fault moved onto the def's own file field. No pack holds a file that is missing, so the
    /// place to fix is the line that asked for it, and the path nothing holds stays in the sentence.
    /// </summary>
    public static ContentError CouldNotReadAtTheDef(BoundDef def, string path, ContentError error) =>
        Reading(def, path, error, ContentStage.Checks, def.WhereOf("file") ?? def.Where);

    /// <summary>
    /// What a reader refused the file for, as a fault naming the def that wanted it and the pack it came
    /// from.
    /// </summary>
    public static ContentError CouldNotPlay(BoundDef def, PackFile file, string path, string refusal) =>
        new(
            ContentErrorKind.FileUnreadable,
            ContentStage.Checks,
            new ContentLocation(file.Pack.Pack, path, 0, 0),
            $"Could not play the sound '{def.Id}' at {path}: {refusal}.")
        {
            Ids = [def.TypeId.ToString(), def.Id.ToString(), "file"],
        };

    private static ContentError Reading(
        BoundDef def, string path, ContentError error, ContentStage stage, ContentLocation where) =>
        new(error.Kind, stage, where, $"Could not read the sound '{def.Id}' at {path}: {error.Message}")
        {
            Also = error.Also,
            Ids = error.Ids,
        };
}
