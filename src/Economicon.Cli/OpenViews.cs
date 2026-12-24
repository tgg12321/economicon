// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Host;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// Opens a world's presentation views on a host, so a control client can ask a served world for a picture of
/// one of them by ID (<c>world:screenshot</c>). Until the mod loader exists (M6), this is where a game's or a
/// mod's views are handed in, beside the modules its world was built from: a delegate rather than a type the
/// engine looks for, so nothing is discovered by reflection and a view registers through the same host API a
/// mod would use. A view lays itself out from the frame it is given, never from the host's own size: the host
/// behind a serve has no window to be the size of.
/// </summary>
public delegate void OpenViews(GameHost host, World world);
