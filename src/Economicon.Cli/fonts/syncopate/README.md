# Syncopate

`Syncopate-Regular.ttf` is the real TrueType font the text tests read. It comes from Google Fonts
(`https://github.com/google/fonts/tree/main/apache/syncopate`, downloaded 2026-12-11), is licensed
under the Apache License 2.0 (`LICENSE.txt` beside it), and was picked because it carries kerning
the engine's rasterizer actually reads: GPOS pair lookups with `valueFormat1 == 4`, and a legacy
3290-pair `kern` table as the fallback path. Its kerning is whole pixels from 16 px up, so a
kerning test can assert a non-zero advance.

SHA-256 of the font file: fcbb10798b80c981afabaa1055bde2ee29b283069b44cdfc68457e903a056ac1
