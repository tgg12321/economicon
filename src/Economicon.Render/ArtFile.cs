// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Render;

/// <summary>
/// One picture a pack holds: the bytes of a PNG file, and which pack and file they came from so an error
/// about it can say where to look.
/// </summary>
/// <param name="Pack">
/// The pack the file came from, which errors and the log carry. Not always the texture ID's own pack: a
/// later pack in the load order answers for an ID whose art it replaces.
/// </param>
/// <param name="Name">
/// The file's name as the pack knows it, which errors and the log carry. Never read as a path: the bytes come
/// from <paramref name="Bytes"/>, so a pack inside a zip can answer as well as one in a folder.
/// </param>
/// <param name="Bytes">
/// The file's bytes, read once and forwards only. The loader disposes the stream when it is done with it.
/// </param>
public readonly record struct ArtFile(string Pack, string Name, Stream Bytes);
