// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace IdleGame.Tests;

/// <summary>
/// What the game hands a view to draw: one row per standing workshop, carrying the kind it is, copied at the
/// tick boundary into buffers of the reader's own. A view draws from these and never from the stores a tick
/// writes, which is what lets it draw while a tick runs (design section 4.2).
/// </summary>
[TestFixture]
internal sealed class WorkshopPublicationTests
{
    // The founding tick stands the workshops a new game starts with, and an entity a tick asks for is there
    // from the next tick, so the second tick is the first whose publication holds them.
    private const int TicksToTheFoundedWorkshops = 2;

    [Test]
    public void Publication_OfANewGame_HoldsOneRowPerStandingWorkshopWithTheKindItIs()
    {
        using var game = new IdleWorld(IdleWorld.Content());
        var rows = new WorkshopRows(capacity: 16);
        game.World.Subscribe(IdleModule.StandingWorkshops, rows.Reader);

        game.Advance(TicksToTheFoundedWorkshops);

        Assert.Multiple(() =>
        {
            Assert.That(rows.Take(), Is.EqualTo(game.StartingWorkshops()));
            Assert.That(rows.Kinds, Is.EqualTo(new long[] { 0, 1, 2 }).AsCollection);
        });
    }

    /// <summary>
    /// A thousand workshops, the normal game the frame budget is stated at: every one of them is a row of the
    /// publication, so what a view draws follows what the world holds however many that is.
    /// </summary>
    [Test]
    public void Publication_OfAThousandWorkshops_HoldsARowForEveryOneOfThem()
    {
        using var game = new IdleWorld(IdleWorld.Content(IdleWorld.Pack("many")), mostLiveEntityIds: 1_024);
        var rows = new WorkshopRows(capacity: 1_024);
        game.World.Subscribe(IdleModule.StandingWorkshops, rows.Reader);

        game.Advance(TicksToTheFoundedWorkshops);

        Assert.That(rows.Take(), Is.EqualTo(1_000));
    }

    /// <summary>
    /// The reader's side of the publication, as a view's own is: buffers the sim copies each tick's workshops
    /// into, and the kind each row carries.
    /// </summary>
    private sealed class WorkshopRows : IPublicationWriter<long>
    {
        private readonly PublicationHandover<long> _handover;

        internal WorkshopRows(int capacity)
        {
            _handover = new PublicationHandover<long>(
                PublicationHandover<long>.MinimumBufferCount, capacity);
            this.Reader = new Publication<long>(_handover, this);
        }

        internal Publication<long> Reader { get; }

        /// <summary>The kind each row of the publication last taken carries.</summary>
        internal long[] Kinds { get; private set; } = [];

        /// <summary>Takes the newest publication and answers how many rows it held.</summary>
        internal int Take()
        {
            Assert.That(_handover.TryTake(out var published), Is.True, "the world published nothing");
            this.Kinds = published.Rows.ToArray();
            _handover.Release();
            return this.Kinds.Length;
        }

        public void Write(int column, ReadOnlySpan<long> values, Span<long> rows) => values.CopyTo(rows);

        public void Write(ReadOnlySpan<EntityId> ids, Span<long> rows)
        {
        }

        public void Write(int column, ReadOnlySpan<Fixed64> values, Span<long> rows) =>
            throw new NotSupportedException(FormattableString.Invariant(
                $"The workshops publish the whole number of their kind, so column {column} holds no fraction."));
    }
}
