<!-- SPDX-License-Identifier: AGPL-3.0-only -->
# The data mod's sounds, and how they were made

Written by code, as the scene pack's are, and under this repository's licence, AGPL-3.0-only. Each is 0.15
seconds, stereo, 48,000 Hz, 16-bit, at 0.8 of full scale under a raised-cosine envelope, from the same
throwaway tool (see `samples/SampleScenePack/audio/README.md`).

- `chime.wav`: 440 Hz on the left and 660 Hz on the right. It sits at the path the scene pack's own chime
  has, so a load that has this mod plays this file for the scene pack's sound ID and the scene pack's file for
  nothing at all: that is what a data mod replacing a sound looks like.
- `bell.wav`: 330 Hz on both channels. A sound only this mod ships, under this mod's own ID.
