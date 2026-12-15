// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The contract <see cref="IFontFace"/> promises and the atlas relies on: a face answers the same from a
/// thread that is not the frame's, because rasterizing a glyph is heavy one-off work and never runs inside a
/// frame (design section 4.2). What is not promised is two threads on one face at the same time, so each case
/// here uses one thread at a time on a face. Each case runs its work on a thread of its own rather than a
/// task, because waiting on a task can run it on the waiting thread and the case would prove nothing.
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
    // a second font loads while the first is rasterizing. The two threads wait on each other at the barrier,
    // so the calls really do overlap.
    [Test]
    public void TwoFaces_EachOnItsOwnThreadAtTheSameMoment_AnswerWhatEitherAnswersAlone()
    {
        var alone = Answers(new BoxFontFace());
        using var bothReady = new Barrier(2);

        var answers = OnTwoThreads(bothReady, new BoxFontFace(), new BoxFontFace());

        Assert.That(answers, Is.All.EqualTo(alone));
    }

    private static object[] Answers(BoxFontFace face) =>
    [
        face.MissingGlyph,
        face.Metrics(Size),
        face.GlyphFor('A'),
        face.MetricsOf(A, Size),
        face.Kerning(A, V, Size),
    ];

    private static object[][] OnTwoThreads(Barrier bothReady, BoxFontFace first, BoxFontFace second)
    {
        var answers = new object[2][];
        var there = new ThreadOfItsOwn(() => answers[0] = AnswersOnceBothAreReady(bothReady, first));
        var alsoThere = new ThreadOfItsOwn(() => answers[1] = AnswersOnceBothAreReady(bothReady, second));

        there.Join();
        alsoThere.Join();
        return answers;
    }

    private static object[] AnswersOnceBothAreReady(Barrier bothReady, BoxFontFace face)
    {
        bothReady.SignalAndWait();
        return Answers(face);
    }

    private static T OnAnotherThread<T>(Func<T> work)
    {
        T answer = default!;
        var there = new ThreadOfItsOwn(() => answer = work());

        there.Join();

        Assert.That(there.Id, Is.Not.EqualTo(Environment.CurrentManagedThreadId));
        return answer;
    }
}
