// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// A place in a pack's content file: where a rule starts, or where a part of it or a fault in it is. Lines and
/// columns count from 1, and a column counts characters along its line.
/// </summary>
public readonly record struct RulePosition(string Pack, string File, int Line, int Column);
