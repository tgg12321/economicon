// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// A reader's writer that refuses one of the calls a tick's copy makes, counting from the first, and
/// converts every other: what a writer with a bug of its own, or one handed a column kind it does not
/// handle, does to the tick it is on. That tick fails, and the publication must still be whole on the next
/// one (work/m4-publication/progress.md, T9).
/// </summary>
/// <param name="refusesCall">
/// Which call of the first tick to refuse, from 1: a publication of entities copies the entities of a table
/// before its columns, so which call throws decides how far the copy got.
/// </param>
internal sealed class RefusingPlaceWriter(int refusesCall) : IPublicationWriter<PublishedPlace>
{
    private readonly PublishedPlaceWriter _converting = new();

    private int _calls;

    public void Write(int column, ReadOnlySpan<Fixed64> values, Span<PublishedPlace> rows)
    {
        this.RefuseTheOneCall();
        _converting.Write(column, values, rows);
    }

    public void Write(int column, ReadOnlySpan<long> values, Span<PublishedPlace> rows)
    {
        this.RefuseTheOneCall();
        _converting.Write(column, values, rows);
    }

    public void Write(ReadOnlySpan<EntityId> ids, Span<PublishedPlace> rows)
    {
        this.RefuseTheOneCall();
        _converting.Write(ids, rows);
    }

    private void RefuseTheOneCall()
    {
        if (++_calls != refusesCall)
        {
            return;
        }

        throw new NotSupportedException(
            FormattableString.Invariant($"This writer refuses call {refusesCall} of a publication."));
    }
}
