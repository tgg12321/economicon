// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;

namespace Economicon.Cli;

/// <summary>
/// The <c>write</c> half of <c>econ content</c>: the loaded content written back out as packs in the
/// canonical form (docs/formats/canonical-def-files.md), which is the form the content fingerprint is taken
/// over. An agent writes two loads and diffs them to see what a mod changed, and the folders it wrote load
/// again as the same content (.claude/rules/visibility.md). It sits beside <see cref="ContentCommand"/> to
/// keep both files inside the length the guard allows.
/// </summary>
internal static partial class ContentCommand
{
    /// <summary>
    /// Writes the load under the folder asked for, sets <paramref name="wrote"/> to what it wrote, and
    /// answers why it could not where it could not. <paramref name="wrote"/> is null with no reason where
    /// nothing was to be written: another verb was asked for, or the content has faults and so has no
    /// canonical form, which the report says in its own faults. Without def types nothing says what fields a
    /// def has, so no def is bound and there is nothing to write: that is a failure of the run and not a
    /// fault of a pack, so it is an engine error rather than folders of empty packs. A folder that cannot be
    /// written to is one too.
    /// </summary>
    private static string? ReasonItCouldNotWrite(
        ContentOptions asked,
        PackSet packs,
        ContentLoad? load,
        DefTypeRegistry? defTypes,
        out ContentWritten? wrote)
    {
        wrote = null;
        if (asked.Verb != ContentVerb.Write)
        {
            return null;
        }

        if (load is null || defTypes is null)
        {
            return "econ content write: nothing to write, no def types reached this run.";
        }

        if (!load.Ok)
        {
            return null;
        }

        try
        {
            var form = CanonicalContent.Of(load, packs, defTypes);
            form.WriteTo(asked.Out);
            wrote = new ContentWritten(
                asked.Out, [.. form.Packs.Select(pack => new PackWritten(pack.Id, pack.Defs))]);
            return null;
        }
        catch (NotSupportedException refused)
        {
            // What the writer refuses: a def type holding a field kind it has no form for, or a pack whose
            // ID is not one plain folder name. Neither is a fault of a file the loader read, so it is an
            // engine error rather than a content fault, and nothing has been written.
            return refused.Message;
        }
        catch (IOException cannotWrite)
        {
            return cannotWrite.Message;
        }
        catch (UnauthorizedAccessException cannotWrite)
        {
            return cannotWrite.Message;
        }
    }

    /// <summary>The folder written to and one line per pack, the pack's ID and how many defs it holds.</summary>
    private static void WriteWritten(ContentWritten written, TextWriter output)
    {
        output.WriteLine(
            Counted.Line(written.Packs.Length, "pack", 0, written.Packs.Length) + $" written to {written.Folder}");
        foreach (var pack in written.Packs)
        {
            output.WriteLine(FormattableString.Invariant(
                $"  {pack.Id} {pack.Defs} def{(pack.Defs == 1 ? string.Empty : "s")}"));
        }
    }
}
