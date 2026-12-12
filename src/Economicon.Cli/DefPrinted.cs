// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// One def of a loaded pack set as <c>econ content def</c> prints it: what it is, where it was declared, the
/// slot the load gave it, and a page of the fields it was written with.
/// </summary>
/// <param name="Type">The def type, as its file names it.</param>
/// <param name="Id">The def's own ID, <c>pack:name</c>.</param>
/// <param name="Slot">The dense integer the load gave it, which state refers to content by.</param>
/// <param name="Pack">The pack the def was declared in.</param>
/// <param name="File">The file of that pack, as the pack names it.</param>
/// <param name="Line">The line the def opens on, counting from 1.</param>
/// <param name="Fields">Its fields, each with its value and where that value came from.</param>
internal sealed record DefPrinted(
    string Type, string Id, int Slot, string Pack, string File, int Line, FieldListing Fields);
