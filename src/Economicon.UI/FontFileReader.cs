// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// Reads a font file's bytes into a face. One delegate rather than an interface, because a rasterizer is the
/// single seam text has to the outside: the engine's own is FontStashSharp's, and a game or a test puts its
/// own in the same place.
/// </summary>
/// <param name="file">
/// The whole font file, which the reader may keep: <see cref="FontLibrary"/> holds no copy of its own after
/// the read, so a reader that reads the bytes lazily still has them.
/// </param>
/// <returns>The face the file describes, which must not be null.</returns>
/// <remarks>
/// A font file is untrusted input (design section 8), so a reader handed bytes that are not a font it can
/// read throws rather than returning a face that would read past them. <see cref="FontLibrary.Load"/> never
/// lets that exception reach the frame.
/// </remarks>
public delegate IFontFace FontFileReader(ReadOnlyMemory<byte> file);
