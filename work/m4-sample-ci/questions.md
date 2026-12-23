# Questions for the owner

No question is parked: no task is blocked on you.

## A1 (T3, 2026-12-22): The ARM Linux machine renders no sample picture of its own
**Question:** Does the check job's fourth machine, ARM Linux, capture and compare the sample's two pictures
as Windows, Linux x64 and the Mac do?
**Options:** (a) Capture on the three systems the goal names, and leave ARM Linux to the gate and the
cross-machine hash comparison it is in the matrix for. (b) Capture on ARM Linux too, which needs two more
committed references, their provenance and their own repeated-capture evidence - work the goal does not ask
for and whose pictures nobody has looked at.
**Chosen:** (a). The goal states Windows x64, Linux x64 and macOS ARM64 on every push and exactly six stored
references, and it never names ARM Linux; that machine joined the matrix for the x64 against ARM64 equality of
the hash trail, which this goal leaves untouched. Each of the three named systems still fails if it cannot
render, and no platform the goal names is skipped.
**To change it later:** Two reference PNGs with provenance, a repeated-capture measurement on that machine and
one flag in the check matrix that turns its capture steps on. No comparator or helper change.

## A2 (T1, 2026-12-22): The capture helper's own tests run in the slow tier, not the fast one
**Question:** T1's last criterion asks that the helper's tests run "at a small picture size inside the fast-test
limit". Starting pwsh costs about a second before the sample has drawn anything, and these tests start pwsh and
then a second process inside it. Should they be fast-tier tests?
**Options:** (a) Keep the small picture size the criterion asks for (320x192, the size `SampleSceneContentTests`
already uses) and mark the class `[Category("Slow")]`, as every other test of a `.github/*.ps1` helper in this
repo already is (`SampleValidationTests`, `CompareTrailsTests`, `FullSizeAcceptanceVerdictTests`, whose comment
is "Starting pwsh takes about a second each time"). (b) Drive the helper's logic from C# instead of running the
script, so the test fits under a second - which would stop testing the script CI actually runs, and the script
is the thing that can rot.
**Chosen:** (a). The intent of the criterion is that the tests do not render 1440p pictures, and they do not:
the picture is 320x192 and the two processes are what costs the time. Making them fast would mean not running
the script, and the whole point of these tests is that the step CI runs cannot quietly stop checking something.
Fifteen tests, 38 s together, in `check.ps1 -Full` and CI.
**To change it later:** Nothing to redo if the owner is happy; if he wants them fast, the report-reading half
would move into a C# helper the script shells out to, and the script's own cases would stay slow anyway.

## A3 (T2, 2026-12-22): No difference picture when the two pictures are of different sizes
**Question:** T2's fourth criterion asks for a pixel difference image "when, and only when, the comparison
fails". A comparison also fails when the reference and the render are of different sizes, and two pictures of
different sizes have no per-pixel difference to draw. What should the comparison write then?
**Options:** (a) Write no difference picture, and say both sizes in the report and in the text line, so the
reason is in the output rather than in an image nobody can read. (b) Draw the overlap of the two sizes and
leave the rest black, which invites reading a picture that quietly dropped rows or columns. (c) Draw the
larger size with the missing region filled, which is the same problem with more code.
**Chosen:** (a). A size mismatch is a different failure from a pixel mismatch: nothing about it is easier to
see as an image, and both widths and heights are already in the report (`referenceWidth`, `referenceHeight`,
`actualWidth`, `actualHeight`) and in the text line, which names both sizes. The difference picture stays what
it says it is: every channel of every pixel that differs, at the size both pictures share.
**To change it later:** One branch in the command and one test. No format or report change: the report already
carries both sizes.
