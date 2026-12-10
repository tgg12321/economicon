// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// The input of the test module's named-posting action: the account to post to, by the key of its ID, and an
/// amount. Its payload names the account by the ID's text, which the format holds the ID rule over, so bytes
/// that are not an ID are refused where they are read.
/// </summary>
/// <remarks>
/// Its reader is hand-written through the byte format's own calls rather than generated into it
/// (<see cref="ByteFormatAttribute"/>): the generator writes the kinds with a fixed size, and an ID's text
/// has no fixed size. Reading one builds that text, which is why the engine's own set-tunable payload
/// carries a key and no text at all (<see cref="SetTunable"/>) and why nothing on a world's hot command path
/// should name anything this way.
/// </remarks>
[StructLayout(LayoutKind.Auto)]
internal readonly record struct NamedPosting(ulong AccountKey, long Amount)
{
    /// <summary>Reads one named posting: the account's ID, then the amount.</summary>
    /// <exception cref="ByteFormatException">
    /// The input is cut short, or the text where the account is does not follow the ID rule.
    /// </exception>
    internal static NamedPosting Read(ref ByteReader reader) =>
        new(
            reader.ReadNamespacedId("NamedPosting.Account").Key,
            reader.ReadInt64("NamedPosting.Amount"));
}
