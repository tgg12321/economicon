// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.Reports;

/// <summary>
/// One view the captured frame drew, and the publication it was showing when it drew it.
/// </summary>
/// <remarks>
/// A frame draws every view a game has open, and two of them may stand at different publications, so the one
/// tick they happened to agree on is not the whole of what the picture shows. A reader explaining why the
/// save is of a later state than the picture needs each view by name.
/// </remarks>
/// <param name="Id">The view's own id, as the game registered it.</param>
/// <param name="ShownTick">The publication that view drew, or none where it drew no publication.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct ViewInThePicture(NamespacedId Id, long? ShownTick);
