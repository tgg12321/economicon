// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Audio;
using Economicon.Content;

namespace Economicon.Cli;

// The sound half of what stage (b) checks. Apart from ContentCommand.cs so neither file outgrows the length
// the guard scan allows.
internal static partial class ContentCommand
{
    /// <summary>
    /// The audio content's own check over this pack set: it builds the bus tree, reads and decodes every
    /// sound file and opens every music track, reporting the pack, the file and the line of one whose file
    /// is missing, whose bytes are no format the engine reads, or that names a bus no pack holds. A set with
    /// no sound, music or bus def at all gives it nothing to find, so a pack without sound adds no fault and
    /// no output (work/engine-audio/progress.md, T4). The mixer is this verb's own and plays nothing:
    /// validating is reading, and nothing here opens a device.
    /// </summary>
    private static ContentCheck TheSoundCheck(PackSet packs)
    {
        var mixer = new Mixer(voiceLimit: 1);
        var sounds = new PackSounds(packs.Lookup, mixer);
        return (defs, faults) =>
        {
            sounds.Load(defs, faults);

            // A track is opened to prove it can be and closed again at once: validating is reading, and a
            // verb that only reports holds no file open afterwards.
            using var music = new PackMusic(packs.Lookup, mixer);
            music.Load(defs, faults);
        };
    }
}
