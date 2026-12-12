// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Render;

/// <summary>
/// One picture a pack holds: the bytes of a PNG file, and what the pack calls the file so an error about it
/// can say which file it was.
/// </summary>
/// <param name="Name">
/// The file's name as the pack knows it, which errors and the log carry. Never read as a path: the bytes come
/// from <paramref name="Bytes"/>, so a pack inside a zip can answer as well as one in a folder.
/// </param>
/// <param name="Bytes">
/// The file's bytes, read once and forwards only. The loader disposes the stream when it is done with it.
/// </param>
public readonly record struct ArtFile(string Name, Stream Bytes);
