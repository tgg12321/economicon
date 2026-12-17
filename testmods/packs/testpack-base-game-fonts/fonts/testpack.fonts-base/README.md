# The base pack's fonts

`body.ttf` is a box font file (`tests/Economicon.UI.Tests/BoxFontFile.cs`), the cheap stand-in the pack
tests that only need a resolution order or an error case read.

`real.ttf` is Chewy Regular, a real TrueType font the FontStashSharp-backed rasterizer reads, so a test can
draw a pack-loaded font and look at the pixels. It comes from Google Fonts
(`https://github.com/google/fonts/tree/main/apache/chewy`, downloaded 2026-12-14) and is licensed under the
Apache License 2.0 (`LICENSE.txt` beside it). It was picked because its advances are far from those of
Ultra, the font the mod pack replaces it with: "Hi" at 16 pixels is 10 wide here and 18 there, so a width or
a column of pixels says which of the two files was read.

SHA-256 of `real.ttf`: 7cf75ea288f82fd20badea8ab4da7a656a96a7277c170811e813b3d3d6294147
