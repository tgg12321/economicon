// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// What one entry of a def file asks for: the operation it names and the record of fields that operation is
/// about, which for a def is the entry itself and for the other four is what the operation's field holds.
/// </summary>
internal readonly record struct WrittenOperation(DefOperation Kind, ContentValue Body)
{
    /// <summary>
    /// Whether the entry declares a def whole, which is what decides whether it has a place of its own in
    /// the result, may name a parent, and is judged on every required field where it is written.
    /// </summary>
    public bool Declares => Kind is DefOperation.Declare or DefOperation.Add or DefOperation.Replace;
}
