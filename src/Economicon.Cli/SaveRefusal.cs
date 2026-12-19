// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// What <c>econ run</c> answers when the save it was given needs content the packs loaded here have not:
/// nothing was loaded, and the whole missing list is here for a game or an agent to act on.
/// </summary>
internal sealed record SaveRefusal(
    bool Pass, string What, string Message, MissingPackListing Packs, MissingIdListing Ids)
{
    public static SaveRefusal Of(MissingPackListing packs, MissingIdListing ids, string message) =>
        new(Pass: false, What: "save-content", message, packs, ids);
}
