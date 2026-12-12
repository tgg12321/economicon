// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// One published row of <c>publish-load</c> as its reader holds it: the entity the row is of and its place,
/// in the floating point a frame draws from. Sixteen bytes, which is what the scenario's bytes a tick are
/// counted in. The row type belongs to the reader's side, which is what keeps every float out of
/// <c>Economicon.Sim</c> (work/m4-publication/progress.md, T2); this project sets no sim tier.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct PublishLoadPlace
{
    internal EntityId Entity;
    internal float East;
    internal float North;
}
