// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// One <c>pack:name</c> a refused save's state refers to and nothing loaded here holds, with how many
/// references the saved stores hold to it and how many its commands to come hold.
/// </summary>
internal sealed record MissingIdListed(string Name, long StateReferences, long CommandReferences);
