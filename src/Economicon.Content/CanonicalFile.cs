// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// One file of the canonical form: where it sits under the folder written to, with forward slashes whatever
/// the machine uses, and its whole text.
/// </summary>
public readonly record struct CanonicalFile(string Path, string Text);
