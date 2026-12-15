// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim;

/// <summary>
/// Fills <paramref name="into"/> with the bytes of a store's byte form that start at <paramref name="at"/>,
/// counted from the form's own first byte. A store reads one page of itself through this rather than being
/// handed its whole form, so a snapshot on disk gives up only the part of itself the page sits in.
/// </summary>
/// <exception cref="Economicon.Core.ByteFormatException">
/// The bytes those are kept in are not what they say they are.
/// </exception>
public delegate void StoreByteRange(long at, Span<byte> into);
