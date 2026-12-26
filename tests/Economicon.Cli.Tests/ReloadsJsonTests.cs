// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using Economicon.Content;
using Economicon.Core;
using Economicon.HotReload;
using Economicon.Sim;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// What a reader of a served run is told about its content reloads: one page of them, bounded like every
/// other answer the host gives, each reload saying what became of it, which content it carried and, where the
/// world did not take it, why the content it already had stays in use (goal.md, "Reach it through the
/// control API"). Written from reloads made here rather than from a serve, because the tick an edit lands on
/// depends on when the file system reports it and a golden has to read the same every time.
/// </summary>
public class ReloadsJsonTests
{
    private const long TheTickItWasReadAt = 41;

    // A page out of the middle of a run's reloads: reloads before it and one after it, so the total, where
    // the page starts and where the next one starts are each a different number.
    private const long ReloadsInAll = 5;
    private const long TheFirstOnThePage = 1;
    private const int ThePageSize = 3;

    // The engine's own words for the one refusal in the page, so a reader of the golden sees the sentence a
    // refused reload really carries.
    private const string TheRefusalInWords =
        "A reload cannot add content: the candidate has 1 def ID the content in use has not: "
        + "shelf.mod:thing-new.";

    [Test]
    public void Reloads_OfAnAppliedAFailedAndARefusedReload_AreWrittenFieldForField() => Golden.Verify(
        TheJsonOf(new StateListing<PackReload>(
            ReloadsInAll, TheFirstOnThePage, ThePageSize, [AnApplied, AFailed, ARefused])),
        "ReloadsJson");

    // A page that reaches the last reload the run has had names no next page, so a reader following "next"
    // stops instead of asking for a page that is not there.
    [Test]
    public void Reloads_OfAPageThatReachesTheTotal_NameNoNextPage()
    {
        var page = TheJsonOf(new StateListing<PackReload>(Total: 1, Skipped: 0, ThePageSize, [AnApplied]));

        using var written = JsonDocument.Parse(page);
        Assert.That(written.RootElement.GetProperty("next").ValueKind, Is.EqualTo(JsonValueKind.Null), page);
    }

    private static PackReload AnApplied => new(
        Tick: 12,
        Number: 2,
        Result: "applied",
        Fingerprint: 0x870B98A4495C5AB3,
        Reason: null,
        Refusals: [],
        Errors: []);

    private static PackReload AFailed => new(
        Tick: 25,
        Number: 3,
        Result: "failed",
        Fingerprint: null,
        Reason: "The edited content did not load. The world is still running on the content it had.",
        Refusals: [],
        Errors:
        [
            new ContentError(
                ContentErrorKind.MissingValue,
                ContentStage.Binding,
                new ContentLocation("shelf.mod", "defs/changes.json", Line: 4, Column: 1),
                "this member has no value"),
        ]);

    // A refused reload names no content: the engine refuses it on the def IDs the edit carries, before it has
    // paid for a fingerprint of content no world is going to run on.
    private static PackReload ARefused => new(
        Tick: 33,
        Number: 4,
        Result: "refused",
        Fingerprint: null,
        Reason: TheRefusalInWords + " The world is still running on the content it had.",
        Refusals:
        [
            new ReloadRefusal(
                new NamespacedId(ContentReloads.DefsAdded),
                ["shelf.mod:thing-new"],
                TheRefusalInWords),
        ],
        Errors: []);

    private static string TheJsonOf(StateListing<PackReload> reloads)
    {
        using var bytes = new MemoryStream();
        using (var writer = new Utf8JsonWriter(bytes))
        {
            ReloadsJson.Write(writer, TheTickItWasReadAt, reloads);
        }

        return Encoding.UTF8.GetString(bytes.ToArray());
    }
}
