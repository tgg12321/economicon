// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Platform;

/// <summary>
/// Writes the payload of one command a bound action gives. A game or a mod writes its own command's bytes
/// here, through the writer its payload type was generated with; whatever else the payload needs - where the
/// mouse is, which thing is selected - the host's own writer reaches, because it is the host's code.
/// </summary>
/// <param name="payload">Cleared before every call, and read by the submission after it.</param>
public delegate void CommandPayloadWriter(ByteWriter payload);
