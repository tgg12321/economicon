// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.Persistence;

/// <summary>
/// A queued command as a snapshot holds it: the command's own fields, and where its payload sits in the
/// snapshot's payload bytes. It keeps the command type's ID and not a registered type, so a command of a
/// type no module registered is kept and given back like any other.
/// </summary>
[StructLayout(LayoutKind.Auto)]
internal struct SnapshotCommand
{
    internal long TargetTick;
    internal long Sequence;
    internal int PlayerSlot;
    internal int PayloadOffset;
    internal int PayloadLength;
    internal NamespacedId Type;
}
