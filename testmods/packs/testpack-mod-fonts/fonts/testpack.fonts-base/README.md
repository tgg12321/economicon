# What this mod replaces in the base pack's fonts

Both files sit under the base pack's font folder, so the layered lookup hands them out in place of the base
pack's own: that is how a mod replaces a font by ID.

`body.ttf` is a box font file whose narrowest box is wider than the base pack's, for the pack tests that
only need a laid-out width.

`real.ttf` is Ultra Regular, the real replacement for the base pack's Chewy. It comes from Google Fonts
(`https://github.com/google/fonts/tree/main/apache/ultra`, downloaded 2026-12-14) and is licensed under the
Apache License 2.0 (`LICENSE.txt` beside it). "Hi" at 16 pixels is 18 wide in it and 10 in Chewy, and its
letters are far enough apart that the drawing puts pixels in columns Chewy never reaches.

SHA-256 of `real.ttf`: 9ee63cffbc379e5d4eb5fed6a0b94b770da919497e5cba4a227a6393dae0939e
