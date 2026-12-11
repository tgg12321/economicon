// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The reader's side of a publication: code in a presentation assembly that turns one column of the sim's
/// <see cref="Fixed64"/> and <see cref="long"/> values into the rows of its own form, for
/// <see cref="Publication{T}"/> to call while it copies.
/// </summary>
/// <remarks>
/// The conversion out to floating point belongs here and not in the sim (design section 5: a float or a
/// double may appear in tier L code only in an explicit conversion operator to one). A row type of the
/// reader's own is what makes that possible without the sim naming a float: the sim is generic over the row
/// and over nothing else, and the frame gets the numbers it draws from already converted on the sim thread,
/// at the tick boundary (design section 4.2).
/// </remarks>
/// <typeparam name="T">The reader's own row, in whatever numbers it draws from.</typeparam>
public interface IPublicationWriter<T>
    where T : struct
{
    /// <summary>
    /// Writes <paramref name="values"/>, the publication's <paramref name="column"/>, into
    /// <paramref name="rows"/>, one value per row, converting each as the rows hold it. Called once per
    /// column of each publication, so nothing here is a call per row.
    /// </summary>
    public void Write(int column, ReadOnlySpan<Fixed64> values, Span<T> rows);

    /// <summary>The same for a column of counts, which a row may hold as a number of its own form.</summary>
    public void Write(int column, ReadOnlySpan<long> values, Span<T> rows);
}
