// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Audio;

/// <summary>
/// What opening an Ogg Vorbis file gave: the open file to read blocks of, or the reason the engine will not
/// read it, never both. A refusal has closed the stream, so a caller that got one holds nothing.
/// </summary>
[StructLayout(LayoutKind.Auto)]
internal readonly record struct OggVorbisOpen(OggVorbisBlocks? Blocks, string? Refusal)
{
    public static OggVorbisOpen Ok(OggVorbisBlocks blocks) => new(blocks, null);

    public static OggVorbisOpen Refused(string reason) => new(null, reason);
}
