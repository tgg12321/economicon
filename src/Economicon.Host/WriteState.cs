// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Host;

/// <summary>
/// Writes the answer to one state query of the session's world as JSON, which is the engine's own
/// <c>WorldStateJson.Write</c> bound to that world by the game's composition code: the host reaches no
/// simulation assembly itself, and the tools get no way in that a game or a mod does not have.
/// </summary>
public delegate void WriteState(StateQuery query, StatePage page, Stream output);
