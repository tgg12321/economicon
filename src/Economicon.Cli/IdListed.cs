// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// One entry of the content section of an ID table: the dense integer a def got in this run and the
/// <c>pack:name</c> it stands for. The number is printed beside the name rather than left to the position in
/// the list, so a page of the table still says what each number means (.claude/rules/visibility.md).
/// </summary>
internal sealed record IdListed(int DenseId, string Id);
