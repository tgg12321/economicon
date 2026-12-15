// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;

namespace Economicon.Cli;

/// <summary>
/// The <c>ids</c> half of <c>econ content</c>: the table mapping the dense integer each loaded def got back
/// to its <c>pack:name</c>. A dense integer means nothing outside the run that assigned it
/// (.claude/rules/moddability.md), so this is how an agent reads the numbers a save, a log or another verb
/// prints. It sits beside <see cref="ContentCommand"/> to keep both files inside the length the guard allows.
/// </summary>
internal static partial class ContentCommand
{
    /// <summary>The table, where it was asked for, and null where another verb was.</summary>
    private static IdListing? IdsOf(ContentOptions asked, ContentLoad? load) =>
        asked.Verb == ContentVerb.Ids ? Listed(load?.Database, asked) : null;

    /// <summary>
    /// A page of the table in dense-ID order. <paramref name="database"/> is null where nothing said what
    /// fields a def has or a fault left the load without a database: there is then nothing numbered, which
    /// the run says in <see cref="ContentReport.DefsChecked"/> and its faults rather than in an empty page.
    /// The whole table is built to print one page, which is what the database offers and what a command that
    /// loads every pack from disk can afford; nothing on a tick path goes through here.
    /// </summary>
    private static IdListing Listed(DefDatabase? database, ContentOptions asked)
    {
        var shown = ImmutableArray.CreateBuilder<IdListed>();
        if (database is null)
        {
            return new IdListing(0, asked.Skipped, asked.Limit, shown.DrainToImmutable());
        }

        var ids = new IdTableBuilder();
        database.FillContentSection(ids);

        // A pack set whose defs are none leaves the section out of the table altogether: there is no entry
        // to name a section with.
        if (!ids.Build().TryGetSection(IdTable.ContentSection, out var content))
        {
            return new IdListing(0, asked.Skipped, asked.Limit, shown.DrainToImmutable());
        }

        var entries = content!;
        for (var at = asked.Skipped; at < entries.Count && shown.Count < asked.Limit; at++)
        {
            shown.Add(new IdListed(entries.DenseIdAt(at), entries.NameAt(at).ToString()));
        }

        return new IdListing(entries.Count, asked.Skipped, asked.Limit, shown.DrainToImmutable());
    }

    /// <summary>The entries as one line each, the dense ID then the name it stands for.</summary>
    private static void WriteIds(IdListing ids, bool defsChecked, TextWriter output)
    {
        if (!defsChecked)
        {
            output.WriteLine("content ids: not numbered, no def types reached this run");
            return;
        }

        output.WriteLine(Counted.Line(ids.Total, "content id", ids.Skipped, ids.Shown.Length));
        foreach (var entry in ids.Shown)
        {
            output.WriteLine(FormattableString.Invariant($"  {entry.DenseId} {entry.Id}"));
        }
    }
}
