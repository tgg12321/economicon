// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The contract <see cref="IFontFace"/> promises and the atlas relies on: a face answers the same from a
/// thread that is not the frame's, because rasterizing a glyph is heavy one-off work and never runs inside a
/// frame (design section 4.2). What is not promised is two threads on one face at the same time, so each case
/// here uses one thread at a time.
/// </summary>
public class FontFaceThreadTests
{
    private const int Size = 16;
    private const int A = 34;
    private const int V = 55;

    private readonly BoxFontFace _face = new();

    [Test]
    public void EveryMember_CalledOnAnotherThread_AnswersWhatItAnswersOnThisOne()
    {
        var here = Answers(_face);

        var there = OnAnotherThread(() => Answers(_face));

        Assert.That(there, Is.EqualTo(here));
    }

    [Test]
    public void Rasterize_OnAnotherThread_WritesWhatItWritesOnThisOne()
    {
        var here = new byte[8 * 8];
        _face.Rasterize(A, Size, here, 8);

        var there = OnAnotherThread(() =>
        {
            var coverage = new byte[8 * 8];
            _face.Rasterize(A, Size, coverage, 8);
            return coverage;
        });

        Assert.Multiple(() =>
        {
            Assert.That(there, Is.EqualTo(here));
            Assert.That(here, Has.Some.GreaterThan(0));
        });
    }

    // Two faces at once is the one concurrent case the contract does allow, and the atlas needs it as soon as
    // a second font loads while the first is rasterizing.
    [Test]
    public void TwoFaces_OnTwoThreadsAtOnce_EachAnswerWhatItAnswersAlone()
    {
        var first = new BoxFontFace();
        var second = new BoxFontFace();
        var alone = Answers(first);

        var together = Task.WhenAll(Task.Run(() => Answers(first)), Task.Run(() => Answers(second))).Result;

        Assert.That(together, Is.All.EqualTo(alone));
    }

    private static object[] Answers(BoxFontFace face) =>
    [
        face.MissingGlyph,
        face.Metrics(Size),
        face.GlyphFor('A'),
        face.MetricsOf(A, Size),
        face.Kerning(A, V, Size),
    ];

    private static T OnAnotherThread<T>(Func<T> work)
    {
        var caller = Environment.CurrentManagedThreadId;
        var answer = Task.Run(() =>
        {
            Assert.That(Environment.CurrentManagedThreadId, Is.Not.EqualTo(caller));
            return work();
        });
        return answer.Result;
    }
}
