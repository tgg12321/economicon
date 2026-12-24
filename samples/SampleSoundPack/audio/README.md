<!-- SPDX-License-Identifier: AGPL-3.0-only -->
# The sample's sounds, and how they were made

Both files were written by code, not recorded: they are part of this repository and carry its licence,
AGPL-3.0-only. Neither is a creative choice of sound for a real game - the sample needs something audible
and nothing more.

- `chime.wav`: 0.15 seconds, stereo, 48,000 Hz, 16-bit. 880 Hz on the left and 1,320 Hz on the right, each
  at 0.8 of full scale under a raised-cosine envelope, so the file begins and ends at silence.
- `theme.ogg`: 8 seconds, mono, 22,050 Hz, Ogg Vorbis at variable bit rate, quality 0.3. A four-note figure
  (220, 277.1826, 329.6276 and 440 Hz, half a second each) repeated four times, each note at 0.5 of full
  scale under a raised-cosine envelope. Every note begins and ends at silence, so the last frame of the file
  meets the first again and the track loops with no click and no gap.

Both were written by a throwaway tool under `tmp/` (git-ignored, not part of the engine), the one that wrote
the audio test fixtures: the WAVE bytes by hand, the Vorbis bytes with `OggVorbisEncoder` 1.2.2 (MIT, Steve
Lillis), which is a scratch encoder and never a dependency of the engine. The recipe above is the whole of
what it was told; how the encoder's lead-in of silence is measured is in `work/engine-audio/progress.md`.
