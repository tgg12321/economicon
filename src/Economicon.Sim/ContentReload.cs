// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// What the engine's reload action is told: which staged candidate to put in use. It is the payload of a
/// <see cref="ContentReloads.CommandType"/> command, the one thing that changes a world's database, so a
/// host, a console or a mod submits it like any command.
/// </summary>
/// <param name="Number">
/// Which staging of this world the command is for, counted from one. It is what makes the candidate exact:
/// two edits in a row may prepare the same content, and only the staging a host last did is the database the
/// world holds.
/// </param>
/// <param name="Fingerprint">
/// The <see cref="ContentFingerprint.Value"/> of the content that staging prepared: what the command log and
/// the run report name the new content by, and what a replay compares against the content it loaded.
/// </param>
[ByteFormat]
[StructLayout(LayoutKind.Auto)]
public readonly partial record struct ContentReload(long Number, ulong Fingerprint)
{
    /// <summary>How many bytes one reload is as a command's payload.</summary>
    public const int ByteCount = sizeof(long) + sizeof(ulong);
}
