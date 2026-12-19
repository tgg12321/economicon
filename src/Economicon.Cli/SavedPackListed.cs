// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>One pack a save was made with, as the save's own fingerprint names it.</summary>
internal sealed record SavedPackListed(string Id, string Version);
