# Progress

## Planned 18 tasks (plan, 2026-12-08)

`plan.json` holds the plan: the nine *Done when* items of goal.md as outcomes, and 18 tasks whose acceptance
criteria trace back to them.

Order and why:

1. **T1** is the spike goal.md's *Approach* step 1 asks for: a throwaway Release prototype times at least two
   real counter-based candidates on the `rng-draws` shape (a fresh stream derived for every draw) and screens
   each for correlation between neighbouring keys, before any public surface is built on one. The keying
   scheme is settled in the same task because the neighbour screens measure the function and the keying
   together, not apart.
2. **T2 to T4** build the namespaced ID before the streams, because a stream is keyed by a system's ID: the
   rule and parsing, then ordinal order and the 64-bit key, then the engine's existing `pack:name` checks
   move onto the same rule.
3. **T5 to T7** build the stream and its three draw kinds, the 64-bit draw first because the range draw and
   the `Fixed64` draw both sit on it.
4. **T8** lands the fingerprint as soon as all three draw kinds exist, so the three CI machines are compared
   from the first draws on, with a row per draw kind so a later piece adds a row instead of changing an
   expectation (questions.md, A3). **T9** adds the quality tests beside it.
5. **T10** measures the entity ID layout and the allocator's reuse order before either is written, because
   later children read that layout (goal.md, *Risks and unknowns*); **T11 and T12** then build the type, the
   allocator, its limits and its soak.
6. **T13** adds the allocator's fingerprint row and the test that keeps floating point, `System.Math` and
   `System.Random` out of all three.
7. **T14 to T16** add the two engine scenarios and the mod's use of all three with its own scenario;
   **T17** records the first baselines on the owner's PC and **T18** proves both gates, the sibling game
   repo and CI.

Five assumptions are logged in questions.md (A1 to A5); no question is parked, so every task is workable.

### Two risks goal.md lists are already retired, before any task runs

- ***Approach* step 0 is done.** This branch already carries the merge of `main` that brought
  `m1-fixed-math`: `Fixed64` is in `Economicon.Core` as a Q32.32 `readonly struct` with `Zero`, `One`,
  `MinValue`, `MaxValue`, `Epsilon`, the comparisons, `Raw` and `FromRaw(long)`. No task waits on it, and
  goal.md's grant to declare a raw-bits constructor is not needed, because `FromRaw` is the shipped way in.
  T7 records that in its own decision record, where the `[0, 1)` draw uses it.
- **The 64x64->128-bit product does not need the banned `System.Math`.** `Fixed64.WidenedProduct`
  (`src/Economicon.Core/Fixed64.Multiply.cs`) already takes it with `(UInt128)(ulong)left * (ulong)right`
  plus two sign corrections, and `m1-fixed-math`'s T1 measured that reaching the same single widening
  instruction on x64 and ARM64. So a candidate that needs a wide multiply is buildable in tier L, and
  `quality/approved-exceptions.txt` (which no goal can grant) is not in the way. T1 states this in its
  record.

## T1 (2026-12-08): the spike that chose the random function and how a stream is keyed

No engine code changed. The prototype is throwaway under git-ignored `tmp/t1/` (questions.md, A2): `spike/`
(the candidates, the timing loop and the screens) and `kat/` (the search that pinned Philox's constants
against its own known-answer vectors).

### Decision: which counter-based function, keyed how, gives a fresh stream and a draw in 7 ns without correlating neighbouring keys (T1, 2026-12-08)

**Options**

1. **`squares64`** - Widynski's counter-based middle-square, 5 rounds, 64-bit output. Six 64x64->64
   multiplies, no widening multiply at all. Published tests: 300 BigCrush runs with random keys; 300
   PractRand runs to 256 GB and 25 to 32 TB; and - the ones that matter for this goal - "inter-stream
   correlation tests, subset of counter space tests, counter tests with increments other than one,
   bits-reversed tests, and a basic uniformity test, all with no failures", plus a "key counter" mode test
   suggested by Philox's own author, run with the counter fixed at zero and only the key changing, which also
   passed. The 64-bit version was "subjected to the same tests as the 32-bit version" with 25 PractRand runs
   to 32 TB. One billion numbers took 1.35 s against Philox's 2.29 s on the author's i7-9700.
2. **Philox-4x64-10** - D. E. Shaw Research's counter-based SP network: a 256-bit counter and a 128-bit key,
   ten rounds of two 64x64->128 multiplies. Published tests: every PRNG in the paper is run through
   SmallCrush, Crush and BigCrush over "all representative parallel sequences", "at least 89 x 212 = 18868
   tests with 89 x 457 = 44786 p-values", and a generator that passes them all is called Crush-resistant.
   Those sequences include strided counters with strides {1, 4, 31415, 10000000, 2^16, 2^32, 2^64, 2^96},
   gray-coded and constant-Hamming counters, and "key counter" sequences "in which the counter is fixed and
   only the key changes". Crush-resistance was verified at Philox-4x64-7, Philox-2x64-6 and Philox-4x32-7; the
   authors recommend ten rounds as a safety margin. Its attraction here is that four counter words and two key
   words hold 384 bits, so every part of a stream's key keeps its own 64 bits and nothing is folded.
3. **A counter through a 64-bit mixing finalizer** - two were tried. Evensen's `rrxmrrxmsx_0` "has passed 128
   TB of PractRand -tf 2 with a unitary counter" and shows 1 failure out of 128 subtests under his own
   RR-64-40-TF2-0.94 procedure (a rotated, optionally bit-reversed counter). `splitmix64`'s finalizer - the
   MurmurHash3 finalizer with Stafford's variant-13 constants, as printed in `splitmix64.c` - is the weaker
   one: Vigna's own table records SplitMix failing a collision test at 256 GB, and Evensen's procedure "fails
   the MurmurHash3 finalizer quickly" and "fails Variant 13 quickly too", at counters around 2^14 to 2^20.
   Neither mixer takes a key, so with a mixer every bit of stream separation would rest on the fold alone.

**Sources** (all opened in this session)

- Bernard Widynski, "Squares: A Fast Counter-Based RNG", arXiv:2004.06278v7, <https://arxiv.org/pdf/2004.06278>
  (sections 3 to 5; the `squares64` listing is on p. 4). Read as text with `pdftotext -layout`.
- J. K. Salmon, M. A. Moraes, R. O. Dror, D. E. Shaw, "Parallel Random Numbers: As Easy as 1, 2, 3", SC'11,
  <https://users.cs.utah.edu/~hari/teaching/bigdata/random123sc11.pdf> (section 2.2 for the test procedure
  and the Crush-resistance definition, section 4.3 for the Philox bijection and its multipliers).
- Random123's own known-answer vectors,
  <https://raw.githubusercontent.com/DEShawResearch/random123/main/tests/kat_vectors>.
- Sebastiano Vigna, `splitmix64.c`, <https://prng.di.unimi.it/splitmix64.c>, and the quality table on
  <https://prng.di.unimi.it/>.
- Pelle Evensen, "A better, stronger mixer and a test procedure",
  <https://mostlymangling.blogspot.com/2019/01/better-stronger-mixer-and-test-procedure.html>.

**How each is keyed.** A draw is `draw(seed, systemKey, lane, laneKind, tick, index)`, where `systemKey` is
the namespaced ID's 64-bit key (T3), `lane` is the entity number or the chunk index, `laneKind` says which of
the two, `tick` is the tick number and `index` is the draw's number within the stream. For `squares64` and the
two mixers the six parts are folded into one 64-bit counter,

```
ctr = seed*W_seed + systemKey*W_system + lane*W_lane + tick*W_tick + kindSalt + index
```

with each `W` and each `kindSalt` a different odd 64-bit constant - the SHA-512 initial hash values, the
fractional parts of the square roots of the first primes, so none of them is a number anyone chose - and
`squares64` then called as `squares64(ctr, key)` with one fixed key. Philox needs no fold: the counter words
are `(tick, lane, systemKey, index)` and the key words `(seed, kindSalt)`.

Folding to 64 bits costs nothing in quality that the output does not already cost: the draw is 64 bits wide,
so a true random function of the six parts would collide at the same 2^-64 rate per pair. What it would cost
is *structured* collisions, and those need a delta of about 2^64 in a part, because each part enters multiplied
by a different large odd constant - entity numbers and tick numbers never come within 2^24 of that. The fold
also means the mixers and `squares64` never see a unit-increment counter in the entity, tick or seed
direction: neighbouring entities are a stride of `W_lane` apart. Only successive draws of one stream
(`index`, `index+1`) hand the function a unit increment, which is the case Evensen's procedure says the
MurmurHash3-finalizer family fails and which the paper's "increments other than one" and strided-counter
tests cover for `squares64` and Philox.

**Entity and chunk streams are kept apart** by `kindSalt`: a different constant for each, added into the fold
(or carried as Philox's second key word). With the same lane number the two draws differ - checked in the
prototype for lanes 0, 1 and 2.

**The world seed is one 64-bit value.** It is carried in its own `readonly struct` over a `ulong` rather than
as a bare integer, so a seed cannot be passed where a tick or an entity number belongs - a mistake that would
silently change every draw in a world and that no test of a single draw would catch. T5 confirms the name.

**Measurements** - Release, the owner's PC (AMD Ryzen 9 9950X3D, Windows 11 Pro, .NET 10.0.404). The session
saw 16 logical processors of the chip's 32, so it was running under an affinity limit; what else the machine
was doing was not checked, which is why the median of 61 ticks is the number quoted and three separate runs
are listed. The shape is `rng-draws` exactly: 1,000,000 lanes, one system key, one tick, a fresh stream derived for every draw, one
64-bit draw from each, folded into a sum printed after the pass. 20 warm-up ticks, then 61 measured, median
reported. Three runs:

| Candidate | median (ms) | ns a draw | margin on the 6.9 ms provisional median |
|-----------|-------------|-----------|------------------------------------------|
| `squares64` | 1.122 / 1.120 / 1.118 | 1.12 | 6.2x under |
| `philox4x64-10` | 9.168 / 9.154 / 9.123 | 9.15 | **1.33x over - fails the budget** |
| `philox4x64-7` (the fewest Crush-resistant rounds) | 6.314 / 6.310 / 6.284 | 6.31 | 1.09x under, no margin |
| `rrxmrrxmsx_0` | 0.771 / 0.768 / 0.764 | 0.77 | 9.0x under |
| `splitmix64` finalizer | 0.605 / 0.603 / 0.601 | 0.60 | 11.4x under |
| the fold alone, no mixing (loop floor) | 0.901 / 0.897 / 0.895 | 0.90 | - |

The loop floor came out between the two mixers, so at this scale the fold, the loop and the cheapest mixers
are not separable: 0.6 to 1.1 ms is all one band. What the measurement does separate is the two Philox rows -
6.3 ms and 9.2 ms, both of them most of a frame for one tick's draws.

**Philox's constants were pinned against its own known-answer vectors**, because a mistranscribed Philox
would have been measured and screened as if it were Philox. The paper names the two Philox-4x64 multipliers
and the two Weyl constants without saying which goes where, and the first two guesses were wrong. A search
over the four assignments and two output orders found exactly one that reproduces all three of Random123's
`philox4x64` vectors (`0/10`, `ffff.../10`, pi digits at 7 rounds): multiplier `0xD2E7470EE14C6C93` on counter
word 0 and `0xCA5A826395121157` on counter word 2, key word 0 bumped by the golden ratio
`0x9E3779B97F4A7C15` and key word 1 by `0xBB67AE8584CAA73B`. The timing above is of that version.

**The neighbouring-key screen.** Chi-squared over 1,000,000 draws into 256 equal buckets, the bucket being
the draw's top 8 bits; 255 degrees of freedom, so a statistic under 330.6 (the 99.9th percentile, by
Wilson-Hilferty with z = 3.09023) passes. Four fixed inputs: successive draws of one stream; the first draw of
lanes 0 to 999,999; of ticks 0 to 999,999; of seeds 0 to 999,999.

| Candidate | successive | entities | ticks | seeds | |
|-----------|-----------|----------|-------|-------|-|
| `squares64` | 235.1 | 262.5 | 234.1 | 254.5 | pass |
| `philox4x64-10` | 253.6 | 293.1 | 264.4 | 233.7 | pass |
| `rrxmrrxmsx_0` | 276.2 | 286.7 | 239.5 | 249.4 | pass |
| `splitmix64` finalizer | 243.3 | 246.6 | 228.1 | 284.1 | pass |
| control: the fold unmixed | 255000000.0 | 0.1 | 0.0 | 0.1 | FAIL |
| control: one xorshift-multiply round | 0.5 | 248.5 | 255.4 | 210.2 | pass |

Every real candidate passes, and so does a single xorshift-multiply round - so a one-dimensional uniformity
test is a floor, not a discriminator. The risk goal.md names is *dependence* between neighbouring keys, which
a test of one draw at a time cannot see, so the same chi-squared was run over the joint of neighbours: 256
buckets of (top 4 bits of the draw for key `i`, top 4 bits of the draw for key `i+1`), 1,000,000 pairs, same
threshold.

| Candidate | successive | entities | ticks | seeds | |
|-----------|-----------|----------|-------|-------|-|
| `squares64` | 239.2 | 268.0 | 263.1 | 298.0 | pass |
| `philox4x64-10` | 269.5 | 227.2 | 286.5 | 238.8 | pass |
| `rrxmrrxmsx_0` | 269.5 | 249.2 | 254.7 | 244.4 | pass |
| `splitmix64` finalizer | 311.0 | 213.2 | 207.9 | 232.3 | pass |
| control: the fold unmixed | 255000000.0 | 9456870.6 | 7902942.2 | 7519523.0 | FAIL |
| control: one xorshift-multiply round | 10699634.9 | 244.1 | 265.0 | 242.7 | FAIL |

That is the screen having teeth: one xorshift-multiply round is uniform in every direction on its own, and
its successive draws are 10,699,634.9 against a limit of 330.6. The four real candidates pass both screens in
all four directions. So the screen rules out a weak mix and does not choose between strong ones; speed and
published evidence do.

**Chosen: `squares64` with a fixed key, every part of the stream key and the draw index folded into the
counter.** Why:

- It is the only candidate that is both inside the budget with room (6.2x under) and backed by a published
  test record that covers *this* use. The tests that matter here are not BigCrush on one stream - every
  candidate has that - but the ones on how the counter is walked: subsets of the counter space, increments
  other than one, bits reversed, inter-stream correlation, and the counter held fixed while the key moves.
  `squares64`'s paper reports all of them with no failures, and Philox's reports strided, gray-coded,
  constant-Hamming and key-counter sequences across 18,868 tests. A game draws by lane and by tick, which is
  exactly a strided subset of the counter space.
- Philox-4x64-10 is out on speed: 9.15 ms for one tick's million draws, against a 6.9 ms frame. Its
  seven-round form fits with 9% to spare, which is no margin at all on a machine the owner is gaming on, and
  it would mean shipping the fewest rounds its authors verified rather than the ten they recommend. Its one
  real advantage - 384 bits of input, so no fold - buys nothing, because the fold costs nothing the 64-bit
  output does not already cost (above).
- The mixers are faster still, but `rrxmrrxmsx_0`'s evidence is one author's single procedure and no BigCrush,
  and `splitmix64`'s finalizer has recorded failures (a collision test at 256 GB; Evensen's procedure fails
  the variant-13 family at around 2^16 counters). Neither takes a key, so there is no second input lane if one
  is ever wanted. `squares64` costs 0.35 ms more a tick than the better mixer and buys 300 BigCrush runs, 32
  TB of PractRand and a paper.

**The 64x64->128-bit product is not in the way, and `quality/approved-exceptions.txt` is not needed.**
`squares64` uses only 64x64->64 multiplies, so the question does not arise for the chosen function. It does
not arise for the rejected one either: the Philox prototype took its high halves with
`(UInt128)c0 * PhiloxM0` and built and ran in this session, which is what `Fixed64.WidenedProduct`
(`src/Economicon.Core/Fixed64.Multiply.cs`) already does for the same reason.

**The fold wraps on purpose.** The repo does not set `CheckForOverflowUnderflow`, and `Fixed64` detects
overflow itself where overflow would be a wrong answer. In the fold, wrapping *is* the arithmetic - it is
mixing mod 2^64, not a quantity in the game - so T5 writes it in an explicit `unchecked` block to say so.

**The budget can be tightened, and T14 sets it.** 1.122 ms is the slowest median of three runs of the exact
`rng-draws` shape, 6.2x under the provisional 6.9 ms. By the convention the two `m1-fixed-math` scenarios set
(`src/Economicon.Cli/EngineSuite.cs`: median at 1.9x the slowest median measured, 99th percentile at 2.5x the
worst, slowest tick at the 6.9 ms frame), the real scenario should land near a 2.2 ms median. T14 measures the
scenario itself - which carries the bench host's per-tick work, not only the loop - and sets the number from
that; a provisional budget may be tightened and never loosened (goal.md, *Performance*).

### Follow-ups noticed

- The prototype's loop floor (the fold with no mixing) measured slower than two of the mixers, reproducibly
  across three runs. At 0.6 to 1.1 ms for a million iterations this is code layout, not arithmetic, and it
  does not affect the choice - the candidates that lost, lost by 6x. Worth knowing if a later goal tries to
  measure something inside that band.
- `squares64` has no published known-answer vectors; the paper prints the C listing and nothing else. The
  implementation here is transcribed from that listing and frozen by T8's fingerprint, which is what keeps it
  from drifting. If the author's software download is ever reachable, a known-answer test against it would be
  a cheap extra check.

## T2 (2026-12-08): the namespaced ID, its character rule, its parsing and its pack and name

`src/Economicon.Core/NamespacedId.cs` is the public `readonly struct` holding one `pack:name`. It exposes
`Pack`, `Name` and `ToString()`, declares `MaxLength`, and its constructor is the only way in: it rejects
anything that is not `pack:name` with an `ArgumentException` whose message quotes the text and names the
reason. `tests/Economicon.Core.Tests/NamespacedIdTests.cs` has 20 cases: the three accepted shapes, every
allowed character on both sides, the exact length limit, one test per rejection reason (no colon, more than
one colon, empty pack, empty name, six forbidden characters, over the limit), null, the round trip through
`ToString()` and what the struct's default value reads as.

Equality (`Equals`, `==`, `!=`) landed here rather than in T3 because the round-trip test asserts that parsing
`ToString()` gives an *equal* ID. It is ordinal on the text by construction; T3 adds the order, the culture
proof over all three cultures and the 64-bit key.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` -> `GREEN in 12.3s` (build 7.5s, fast tests 4.3s,
guard scan 0.5s). The 20 new cases are `Economicon.Core.Tests.NamespacedIdTests`, 38 ms.

**Looked at it, not only the tests.** No `econ` verb reaches an ID yet (T4 moves the bench and metric name
checks onto this rule; nothing else in the CLI touches it), so the look was a throwaway Release program under
git-ignored `tmp/t2/look/` that printed what a developer would see:

```
ok   engine:rng-draws -> pack='engine' name='rng-draws' ToString='engine:rng-draws' roundtrip=True
ok   my_pack-2.0:some.name_1-x -> pack='my_pack-2.0' name='some.name_1-x' ... roundtrip=True
no   Namespaced ID 'rngdraws' must be 'pack:name': it has no colon. (Parameter 'text')
no   Namespaced ID 'engine:rng:draws' must be 'pack:name': it has more than one colon. (Parameter 'text')
no   Namespaced ID ':rng-draws' must be 'pack:name': its pack, before the colon, is empty. (Parameter 'text')
no   Namespaced ID 'engine:' must be 'pack:name': its name, after the colon, is empty. (Parameter 'text')
no   Namespaced ID 'Engine:rng' must be 'pack:name': 'E' at 0 is not allowed; only lowercase ASCII letters,
     digits, '_', '-' and '.' are. (Parameter 'text')
no   Namespaced ID 'engine:aaa...aaa' must be 'pack:name': it is 135 characters, over the limit of 128.
default -> pack='' name='' ToString=''
```

Every message names the reason and quotes the text, and the forbidden-character one names the character and
where it sits - which is what a modder with a typo in a 40-character name actually needs.

### Decision: what characters a `pack:name` may hold, and how long it may be (T2, 2026-12-08)

**Options**

1. **goal.md's default, taken as written**: lowercase ASCII letters, digits, `_`, `-` and `.` on each side of
   exactly one colon, at most 128 characters for the whole text. This is Minecraft's Java-Edition identifier
   rule almost exactly: its wiki lists the legal symbols as the digits `0123456789`, the lowercase letters
   `abcdefghijklmnopqrstuvwxyz`, `_`, `-` and `.`, says "The string may have at most one `:` (colon)
   character", and gives `mymap:schrödingers_var` -> "Invalid character `ö`" and `custom_pack:Capital` ->
   "Invalid character `C`" as worked examples of what it refuses. Its 1.11 history entry is "Disallowed
   uppercase characters in resource locations" - a tightening they had to make after shipping the loose rule,
   which is the direction this record is about. Minecraft sets no length limit.
2. **Allow uppercase as well** (the shape of OCI's *tag* rule, `[a-zA-Z0-9_][a-zA-Z0-9._-]{0,127}`). Nothing
   in the repo needs it except one test input (questions.md, A4). Two costs: `engine:Market` and
   `engine:market` would be different IDs forever, which is a trap for a modder reading someone else's pack
   and for anyone typing a name into the CLI; and it can never be tightened later without breaking names mods
   already ship. OCI's own *name* rule, the part that identifies a thing rather than labels it, is
   lowercase-only: `[a-z0-9]+((\.|_|__|-+)[a-z0-9]+)*(\/[a-z0-9]+((\.|_|__|-+)[a-z0-9]+)*)*`.
3. **Allow `/` in the name**, as both prior arts do for paths (Minecraft: `/` is "illegal in the namespace,
   but acceptable in the path"; OCI's name grammar allows `/`-separated components). Both allow it because
   their names address files in a tree. Nothing here does: an ID names a system, a metric or a scenario, and
   `.` already groups (`diag:system0.series0`). It can be added later without breaking a name.
4. **No length limit** (Minecraft's choice). Rejected: every error message quotes the text, every report
   column holds it, and M2 snapshots will carry the string for every dense ID, so an unbounded name is
   unbounded output in all three. OCI shows what the absence costs - its spec sets no normative name limit and
   then has to carry an implementers' note that "Many clients impose a limit of 255 characters" on the
   hostname plus name, and advise registries to stay under a limit the spec never states.

**Sources** (both opened in this session)

- Minecraft Wiki, "Identifier" (redirected from "Resource location"), <https://minecraft.wiki/w/Identifier>:
  the `namespace:path` form, the legal symbol list, the one-colon rule, the invalid-character examples, `/`
  allowed in the path only, and the 1.11 entry disallowing uppercase.
- OCI Distribution Specification, <https://raw.githubusercontent.com/opencontainers/distribution-spec/main/spec.md>:
  the `<name>` regular expression (lowercase-only), the tag rule "MUST be at most 128 characters in length"
  with `[a-zA-Z0-9_][a-zA-Z0-9._-]{0,127}`, and the implementers' note about the 255-character client limit.

**Chosen: option 1, goal.md's default exactly** - lowercase ASCII letters, digits, `_`, `-`, `.`, one colon,
both sides non-empty, at most 128 characters including the colon. Why:

- **It can only be loosened.** Every name legal under this rule stays legal under any looser one, so adding
  uppercase or `/` later breaks nothing that exists. Going the other way breaks every mod that used what was
  allowed - which is exactly the migration Minecraft had to run in 1.11. A rule is a promise to modders, and
  the safe direction for a promise is the narrow one.
- **One spelling per thing.** With no case to vary, an ID has exactly one text, so the ordinal comparison T3
  builds on is the only comparison anyone needs, and `engine:Market` cannot shadow `engine:market` in a report,
  a save or a log.
- **The limit is generous and bounded.** The longest `pack:name` in the repo today is 20 characters
  (`economicon:diag-load`, `diag:system9.series9`), so 128 is over six times the longest real name, and it is
  the same number OCI chose for the one identifier it does bound. 128 also keeps the whole ID inside one line
  of an error message and one column of a report.
- **The reasons are separate on purpose.** Six rejection reasons, each with its own message and its own test,
  because the author of a bad name is usually a modder with no access to our code: "it has more than one
  colon" and "'E' at 0 is not allowed" are fixable; "invalid ID" is not.

**To change it later:** loosening the character set or raising the limit is a one-line change to
`NamespacedId` plus the test cases that pin the refusals; no name already in use would move. Tightening it
would need a migration for every pack, which is the whole reason it starts strict.

## T3 (2026-12-08): the ID's ordinal order and the 64-bit key every machine agrees on

`NamespacedId` gained `CompareTo` (and, because the analyzers require them of a comparable type, `<`, `<=`,
`>` and `>=`), a `Key` property holding one 64-bit number, and a `GetHashCode` that comes from the key rather
than from the runtime's salted string hash. Order and equality are ordinal over the **whole text, the colon
included** - not the pack and then the name; the two disagree (`engine-x:a` before `engine:z`, because `-`
comes before `:`), so a test pins the choice.

Three test files land with it: `NamespacedIdOrderTests` (18 cases: the order, the operators, the four pairs
where a byte order and a language's order disagree, the sort, the three cultures, the Turkish dotless i and
its capital), `NamespacedIdKeyTests` (17 cases: the nine pinned key constants, neighbouring names, the
default's zero key, the three cultures, the allocation test and the process-stable hash code) and
`OrdinalTextInNamespacedIdTests` in the quality suite (5 cases, below).

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` -> `GREEN in 11.6s`;
`pwsh -NoProfile -File scripts/check.ps1 -Full` -> `GREEN in 74.1s` (build 9.3s, all tests 64.2s, guard 0.6s).
`dotnet test tests/Economicon.Core.Tests --filter FullyQualifiedName~NamespacedId` -> 57 passed, 35 ms.

**Both new guarantees were checked by breaking them.**

1. One bit of the first Moremur multiplier (`0x3C79AC492BA7B653` -> `...652`): all nine
   `Key_OfAnId_IsTheNumberEveryMachineAgreesOn` cases and the hash-code test went red
   (`Expected: 16085170485894198159 But was: 14285860787067647325` for `engine:rng-draws`).
2. `string.CompareOrdinal` -> `string.Compare(..., StringComparison.CurrentCulture)`: **every order test still
   passed.** That is not a weak test, it is the build: `InvariantGlobalization` is on
   (`quality/Economicon.props`), so in this test host every culture compares like the invariant one and a
   culture-aware call cannot be caught by running it. A game that hosts the engine without that switch would
   get the language's order instead. So the guarantee is made where it can be seen - in the source:
   `CultureSensitiveTextUse` scans `NamespacedId`'s sources (found by their declaration, not listed) for a
   culture, a case folding, `string.Compare(` or any `StringComparison` that is not plain `Ordinal`, reusing
   the existing `CSharpCode` comment-and-literal stripper. With mutation 2 in place it goes red:
   `NamespacedIdSources_CompareAndFoldTextByItsBytesAlone` -> "A language's rules reach the identity of an ID".

**Looked at it, not only the tests.** No `econ` verb reaches an ID yet (T4 moves the bench and metric name
checks onto this rule), so the look was a throwaway Release program under git-ignored `tmp/t3/look/`:

```
ID                            key                  hash code
engine:rng-draws              0xDF3A01558352338F    1550332634
engine:entity-ids             0x71F1194E9028E3AA    -505808156
diag:system0.series0          0x9B6B20E222352C6D   -1185018737
diag:system1.series0          0xD26D91632ED5F6D8     -55023685
engine:_a                     0xFEDAEC4DFEBB03EF       6418338
engine-x:a                    0x5D25E071D1F955CE   -1931692609

sorted: a:b < diag:system0.series0 < diag:system1.series0 < economicon:diag-load < engine-x:a < engine:_a
        < engine:aa < engine:entity-ids < engine:rng-draws < engine:z < testmod:pricing
default: key=0 text='' sorts first=True
engine:tick vs engine:tock keys differ in 25 of 64 bits
```

The keys are the numbers the tests pin, `engine-x:a` sorts before `engine:_a` (whole-text order), the default
value has no key and sorts first, and two names a character apart differ in about half their bits.

### Decision: how an ID's 64-bit key is computed (T3, 2026-12-08)

The key is every tick's version of the ID: a stream keyed by a system's identity takes this number, never the
text (goal.md, *Performance*). It is part of every draw of every world and, with M2, of every saved replay, so
it is settled once and frozen by T8's fingerprint.

**Options**

1. **FNV-1a 64 over the text's bytes, then Moremur as the finalizer.** FNV-1a is two operations a byte, fully
   specified with fixed constants, and its draft says it has "exceptional dispersion", "particularly
   well-suited for hashing nearly identical strings" - which is this use exactly
   (`diag:system0.series0` beside `diag:system1.series0`). It cannot be used raw, and the draft says why: in
   section 7.1, "the least significant bit of a direct FNV hash is the XOR of the least significant bits of
   every input byte", with bits 2 to 7 carrying "a similar weakness". A stream key folds the whole 64 bits, so
   a key whose low bits are a parity of the name would put neighbouring names' streams close together. Moremur
   fixes that: it is Pelle Evensen's 2019 Murmur3-shaped mixer, searched with a CUDA hill climber against 1st
   to 4th order avalanche and then measured with his RRC-64-40-TF2-0.94 procedure (reversed, rotated,
   complemented 64-bit inputs, 2^40 bytes of PractRand 0.94 with `-tf 2`, 256 subtests). His Table 1 gives the
   PractRand failure length by increment, log2 bytes, as Murmur3 / Variant13 / Moremur: 2^17 / 2^19 / 2^33 at
   gamma 1, 2^17 / 2^17 / 2^34 at gamma 3, 2^25 / 2^30 / >2^46 at gamma `0x1111111111110001`,
   2^30 / 2^33 / >2^46 at gamma `0x7f7f7f7f33333333`. He calls it "statistically closer to a pseudo-random
   permutation than the ones used in SplitMix64, java.util.SplittableRandom and java.util.ThreadLocalRandom"
   and "a statistically stronger but equally fast mixer". He is explicit that it is not perfect - "Moremur
   still fails RRC-64-40-TF2-0.94 but far from as badly as the earlier constants do" - which is the honest
   bar for a finalizer, not a generator. Cost: about 15 lines, no table, no allocation, 64x64->64 multiplies
   only.
2. **xxHash64, hand-written.** Stronger pedigree as a string hash, and its spec promises what we need: "a
   given variant shall produce exactly the same output, irrespective of the cpu / os used" and "the result
   remains identical whatever the endianness and width of the cpu is". Rejected on two counts. It is roughly
   100 to 150 lines (four accumulators, 32-byte stripes, the convergence and merge, the length add, three
   remaining-byte loops, the avalanche) - the wrong side of the build-or-adopt line (`docs/agents/workflow.md`),
   which would make it a package question for the owner rather than a task. And its spec "publishes no test
   vectors and no reference checksums", so a hand-written copy could not be proven right here without the
   reference library; the spec itself makes only general quality claims and points at no SMHasher run.
3. **`System.IO.Hashing`'s `XxHash64`.** A real package and the usual way to do this job - but a new package
   is the owner's decision (goal.md, *Owner decides*; design section 11 says build it ourselves), and option 1
   is a small, closed piece of work, so no question needs parking.
4. **`string.GetHashCode`.** Ruled out by goal.md and by the determinism rule: the runtime salts it per
   process, so the same ID would key different streams in two runs of the same game.
5. **Reuse `squares64`** (T1's chosen generator) as the finalizer. Rejected: it takes a counter and a key,
   not a hash to mix, and tying the ID's key to the generator means a future change to either moves both. They
   are frozen separately by T8's fingerprint rows.

**Sources** (both opened in this session)

- IETF draft-eastlake-fnv-21, *The FNV Non-Cryptographic Hash Algorithm*, 7 January 2024, published as
  RFC 9923, <https://datatracker.ietf.org/doc/html/draft-eastlake-fnv-21>: the FNV-1a loop (xor then
  multiply), the 64-bit prime `0x00000100000001B3` and offset basis `0xCBF29CE484222325` (section 5), the
  octet-wise definition, the little-endian representation rule (section 2.3), the dispersion claims
  (section 1) and the low-bit weakness (section 7.1).
- Pelle Evensen, *Stronger, better, morer, Moremur; a better Murmur3-type mixer*, 16 December 2019,
  <https://mostlymangling.blogspot.com/2019/12/stronger-better-morer-moremur-better.html>: Moremur's
  constants and shifts, the search method, the RRC-64-40-TF2-0.94 procedure and Table 1 above.
- xxHash specification 0.2.0, <https://raw.githubusercontent.com/Cyan4973/xxHash/dev/doc/xxhash_spec.md>:
  XXH64's stages and constants, its platform-independence promise, and the absence of test vectors.

**Chosen: option 1.** `KeyOf` is FNV-1a 64 over the text's characters - the rule keeps every one of them to
ASCII, so a character *is* its octet and the draft's little-endian question never arises - followed by
Moremur's five operations, in one `unchecked` block because mixing modulo 2^64 is the arithmetic here and not
a quantity that could overflow (the same reasoning as T1's fold).

**The implementation was checked against an independent one, not against itself.** The nine key constants the
tests pin were computed by a throwaway Python reference under git-ignored `tmp/t3/key_reference.py`, written
from the two sources above. Its FNV-1a stage reproduces all three known answers the draft's Appendix C lists:
`""` -> `0xcbf29ce484222325`, `"a"` -> `0xaf63dc4c8601ec8c`, `"foobar"` -> `0x85944171f73967e8`. The C# type
then matched the reference on all nine IDs with no adjustment, so two implementations written from the same
published constants agree, and the FNV half of each is pinned to published vectors.

**What a collision would mean, and how likely it is.** Two IDs with one key would share one random stream:
their draws under the same seed, entity and tick would be identical, which for two systems means correlated
decisions where there should be none. Nothing else breaks - registries key by the ID itself, and reports and
saves carry the text (moddability rule) - so a collision is a quality fault, not a lookup fault. At 64 bits
the birthday chance is about 2.7e-12 for 10,000 IDs in one run and still under 3e-8 for 1,000,000, which is
far below the chance of the hardware getting a multiply wrong. No check for it is built here: M3's content
database assigns dense integer IDs and is the right place to notice two names that collide, if a goal ever
wants one.

**To change it later:** the key is frozen by T8's fingerprint row for the ID keys, so changing either stage
means re-recording that constant - the owner's decision - and every world's draws and every saved replay
would differ. Within this goal, the nine constants in `NamespacedIdKeyTests` and the reference script are what
would have to be recomputed.

### Follow-ups noticed

- `CultureSensitiveTextUse` scans only `NamespacedId`'s sources today. The same hazard reaches any engine code
  that compares text for identity (metric and scenario names once T4 moves them onto the rule, later def
  names). Widening the scan to every tier L source is a goal of its own, next to T13's floating-point scan.
- The quality suite now has two source scans of the same shape (`FloatingPointUse`, `CultureSensitiveTextUse`)
  and two finders (`FixedMathSources`, `NamespacedIdSources`). If a third arrives, one finder taking the
  declaration and one scan taking a regex would replace all four.

## 2026-12-08 - T4: the engine's own `pack:name` checks moved onto the ID rule

The two places the engine already checked a `pack:name` - a benchmark scenario's name
(`BenchmarkScenario`) and a metric's name (`MetricSampler`) - now go through `NamespacedId`'s rule, and the
internal `PackName` helper (one line: one colon, not at either end) is deleted. The engine has one rule for
every name a pack brings, and each caller's message names the reason: `Benchmark scenario 'testmod:Workshop'
must be named 'pack:name': 'W' at 8 is not allowed; only lowercase ASCII letters, digits, '_', '-' and '.'
are.`

`NamespacedId` grew one internal member for it, `ReasonItIsNotAnId`, which returns the reason as a phrase or
null; the constructor throws on it. Nothing public was added, so `PublicAPI.Unshipped.txt` is untouched.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` -> `GREEN in 8.1s`;
`pwsh -NoProfile -File scripts/check.ps1 -Full` -> `GREEN in 74.3s` (build 9.1s, all tests 64.5s, guard 0.7s).
Tests: `Constructor_NameNotPackName_ThrowsNamingTheScenario` and
`CreateCounter_NameNotPackName_ThrowsNamingTheMetric` now carry the expected reason per case and gained the
two the stricter rule adds (an uppercase letter, a space), with
`Constructor_NameOverTheIdLengthLimit_ThrowsNamingTheLimit` and
`CreateCounter_NameOverTheIdLengthLimit_ThrowsNamingTheLimit` beside them for the 128-character limit. The
four tests of `NamesAlreadyInUseTests` (new, in `Economicon.Cli.Tests`, which sees both the CLI and TestMod)
read every `pack:name` the repo already uses as an ID: the engine suite's three scenario names, the mod's two,
the engine's hundred `diag:system<n>.series<n>` metric names and the mod's two. All pass unchanged.

**Looked at it, not only the tests.**

```
dotnet run -c Release --project src/Economicon.Cli -- bench engine     -> exit 0
ok engine:diag-load:  median 65200 ns, 99th percentile 78200 ns, maximum 246900 ns, hitches 0, bytes 0
ok engine:fixed-math: median 1478600 ns, 99th percentile 1552300 ns, maximum 1572400 ns, hitches 0, bytes 0
ok engine:dmath:      median 4533900 ns, 99th percentile 4779700 ns, maximum 4789500 ns, hitches 0, bytes 0
3 scenarios: 3 passed, 0 failed.

dotnet run -c Release --project src/Economicon.Cli -- diag --json --runs tmp/t4/runs  -> exit 0
metrics.json: 100 series, diag:system0.series0 .. diag:system9.series9; none the rule rejects
```

So both verbs still name and report everything they did, through the stricter rule.

### Decision: what happens to the two tests whose inputs the rule now rejects (T4, 2026-12-08)

Two tests in `MetricJsonTests` fed names the rule refuses. Both kept their expectations and their method
names; only their inputs changed. No test was deleted, skipped or loosened, and nothing under `quality/`
was touched.

1. **`Write_SeveralSeries_WritesThemInOrdinalOrderOfTheirNames`** fed `B:widgets` beside `a:widgets` and
   `b:widgets` to prove the report sorts series by their bytes and not by a language's rules (questions.md,
   A4). An uppercase pack is exactly what the rule rejects, so the input had to change to a legal name that
   sorts before `a:widgets` by byte but *not* under a culture-aware comparison - otherwise the test would
   still pass if the sort became culture-aware, and would prove nothing.

   **Measured, not assumed.** The engine builds with `InvariantGlobalization` on, so the test host cannot tell
   the two apart (progress.md, T3). A throwaway program under git-ignored `tmp/t4/culture/` with
   `InvariantGlobalization` off and ICU present compared each candidate with `a:widgets`:

   | candidate | by byte | en-US | tr-TR |
   |-----------|---------|-------|-------|
   | `B:widgets` (the old input) | before | after | after |
   | `_a:widgets` | before | before | before |
   | `0a:widgets` | before | before | before |
   | `-a:widgets` | before | before | before |
   | `.a:widgets` | before | before | before |
   | `a-b:widgets` | before | before | before |
   | **`a.b:widgets`** | **before** | **after** | **after** |

   So A4's expectation that `_`, `.`, `-` and the digits all disagree with a language's order is wrong for a
   leading one: ICU sorts them before a letter as a byte order does. Only `a.b:widgets` disagrees, because the
   `.` falls against the colon of `a:widgets` rather than against a letter: by byte `.` (0x2E) comes before
   `:` (0x3A), while ICU puts the longer name after. `a.b:widgets` is the input, and the test keeps its teeth.

2. **`Write_NameWithCharactersJsonMustEscape_EscapesThem`** fed `testmod:say "hi" \ tab<tab>here<newline>
   next<0x01> é` to prove the report escapes what JSON must escape. The rule allows none of those characters,
   and the escaping is `Utf8JsonWriter`'s own (no code of ours), so that behaviour can no longer be reached
   through the public API: `MetricJson` writes only series names, and a series name is now an ID. The test
   proves the boundary that replaced it - the metric is refused where it is made, and a name using every
   character the rule allows (`abcdefghijklmnopqrstuvwxyz0123456789_-.:a-b.c_d0`) is in the report's bytes as
   itself, with no escape anywhere in the output. That is stricter than before about the legal name and still
   fails if a name JSON must escape were ever accepted. Its method name stayed: `check.ps1` reads a renamed
   test as a removed one and puts it to the owner (questions.md, A7).

### Follow-ups noticed

- `MetricSampler.CreateMeter` takes a meter name (`"testmod"`, `"diag"`) that nothing validates. It is a pack
  name, not a `pack:name`, and it never reaches the report - the series carry the full ID - so no rule was
  put on it here. If a later goal gives a pack an identity of its own, the meter name is where it belongs.
- `NamesAlreadyInUseTests` lists the four places names are created today. Each registry a later child adds
  (systems, defs) should check its own names, as goal.md says, rather than be added to this list.

## 2026-12-08 - T5: the random source, derived from its key, giving 64 random bits

`Economicon.Core` gained `WorldSeed` (`src/Economicon.Core/WorldSeed.cs`) and `RandomSource`
(`src/Economicon.Core/RandomSource.cs`): the stream type design section 4.5 calls for, built exactly as T1's
decision record chose - every part of the key times its own odd "nothing up my sleeve" weight, plus the salt
that says whether the lane is an entity or a chunk, plus the draw's index, all folded into one 64-bit counter
and put through Widynski's `squares64` with one fixed key. T1's record is the decision; nothing about the
function or the keying changed between the prototype and the real type. What the real type added is the two
things the prototype had no reason to have: `WorldSeed` as a type of its own (T1 reserved the name for this
task), and the lane kinds as two factory methods, `ForEntity` and `ForChunk`, rather than a salt the caller
passes - a caller cannot now hand in the wrong salt, and nothing in the public surface says "salt" at all.

**Three things the task settled.**

- **The type is `RandomSource`, not `RandomStream`.** CA1711 reserves the `Stream` suffix for byte streams and
  is a build error here; the first build said so (`error CA1711: Rename type name RandomStream so that it does
  not end in 'Stream'`). The design doc's word for the thing is "stream" and the goal's text uses it; the type
  is named `RandomSource` and its summary says it is design section 4.5's stream, so the word is still
  findable from the code.
- **A source is a mutable struct.** It holds one `ulong` - the folded key plus the draws already taken - and
  `NextBits()` advances it. A `readonly struct` would need the caller to carry the draw index, which is the
  mistake the type exists to prevent. Copying a source copies its position, which the remarks say.
- **The system part is proven with one thousand IDs a character apart, not with "one higher".** The acceptance
  asks for each part of the key changed by one. The seed, the entity, the chunk and the tick are numbers and
  are tested exactly that way. A system ID is not a number: its key is FNV-1a with Moremur over the text (T3),
  so no pair of legal IDs one apart in key can be found. The test uses the neighbours a system really has -
  `engine:sys0` to `engine:sys999`, a character apart - and requires all thousand first draws to be different.

**The draws are pinned by a second implementation, in another language.** T1's follow-up noted that
`squares64` has no published known-answer vectors, so a mistranscribed round would have been measured,
screened and shipped as if it were `squares64`. The fold and the five rounds were therefore written a second
time, in Python, from Widynski's listing (`tmp/t5/reference.py`, throwaway, questions.md A2), and the seven
numbers it produced are the `[TestCase]` rows of
`RandomSourceTests.NextBits_OfAnEntityKeyNamedInTheTest_IsTheNumberEveryMachineAgreesOn` and its chunk and
second-draw siblings. The C# matched all seven first time. The edges are among them: seed 0 and
`ulong.MaxValue`, tick 0 and `long.MaxValue`, and entity -1, which the fold takes as a 64-bit pattern rather
than refusing it.

**Evidence.**

- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 11.9s` (build 7.0s, fast tests 4.2s, guard scan 0.7s).
- `dotnet test tests/Economicon.Core.Tests --filter "FullyQualifiedName~RandomSource|FullyQualifiedName~WorldSeed"`:
  22 passed. The acceptance criteria against the tests that prove them:
  - the same key drawn in any order: `NextBits_OfTheSameKeysDrawnInReverse_IsWhatDrawingThemInOrderGave` and
    `NextBits_OfTheSameKeysFromEightThreadsAtOnce_IsWhatOneThreadGave`, both over 10,000 generated keys;
    `NextBits_FromASecondStreamWithTheSameKey_WalksTheSameSequence` for the n-th draw being a function of n.
  - each part of the key reaching the draw: `NextBits_OfOneThousandNeighbouringSeeds_...`, `...Ticks_...`,
    `...Entities_...`, `...Chunks_...` and `NextBits_OfOneThousandSystemIdsACharacterApart_...`, each
    requiring a thousand neighbouring first draws to be all different.
  - entity and chunk kept apart: `NextBits_OfAChunkAndAnEntityCarryingTheSameNumber_AreDifferentNumbers`, over
    the same thousand numbers, requiring the two sets to share nothing.
  - zero bytes: `RandomSourceAllocationTests.ForEntity_AndTheDrawsFromIt_AfterWarmUpAllocateNothing` and the
    chunk one, 1,000 warm-up and 100,000 measured runs each through `Economicon.Testing.Allocation`.
- **Each sensitivity test was shown to have teeth.** Six mutations of `RandomSource.cs`, each built and run
  (and reverted):

  | Mutation | What the suite did |
  |----------|--------------------|
  | the seed's weight is 0 | 1 failed: the neighbouring-seeds test |
  | the system's weight is 0 | 1 failed: the system-IDs test |
  | the lane's weight is 0 | 2 failed: neighbouring entities and neighbouring chunks |
  | the tick's weight is 0 | 1 failed: the neighbouring-ticks test |
  | one salt for both lane kinds | 1 failed: the entity-and-chunk test |
  | the counter never reaches `squares64` | 7 failed, including the known-answer rows |

  (Four other mutations - deleting a term of the fold outright, and dropping the `_counter++` - do not build:
  the unused constant, parameter or field is itself a build error, which is a check of its own.)
- New public members are declared in `src/Economicon.Core/PublicAPI.Unshipped.txt` (the file goal.md grants):
  `WorldSeed` with its constructor and `Value`, `RandomSource` with `ForEntity`, `ForChunk` and `NextBits`.
- `pwsh -NoProfile -File scripts/check.ps1 -Full`: `GREEN in 108.3s` (build 9.0s, all tests 97.9s, guard scan
  1.4s). Before this task the full gate was 107.0s (T4), so the new tests cost about a second.

**Looked at, not only tested.** Nothing here holds world state, and goal.md puts an `econ` verb for draws out
of scope, so the real type was run through a throwaway program against the Release build of
`Economicon.Core` (`tmp/t5/look`, `dotnet run -c Release --project tmp/t5/look`):

```
seed 99, tick 1000, system engine:rng-draws (key DF3A01558352338F)
  entity 0: EF4C77B191193C64 614B3D7BE5C33296 D3B2CC765FCA2925   | chunk 0: 73515F38E236AD69
  entity 1: 18F5CD1960D9DF1D 1273FC304217DF70 3A95AE3F23D060CB   | chunk 1: 03F102AA2ACB362D
  entity 2: F0689D4A859E9F9A 89733EEDDCB27B24 6749D410B6E08461   | chunk 2: E6CCE63B46BED274
the same entity and tick under a mod's system testmod:pricing (key 26B7AD24345750D5)
  entity 0: engine EF4C77B191193C64  mod D584B1F7427CF8C8
  entity 1: engine 18F5CD1960D9DF1D  mod 11049D02C16910D8
the same key on this machine, drawn twice and from eight threads
  one thread 642A74E6E61177A1; eight threads all equal: True
one tick of a million entities, folded (the rng-draws shape)
  sum 47C2935360867E05
```

Which is what goal.md describes: neighbouring entities share nothing, a chunk's draws are not the entity's of
the same number, a mod's system draws differently from an engine system under the same seed, entity and tick,
and eight threads agree with one. Entity 42's draw read `642A74E6E61177A1`, the number the known-answer test
pins, so the Release build and the test's Debug build agree.

### Follow-ups noticed

- `WorldSeed` has no `ToString`. A seed in a log line or an error message would print the type's name today.
  Whoever first logs a world's seed should add an invariant one (the determinism rule forbids a
  culture-sensitive number format), with a test under the three cultures as `NamespacedId` has.
- A source keyed by the default `NamespacedId` draws from system key 0 and nothing refuses it. It is a
  well-defined, same-on-every-machine stream, so it is not wrong, only a sign that a caller forgot to pass its
  system's ID. A guard would be a branch in the hottest path in the engine - a million calls a tick - so it
  was left out; `m1-world-schedule`, which hands a system its sources, is where a system without an ID should
  be refused instead.
- `RandomSource` is a mutable struct, so `readonly RandomSource` field or an `in` parameter would silently
  copy it on every draw and hand out the same numbers for ever. Nothing in the repo does that yet. If the
  engine grows a place where one could, a Roslyn analyzer for it would be worth more than a comment.

## 2026-12-08 - T6: the range draw, a long in `[min, max)` with no modulo bias

`RandomSource` gained `NextLong(long minimum, long maximum)`: a number at least the minimum and below the
maximum, every value in the span as likely as every other, drawn by Lemire's nearly divisionless method.

### Decision: which method draws a long in `[min, max)` without modulo bias (T6, 2026-12-08)

**Options:**

- **Lemire's multiply-and-reject ("nearly divisionless", arXiv:1805.10941 algorithm 5).** The 64-bit word times
  the width is a 128-bit product; its high half is already a number in the span, and each value of the high half
  stands for a block of 2^64 low halves. The first `2^64 mod width` low halves of every block hand their value
  one preimage more than the rest, so refusing exactly those leaves every value with `floor(2^64 / width)`
  preimages. The one division is the threshold, and it is computed only when the low half is below the width -
  which for any span under about 2^62 never happens. The paper reports it "can be more than three times faster
  than the Java version in the 64-bit case" and uses "the same number of L-bit uniformly-distributed random
  words on average" as the OpenBSD and Java methods, with at most one remainder against OpenBSD's two.
- **Bitmask with rejection (Apple's `arc4random_uniform`).** Mask the word down to the smallest power of two
  that covers the span and redraw while the result is past the last value. No division or remainder at all, but
  it throws words away: O'Neill measures it losing at a small constant span because it "rejects much more
  often", and calls it a good all-rounder otherwise.
- **Debiased modulo twice (OpenBSD's `arc4random_uniform`).** Threshold `(-width) % width`, redraw while the
  word is below it, then `word % width`. Two divisions per draw. O'Neill's post and Lemire's paper both have it
  as the slowest of the unbiased three in 64 bits.

**Sources** (opened in this session): Lemire, *Fast Random Integer Generation in an Interval*,
<https://arxiv.org/abs/1805.10941>, read in full at <https://arxiv.org/html/1805.10941v5> (algorithm 5, its
lemma 4.1 for the unbiasedness, the word-consumption statements and the division-latency figures);
M. E. O'Neill, *Efficiently Generating a Number in a Range*,
<https://www.pcg-random.org/posts/bounded-rands.html> (the bitmask and OpenBSD listings, the bias figures for
plain modulo, and the conclusion naming Lemire's optimised method "a new winner overall").

**Measured on the owner's PC** (Ryzen 9 9950X3D, 16 logical cores, .NET 10.0.15, Release, one thread), all
three methods over the same harness and the same stream this engine uses - the T1 fold plus `squares64` -
one million fresh streams with one bounded draw each, median of 11 runs (`tmp/t6/measure`, throwaway):

| span width | Lemire | bitmask | modulo twice | words per draw (Lemire / bitmask / modulo) |
|-----------|--------|---------|--------------|--------------------------------------------|
| 6 (a d6) | **4.37 ms** | 8.71 ms | 5.06 ms | 1.000000 (worst 1) / 1.334395 (worst 10) / 1.000000 (worst 1) |
| 52 | **4.37 ms** | 7.28 ms | 5.05 ms | 1.000000 (worst 1) / 1.230050 (worst 9) / 1.000000 (worst 1) |
| 1,000,000 | **4.37 ms** | 4.87 ms | 4.98 ms | 1.000000 (worst 1) / 1.048623 (worst 5) / 1.000000 (worst 1) |
| 2^63 + 1 | 17.70 ms | **16.72 ms** | 17.28 ms | 2.001434 (worst 22) / 1.999234 (worst 21) / 2.000112 (worst 21) |
| 2^64 - 1 | 4.58 ms | **4.29 ms** | 4.64 ms | 1.000000 (worst 1) / 1.000000 (worst 1) / 1.000000 (worst 1) |

The same harness drawing 64 random bits and no range at all took 2.00 ms, so the range costs about 2.4 ms per
million draws - about 2.4 ns a draw - over the bits it is built on.

A chi-squared screen over the same million draws, one per fresh stream, bucketed into the span itself:

| span | Lemire | bitmask | modulo twice | 99.9th percentile |
|------|--------|---------|--------------|-------------------|
| 6 | 4.34 | 2.43 | 4.59 | 20.5 (5 df) |
| 52 | 52.75 | 63.99 | 41.92 | 92.0 (51 df) |
| 256 | 249.16 | 244.58 | 244.58 | 330.5 (255 df) |

**Chosen: Lemire's multiply-and-reject.** It is the fastest at every span a game actually asks for (31% faster
than the next best at a d6 span, 50% faster than the bitmask), and it loses only by 1-6% at the two spans near
2^64, which no game asks for. The deciding property beyond speed is the word count: it takes **exactly one**
word of the stream for every span below about 2^62, worst case one, where the bitmask takes 1.33 words on
average and up to 10 for a d6. A system's position in its stream therefore does not depend on the values it
drew, which keeps a tick's draws easy to reason about and will matter when `m1-jobs` splits work into chunks.
The 128-bit product is `UInt128`, which the engine already uses in `DMath` and `Fixed64`, so the banned
`System.Math` is not reached and `quality/approved-exceptions.txt` is not needed.

### What the tests hold it to

The acceptance criteria against the tests that prove them (`RandomSourceRangeTests`, 22 cases):

- **The redraw is reached.** `NextLong_OfTheKeyWhoseFirstWordIsRefused_TakesASecondWordAndStaysInTheSpan`.
  The redraw only happens for a span wide enough that the threshold is large, so the test uses
  `[long.MinValue, 1)` - width 2^63 + 1, threshold 2^63 - 1, which refuses about half of all first words
  (4,973 of 10,000 keys, by the reference below). The test does not look inside the method: it reads how many
  of the stream's words the draw took, through the public surface alone, by asking the source for its next
  word afterwards and finding which word of a fresh sequence that is. Entity 3 takes two words and its result
  is in the span; `NextLong_OfTheKeyWhoseFirstWordIsTaken_TakesOneWord` shows entity 0 takes one, so the first
  test is known to be discriminating. `NextLong_FromASecondSourceWithTheSameKey_IsTheSameNumber` covers the
  same key twice, over a redraw, as the acceptance asks.
- **The edges.** `NextLong_OfASpanOfOneValue_IsThatValue` over 10,000 keys;
  `NextLong_OfTheWholeSpanALongHolds_IsInThatSpan` and `...ReachesBothSignsOverTenThousandKeys` for
  `[long.MinValue, long.MaxValue)`, which is 2^64 - 1 wide - one short of what an unsigned width can say, and
  where a width computed with the wrong signedness shows.
- **In the span, always.** `NextLong_OfEveryOneOfTenThousandKeys_IsInTheSpan` over five spans.
- **Nearly divisionless.** `NextLong_OfASpanFarBelowTheWholeOne_TakesOneWordForEveryOneOfTenThousandKeys`.
- **The empty span.** `NextLong_WhenTheMaximumIsNotAboveTheMinimum_ThrowsNamingTheDraw`, four cases
  (`5,5`, `5,4`, `long.MinValue,long.MinValue`, `long.MaxValue,long.MinValue`), each an
  `ArgumentOutOfRangeException` whose message names `NextLong`.
- **Zero bytes.** `RandomSourceAllocationTests.NextLong_AfterWarmUpAllocatesNothing`, two cases - the d6 span
  and the wide span, so the measured runs cover both the one-word path and the redraw - 1,000 warm-up and
  100,000 measured runs through `Economicon.Testing.Allocation`.
- The member is declared in `src/Economicon.Core/PublicAPI.Unshipped.txt` (the file goal.md grants).

**The numbers are pinned by a second implementation, in another language.** As in T5: the method was written a
second time in Python from the paper's listing (`tmp/t6/reference.py`, throwaway, questions.md A2), and its
five numbers are the `[TestCase]` rows of
`NextLong_OfAKeyNamedInTheTest_IsTheNumberEveryMachineAgreesOn` - spans `[7,8)`, `[1,7)`, `[0,1000000)`,
`[-1000,1000)` and the whole span. The C# matched all five first time. The same reference found entity 3 and
entity 0 under the wide span, so the redraw test's inputs are not numbers the C# chose for itself.

**Each test was shown to have teeth.** Six mutations of `RandomSource.cs`, each built and run (and reverted):

| Mutation | What the 42 RandomSource tests did |
|----------|-------------------------------------|
| the redraw loop never runs | 1 failed: the refused-first-word test (it read one word, not two) |
| the high half replaced by `low % width` (plain modulo) | 4 failed, including four known-answer rows |
| the width one too small | 2 failed: the one-value span and a known-answer row |
| the guard reads `maximum < minimum`, letting an empty span through | 2 failed: two of the throw cases |
| the minimum never added back | 9 failed |
| the threshold one too low (`ulong.MaxValue % width`) | **0 failed** |

The last one is honest and worth writing down: an off-by-one in the threshold leaves exactly one value in 2^64
more likely than the rest, which no statistical test over any feasible sample and no key a test could find will
ever reach. It is not held by a test. It is held by writing the line as the paper's own expression,
`(-width) % width`, so a reader can match it to the listing, and by the Python reference computing
`(1 << 64) % width` exactly and independently and agreeing on all five rows. The comment above the line says
so.

**Evidence.**

- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 8.4s` (build 3.3s, fast tests 4.3s, guard scan 0.8s).
- `pwsh -NoProfile -File scripts/check.ps1 -Full`: `GREEN in 80.4s` (build 7.8s, all tests 71.9s, guard scan
  0.8s). T5 recorded 107.0s for the same gate; the machine was busier then, and the new tests are 22 fast
  cases taking a few milliseconds, so this task's cost in gate time is not measurable against that noise.
- `dotnet test tests/Economicon.Core.Tests --filter "FullyQualifiedName~RandomSource"`: 42 passed.

**Looked at, not only tested.** Nothing here holds world state and goal.md puts an `econ` verb for draws out of
scope, so the shipped type was run through a throwaway program against the Release build of `Economicon.Core`
(`tmp/t6/look`, `dotnet run -c Release`):

```
a d6 (NextLong(1, 7)) for the first ten entities, seed 99, tick 1000
  engine 6 1 6 5 5 6 3 5 2 6
  mod    6 1 3 6 2 1 5 2 2 2
four d6 from one entity's stream, and the same four from a second source
  first  3 4 4 6
  second 3 4 4 6
the spans the tests name, entity 42
  [7, 8) -> 7
  [1, 7) -> 3
  [0, 1000000) -> 391272
  [-1000, 1000) -> -218
  [-9223372036854775808, 9223372036854775807) -> -2005662148988930144
how often each value of a d6 comes up over 6,000,000 entities (one draw each)
  1:1000878  2:1000767  3:1000534  4:1000038  5:1000976  6:996807  (1,000,000 each if even)
the empty span
  ArgumentOutOfRangeException: RandomSource NextLong draws from a span that holds at least one number: the
  maximum is not above the minimum, so there is nothing to draw. (Parameter 'maximum')
1,000,000 fresh streams a tick, median of 11 Release runs
  NextBits            3.14 ms   sum 47C2935360867E05
  NextLong(1, 7)      5.53 ms   sum 3499254
  NextLong(min, 1)   20.27 ms   sum 8036425315580851865 (the span that redraws for half the keys)
```

Which is what goal.md describes: the five spans give the numbers the Python reference pinned, two sources with
the same key walk the same four d6, a mod's system rolls differently from an engine system under the same seed
and tick, the six faces come up within about 0.3% of even over six million rolls (chi-squared 12.8 against the
20.5 of its 99.9th percentile), and the empty span is refused with the draw named. The Release timings run
through a delegate per entity, which is why they sit above the prototype's; the three methods were compared
under one harness, so the choice stands on that table.

### Follow-ups noticed

- There is no draw for a `long` in a *closed* span `[min, max]`, so a caller wanting `[0, long.MaxValue]`
  cannot say it (the exclusive maximum would have to be 2^63, which no long holds). Nothing in the repo wants
  it; whoever first does should add it beside `NextLong` rather than make callers special-case the top value.
- The range draw is not in a bench scenario: T14's `engine:rng-draws` measures `NextBits`, which goal.md's
  *Performance* table defines. The 2.4 ns the range adds per draw is recorded here and in `tmp/t6/measure`;
  if a later goal makes range draws a hot path, it should get its own scenario.

## 2026-12-08 - T7: the `Fixed64` draw, one of the 2³² steps of `[0, 1)`

`RandomSource.NextFraction()` returns a `Fixed64` at least `Fixed64.Zero` and below `Fixed64.One`, one of the
2³² steps of 2⁻³² the span holds, each step as likely as every other. It is one line - the top half of the
stream's next word read as a count of 2⁻³² steps - so the whole of this entry is about why that half, and
about what holds a one-line draw to the bit.

### Decision: which bits of the word become the fraction (T7, 2026-12-08)

**Options.**

- **The top 32 bits of one word** (`Fixed64.FromRaw((long)(NextBits() >> 32))`). A `Fixed64` counts steps of
  2⁻³² and the span `[0, 1)` holds exactly 2³² of them, so 32 bits of word fill the span exactly: every step
  has one bit pattern, no value is left over and there is nothing to reject. Vigna's shootout turns a word into
  a real in the unit interval the same way, by shifting the unwanted bits off the bottom - `(x >> 11) *
  0x1.0p-53` in C99 - and says of the generators whose lowest bits have low linear complexity that this
  "certainly has no impact at all if you generate floating-point numbers using the upper bits", and that the
  `+`-scrambled 64-bit generators "are tested only on their upper 53 bits". One word per draw.
- **The low 32 bits of one word** (`& 0xFFFFFFFF`). The same arithmetic, the same cost, the same count of
  values. It differs only in which half of the word is read, and the half it reads is the half that is weaker
  in the generator families Vigna is describing. Nothing recommends it, and it gives up the agreement with how
  every library the owner's engine might be read beside does the same conversion.
- **A whole word scaled into the span** (`(UInt128)word * 2³² >> 64`, the high half of a 128-bit product).
  Lemire's bounded draw with a width of 2³², which is exactly the top-32-bit shift computed the long way:
  the product's high half is `word >> 32` when the width is a power of two. Identical output, a multiply and a
  128-bit type for nothing.
- **Two words for a wider fraction.** `Fixed64` has 32 fractional bits, so a second word has nowhere to go: a
  fraction finer than 2⁻³² cannot be held at all. This is not an option in Q32.32; it is noted because it is
  the obvious next thought for anyone used to doubles, where Vigna's conversion fills 53 bits.

**Sources** (opened in this session): S. Vigna, *A PRNG Shootout*, <https://prng.di.unimi.it/>, sections
"Floating-Point Generators" (the `(x >> 11) * 0x1.0p-53` conversion, that it "prefers the high bits of x
(usually, a good idea)", that "all dyadic rationals of the form k / 2^53 will be equally likely", and the
remark that a method producing only the 2⁵² grid is "generating half the values you could actually generate")
and "Quality" (that generators meant for floating-point generation "are tested only on their upper 53 bits").
Widynski's squares64, the function this engine draws with (arXiv:2004.06278, cited in T1's record), is not of
the `+`-scrambled family whose low bits are weak - its last step already xors a shifted word into itself, and
T1's screen found no weakness in any part of its output - so for *this* generator the two halves are equally
good. The top half is taken anyway: it costs nothing, it is what a reader of this line will expect from every
other engine's conversion, and the fingerprint (T8) freezes whichever half is chosen, so the choice is made
once and never revisited.

**Chosen: the top 32 bits of one word.** It fills the span exactly, takes exactly one word - so a system's
position in its stream does not depend on what it drew, the same property T6 chose Lemire's method for - costs
nothing over `NextBits` (2.39 ms against 2.35 ms for a million fresh streams and draws, measured below), and
needs no `float`, `double` or `System.Math`: it is a shift and a widening cast. `m1-fixed-math` shipped
`Fixed64.FromRaw(long)` and `Fixed64.Raw`, so **goal.md's grant for a raw-bits constructor is not used** - no
`Fixed64` source file is touched by this task.

### What the tests hold it to

`RandomSourceFractionTests`, 10 cases, and one more in `RandomSourceAllocationTests`:

- **The step every machine agrees on.** `NextFraction_OfAKeyNamedInTheTest_IsTheStepEveryMachineAgreesOn`,
  four rows. Each expected step is the **top half of a word `RandomSourceTests` already pins** to the second
  implementation of the fold and of squares64 written in another language in T5 (`0x642A74E6E61177A1` ->
  `0x642A74E6`, and so on for the three other keys, the edges among them: seed 0 and its maximum, tick 0 and
  `long.MaxValue`, entity -1, and a mod's system ID). So the rows are not numbers this code chose for itself,
  and they are what makes *which half* a tested property rather than a comment: the low half, the whole word
  and any other shift all fail them.
- **The span.** `NextFraction_OfEveryOneOfTenThousandKeys_IsAtLeastZeroAndBelowOne`.
- **Both ends are reachable.** `NextFraction_OfTheKeyWhoseWordStartsWithZeroes_IsTheLowestStep` and
  `...WithOnes_IsTheHighestStep`. One key in 2³² lands on either end, so the keys are named rather than
  searched for in the test: `tmp/t7/search` (throwaway, questions.md A2) swept the first 2³² entity numbers of
  one key on 16 threads through the shipped `NextBits` and found entity 3,818,938,807 gives a word whose top 32
  bits are all zero and entity 1,820,458,135 one whose top 32 bits are all one, under seed 20,261,208, system
  `engine:growth`, tick 1,000.
- **Every step, not a coarser grid.** `NextFraction_OverTenThousandKeys_IsTenThousandDifferentSteps`: a draw
  that dropped the low bits of the fraction would stay in `[0, 1)` and pass everything above.
- **One word.** `NextFraction_TakesOneWordOfTheStream`, through the public surface alone: the source's next
  word after a fraction is the second word of a fresh source with the same key.
- **Repeatable.** `NextFraction_FromASecondSourceWithTheSameKey_IsTheSameStep`.
- **Zero bytes.** `RandomSourceAllocationTests.NextFraction_AfterWarmUpAllocatesNothing`, 1,000 warm-up and
  100,000 measured runs through `Economicon.Testing.Allocation`; a boxed `Fixed64` on the way out would be an
  allocation per entity per tick.
- The member is declared in `src/Economicon.Core/PublicAPI.Unshipped.txt` (the file goal.md grants).

**Each test was shown to have teeth.** Five mutations of the one line, each built and run (and reverted):

| Mutation | What the 15 fraction and allocation tests did |
|----------|-----------------------------------------------|
| the low half of the word (`& 0xFFFFFFFF`) | 6 failed: the four known-answer rows and both ends of the span |
| shift by 33 (half the span, a coarser grid) | 5 failed: the four rows and the highest step |
| shift by 48 (a 16-bit grid) | 6 failed: those five and the 10,000-distinct-steps test |
| shift by 31 (one becomes reachable) | 7 failed: the four rows, the span, and both ends |
| a word thrown away before the shift | 7 failed: the four rows, both ends, and the one-word test |

The red step before the code was a sixth: the whole word read as a raw count, which failed 7 of the 10 (the
span, both ends, the four rows) and left green only the three that do not depend on which bits are taken.

**Evidence.**

- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 16.8s` (build 12.0s, fast tests 4.1s, guard scan 0.8s).
- `pwsh -NoProfile -File scripts/check.ps1 -Full`: `GREEN in 73.2s` (build 9.5s, all tests 62.9s, guard scan
  0.8s). T6 recorded 80.4s for the same gate; the 11 new cases take about 10 ms, so this task's cost in gate
  time is below the noise between two runs on a machine the owner also games on.
- `dotnet test tests/Economicon.Core.Tests --filter "FullyQualifiedName~RandomSourceFraction"`: 10 passed.
- `git grep -nE "\b(float|double|decimal)\b|System\.Math|Math\.|System\.Random" -- src/Economicon.Core/RandomSource.cs src/Economicon.Core/NamespacedId.cs src/Economicon.Core/WorldSeed.cs`: no match
  (the *Done when* item's own check, which T13 turns into a test).

**Looked at, not only tested.** goal.md puts an `econ` verb for draws out of scope and nothing here holds world
state, so the shipped draw was run through a throwaway program against the Release build of `Economicon.Core`
(`tmp/t7/look`, `dotnet run -c Release`):

```
the fraction for the first ten entities, seed 99, tick 1000
  engine 0.0908438801 0.3279502001 0.4079783934 0.4987139010 0.8842675344 0.2544979067 ...
  mod    0.8340560177 0.0664766436 0.3991690201 0.8522748263 0.1981968051 0.0722826212 ...
four fractions from one entity's stream, and the same four from a second source
  first  0.9696139125 0.9917032185 0.7436732142 0.9111847931
  second 0.9696139125 0.9917032185 0.7436732142 0.9111847931
the keys the tests name for the ends of the span
  lowest  0.0000000000 (raw 0)
  highest 0.9999999998 (raw 4294967295)
the span, and how evenly it fills, over 1,000,000 entities (one draw each), 10 buckets
  below zero: 0.0000000000, at least one: 0
  buckets: 100076 99970 100256 99488 100067 99391 99819 100467 100303 100163 (100,000 each if even)
  chi-squared 10.79 against the 27.9 of its 99.9th percentile (9 df)
1,000,000 fresh streams a tick, median of 11 Release runs
  NextFraction   2.39 ms   fold 0007A1DCE4538650
  NextBits       2.35 ms   fold E45B25CC90F76458
```

Which is what goal.md describes: a mod's system draws different fractions from an engine system's under the
same seed, entity and tick; two sources with the same key walk the same four fractions; the two named keys
reach the lowest step (0) and the highest (1 - 2⁻³²); over a million entities nothing fell below zero or
reached one and the ten tenths of the span filled within 0.6% of even; and the draw costs 0.04 ms per million
over the bits it is built on - about 0.04 ns a draw, which is the shift, below what the measurement can
separate. The full chi-squared over 256 buckets and a million draws is T9's, as goal.md puts it.

### Follow-ups noticed

- `NextFraction` is not in a bench scenario: T14's `engine:rng-draws` measures `NextBits`, which goal.md's
  *Performance* table defines. The number above (2.39 ms against 2.35 ms for the same million fresh streams)
  is what a scenario would report; if a later goal makes fractions a hot path it should get its own scenario,
  as T6's range draw should.
- There is no draw for a `Fixed64` in a span other than `[0, 1)` (a rate in `[0, 0.05)`, say). A caller
  multiplies the fraction by the span's width with `Fixed64`'s own operators, which is one line at the call
  site and loses no step; nothing in the repo wants a helper for it yet.

## 2026-12-08 - T8: the same-bits fingerprint, a million generated keys and every draw kind

`RandomFingerprintTests` (slow tier) generates a million keys from a recipe written in the test, takes every
draw kind from each, folds the bits of each result into one 64-bit fingerprint per draw kind and compares each
with a constant, with a fifth row for the 64-bit keys of a fixed list of IDs. From here on, a draw that comes
out differently on one machine, in one build or after one careless edit turns a named row red and says which
number it folded to.

### The four constants, and why they are not just what this code happened to print

A fingerprint test is worth exactly as much as the constant it compares with. Taken from a run of the code it
guards, a constant says only "this code still does what it did an hour ago" - it would have frozen a
mistranscribed round just as happily. So the four constants were computed by a **second implementation in
another language** before the C# was run against them: `tmp/t8/reference.py` (throwaway, questions.md A2),
which composes the reference implementations the earlier tasks already wrote from their papers -
`tmp/t5/reference.py` for the fold and squares64 (Widynski, arXiv:2004.06278 section 5), `tmp/t6/reference.py`
for Lemire's bounded draw (arXiv:1805.10941 algorithm 5), `tmp/t3/key_reference.py` for FNV-1a with Moremur
(RFC 9923 section 5; Evensen 2019) - over the same key recipe in Python's arbitrary-precision integers. Both
implementations agreed on all four rows at the first run:

| Row | Fingerprint |
|-----|-------------|
| 64 random bits | `0xD82A4F7812820A83` |
| a number in a span | `0x10710C97078A8331` |
| a fraction below one | `0xB2ABF61CC8B1BF5E` |
| the IDs' keys | `0xD16CAD33C3103829` |

Two of the IDs' keys printed by the reference (`engine:rng-draws` -> `0xDF3A01558352338F`, `testmod:pricing`
-> `0x26B7AD24345750D5`) are the ones T6's reference already used, so the ID row and the draw rows stand on the
same number for a system's identity.

**Five rows, not one** (questions.md A3): T13 adds the allocator's row without changing a constant here, and a
failure names the draw kind that moved rather than only that something did.

### The key set

Ten words a key from SplitMix64 over the index (Vigna's `splitmix64.c`, the generator
`Fixed64FingerprintTests` already draws its inputs from): a shape and a payload for the seed, the lane and the
tick, a shape and two payloads for the span, and one word for whether the lane is an entity or a chunk and
which system draws. A shape picks an edge, a value a real world reaches, or anything at all, so the corners sit
in the set rather than being left to chance. `KeyAt(index)` is a pure function of the index, so any one key can
be reproduced without replaying the million before it.

The edges goal.md names are all in, and two tests hold the set to it rather than trusting it
(`GeneratedKeys_ReachEveryEdgeOfEveryPartOfAKey`, `GeneratedKeys_ReachTheSpansTheRangeDrawTreatsDifferently`).
Measured over the set, by both implementations:

```
seed edges reached   4 of 4      (0, 1, ulong.MaxValue - 1, ulong.MaxValue)
lane edges reached   8 of 8      (0, 1, -1, 2, long.MinValue(+1), long.MaxValue(-1))
tick edges reached   4 of 4      (0, 1, long.MaxValue - 1, long.MaxValue)
entity and chunk     2 of 2
systems reached      4 of 4
spans of one value               189,801
the whole span a long holds        3,835   [long.MinValue, long.MaxValue)
widths refusing >= 1/4 of words   78,899   the shape that sends Lemire's draw back for another word
widths a power of two            348,024   the shape nothing is ever refused for
```

The floors in the spread tests (10,000, and 1,000 for the whole span) are far under those and far over an
accident: a recipe edit that left a case reachable by a handful of keys fails them as surely as one that lost
it. Without them every row could pass over a set that had quietly collapsed and say nothing about any machine.

### The test turning red on a one-bit change

Each mutation was applied to the shipped source, built, run and reverted. `git status` was clean after each.

| Mutation | Rows that turned red, and what they folded to |
|----------|-----------------------------------------------|
| **bit 0 of the random function's output flipped** (`1UL ^ fourthRound ^ ...`) | **2**: 64 random bits `0xD58E6FCD59BE9A0B`, a number in a span `0x697851F6A9FCC7A9` |
| **bit 32 flipped** (`(1UL << 32) ^ ...`) | **3**: bits `0x2C0409CA12820A83`, span `0x4CCE16CCF0C4CE78`, fraction `0x3556FE87DEC5BC92` |
| the entity and chunk salts swapped | 3: bits `0x1FD7D2DE5BF300F1`, span `0x3129D76B236BA18B`, fraction `0x3A8567B23D004452` |
| one bit of the ID key's output flipped | 4: all three draw rows and the IDs' keys `0x63A23F44D18A40EE` |
| Lemire's rejection removed (`low < width && false`) | 1: a number in a span `0x5C4444C65C04E98C` |
| the refusal threshold one too high (`(ulong.MaxValue % width) + 1`) | 1: a number in a span `0x8C872CFC65F22A6B` |
| the fraction reading the low half of the word | 1: a fraction below one `0x720AD09512820A83` |
| the recipe's seed shape collapsed to one edge | 4: all three draw rows, and the edge test printing "seed edges never generated" |
| the recipe's span shapes collapsed to one width | 2: the span row, and the span test printing "the whole span a long holds" and "widths that send the draw back for another word" |

The first row is the one goal.md asks for and the second is worth reading beside it: **flipping bit 0 leaves
the fraction row green**, because `NextFraction` reads the top half of the word and bit 0 is not in it. That is
not a hole - the bits row catches it, which is why there is a row per draw kind rather than one over
everything - but it is what a row means: the fraction row fingerprints the top half of the generator, and
nothing more.

The one change still beyond reach is the one T6 recorded: a refusal threshold one too *low*
(`ulong.MaxValue % width`) leaves exactly one value in 2^64 more likely than the rest and no row moves. One too
high does move the span row, as the table shows. The low one is held by the line being written as the paper's
own `(-width) % width` and by the Python reference computing `(1 << 64) % width` independently.

### Evidence

- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 12.3s` (build 7.0s, fast tests 4.4s, guard scan 0.9s).
  The new test is slow-tier, so the fast tier is unchanged (4.4s against T7's 4.1s, which is the noise between
  two runs on a machine the owner also games on).
- `pwsh -NoProfile -File scripts/check.ps1 -Full`: `GREEN in 73.0s` (build 5.7s, all tests 66.5s, guard scan
  0.9s). T7 recorded 73.2s for the same gate, so the whole million-key test costs about 0.4s of it.
- `dotnet test tests/Economicon.Core.Tests --filter "FullyQualifiedName~RandomFingerprintTests"`: 6 passed,
  631 ms in Debug and **401 ms in Release**, so the two builds' JITs agree on every row as well.
- `python -I tmp/t8/reference.py`: the four fingerprints and the spread numbers above.
- **CI on the pushed commit** (`242bb83`): <https://github.com/tgg12321/economicon/actions/runs/48197856503>,
  all four jobs green with the same four constants - `check (windows-latest)` 5m0s, `check (ubuntu-latest)`
  3m36s, `check (macos-latest)` 5m14s on the `macos-26-arm64` image, and `native-aot` 49s. The workflow runs
  `check.ps1 -Full`, so the slow tier ran on each: the macOS job's line reads `[ok  ] tests (all)     243.2s`.
  That is the *Done when* item "Same bits everywhere" for the draws and the ID keys: three machines, two
  architectures, one set of constants.

**Looked at, not only tested.** What this task adds is a test, so what there was to look at is whether the
numbers it freezes are the right numbers and whether the rows move when the bits do. Both are above: the
independent Python implementation printing the same four fingerprints and the same spread counts, the nine
mutations and which rows each turned red, and the three CI machines agreeing. The draws themselves were run
through the `econ`-less throwaway programs in T6 and T7, whose output those entries hold.

### Follow-ups noticed

- The fraction row fingerprints the top half of the generator's word only, so a change confined to the low 32
  bits moves the bits and span rows but not the fraction row (the first mutation above). Nothing to fix - it
  is what `NextFraction` reads - but a later draw kind that reads the low half (a 32-bit draw, say) would want
  a row of its own rather than leaning on this one.
- A refusal threshold one *too low* in the range draw still moves no row, as T6 found. If a cheap way to reach
  it ever appears (a span whose width makes `2^64 mod width` equal `width - 1` and a key whose first word
  lands on 0), it belongs in `RandomSourceRangeTests` rather than here.

## 2026-12-08 - T9: the quality tests, a chi-squared over a million draws in five directions

One new file, `tests/Economicon.Core.Tests/RandomQualityTests.cs`; no engine code changed. Five
`[Category("Slow")]` cases, each counting 1,000,000 draws into the 256 equal buckets their top byte names and
comparing Pearson's chi-squared statistic with both ends of the band a uniform spread stays inside: one
stream's successive draws, the first draw of a million neighbouring entity numbers, of a million neighbouring
ticks, of a million neighbouring seeds, and one chunk stream's successive fractions below one. Every input is
written in the file - a seed of pi's first hexadecimal digits, `engine:rng-draws` as the drawing system, entity
and chunk 1,234, tick 7 - and nothing comes from the clock, so each statistic is a constant that is the same on
every machine and in every run.

### Decision: what "passes" means - which number, and whether one end of the distribution is the whole check (T9, 2026-12-08)

**Question.** goal.md asks each case to stay below the 99.9th percentile of the chi-squared distribution with
255 degrees of freedom (256 buckets, less the one degree the total takes). What is that number, and is the
upper end the whole check?

**Options for the number.**

1. **Wilson-Hilferty's approximation, 330.554** - what the T1 spike screened the candidates with. Cheap and
   good to 0.01%, but 0.03 *above* the true percentile, so a test using it is very slightly more permissive
   than the goal's words.
2. **The exact quantile, 330.5197436340055** - no printed table reaches 255 degrees of freedom (the NIST
   handbook's goes to 100), so it has to be computed. Computed here two independent ways, which agree to every
   digit: a series-and-continued-fraction regularized incomplete gamma, and the recurrence from the error
   function that only half-integer orders allow (255 degrees of freedom puts the order at 127.5, so this route
   exists here and is genuinely different arithmetic). Both routes reproduce the two published percentiles the
   NIST table does carry: 29.588 at 10 degrees of freedom and 149.449 at 100.

**Options for the ends.** (a) The upper end alone, as goal.md words it. (b) Both ends - the 0.1th percentile
as well, 190.86704891420487, computed the same two ways (they agree to ten digits).

**Sources** (opened in this session)

- NIST/SEMATECH e-Handbook of Statistical Methods, section 1.3.6.7.4, "Critical Values of the Chi-Square
  Distribution", <https://www.itl.nist.gov/div898/handbook/eda/section3/eda3674.htm>: the 0.999 column gives
  29.588 at 10 degrees of freedom and 149.449 at 100, and the table stops at 100.
- The experiment that computed the two percentiles, `tmp/t9/quantile.py` (throwaway, questions.md A2), run
  with `python -I tmp/t9/quantile.py`:
  `a 330.5197436340055 / b 330.5197436340055` and `0.001 a 190.86704891420487 / b 190.86704891432015`, with
  `wilson-hilferty 330.55400449614086` and the two table checks above printed beside them.
- Bernard Widynski, "Squares: A Fast Counter-Based RNG", arXiv:2004.06278, read in this session from the text
  T1 extracted with `pdftotext -layout` (`tmp/t1/squares.txt`, of <https://arxiv.org/pdf/2004.06278>). Its
  section 4, on the chosen function's own published statistical tests: "For squares, we ran 300 BigCrush tests
  using random keys. We also ran inter-stream correlation tests, subset of counter space tests, counter tests
  with increments other than one, bits-reversed tests, and a basic uniformity test, all with no failures.
  Additionally, we subjected squares to the PractRand test. We ran 300 PractRand tests with random keys to 256
  gigabytes and 25 PractRand tests with random keys to 32 terabytes, all with no failures." Section 4 also
  records the "key counter" mode test John Salmon suggested - the counter held fixed while only the key changes
  - as passing "even with counter set to zero". Section 5, on the 64-bit output this engine draws: "This 64-bit
  version was subjected to the same tests as the 32-bit version. 25 PractRand tests were run to 32 terabytes
  with no failures."

**Chosen: the exact percentiles, and both ends of them.** The number is the one the goal names rather than an
approximation of it, and it is a constant in the test with its two computations recorded above. Both ends,
because the upper end alone leaves most of this check toothless: with the mixing rounds replaced by a plain
bijection of the counter - no mixing at all - the entity, tick and seed directions score 0.1, 0.0 and 0.2,
which is *far below* the 255 a random function averages and sails under a one-sided limit. A spread that even
means the draws are a relabelling of the key rather than independent of it. Nothing is risked by the lower
bound: with every input fixed, no statistic here is a matter of chance at run time, so a two-sided band cannot
fail by luck (questions.md, A8).

### What each direction measured

The band is 190.9 to 330.5; a uniform spread averages 255 (the degrees of freedom).

| Direction | chi-squared | |
|-----------|-------------|-|
| one stream's successive draws | 257.2 | pass |
| the first draw of neighbouring entity numbers (0 to 999,999) | 244.9 | pass |
| the first draw of neighbouring ticks (0 to 999,999) | 245.3 | pass |
| the first draw of neighbouring seeds (0 to 999,999) | 236.8 | pass |
| one chunk stream's successive fractions below one | 225.2 | pass |

All five sit within 30 of the 255 a uniform spread averages, and Release prints the same five numbers as Debug.
They are close to but not the same as T1's screen of the prototype (235.1, 262.5, 234.1, 254.5): the inputs are
not the same - T1 drew from seed 0 with its own system key, where these name a system by its real ID and seed
the world with pi's digits.

**Why the fractions are drawn from a chunk's stream.** A fraction is the top 32 bits of the word, so bucketing
it by its own span is bucketing that word by its top byte - the bits case over again, to the digit, when both
read the same stream (measured: 257.2 for both before the input changed). Drawing the fractions along a chunk's
stream instead keeps the row independent and puts the chunk half of the key under a uniformity check, which no
other case here covers.

### The cases turning red

Two mutations of `Squares` in `src/Economicon.Core/RandomSource.cs`, each reverted straight after
(`tmp/t9/RandomSource.cs.bak` held the real file):

1. **The mixing rounds gone, a bijection of the counter in their place**
   (`=> BitOperations.RotateLeft(unchecked(counter * SquaresKey), 32)`). All five cases red, every one of them
   through the *lower* bound: 0.4, 0.1, 0.0, 0.2, 0.4. The report on the first one read
   `one stream's successive draws: chi-squared 0.4, outside 190.9 to 330.5, where a uniform spread stays, over
   1000000 draws in 256 buckets. The buckets furthest off:` followed by
   `bucket 40: 3911 draws against 3906, first from draw 275 of the stream` and four more. This is the mutation
   that settled the two-sided band: with the upper end alone, all five would have passed.
2. **The counter neither mixed nor multiplied** (`=> BitOperations.RotateLeft(unchecked(counter + SquaresKey),
   32)`), which leaves a stream's top byte standing still for 2^24 draws at a time. The successive-draw case
   red through the *upper* bound at 255,000,000.0, its report naming
   `bucket 104: 1000000 draws against 3906, first from draw 0 of the stream` and then
   `bucket 0: 0 draws against 3906, nothing landed there`; the fraction case the same; the three neighbour
   directions red through the lower bound again (0.1, 0.1, 0.7).

So a failure here prints the statistic, the band, the five buckets furthest from their expected count and the
input that first landed in each - enough to tell a lost mix from a lumpy one without opening the test.

### Evidence

- `pwsh -NoProfile -File scripts/check.ps1 -Full`: `GREEN in 67.7s` (build 5.3s, all tests 61.5s, guard scan
  0.9s), against T8's 73.0s for the same gate on the same machine - the five new cases cost 0.1s, which is
  inside the noise of a PC the owner also games on.
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 6.5s` (build 1.8s, fast tests 3.9s, guard scan 0.8s).
  The new cases are slow-tier, so the fast tier is where T8 left it (3.9s against 4.4s).
- `dotnet test tests/Economicon.Core.Tests --filter "FullyQualifiedName~RandomQualityTests"`: 5 passed, 101 ms
  in Debug; the same five statistics in Release.
- `python -I tmp/t9/quantile.py`: the two percentiles, by two routes each, and the two NIST table checks.

**Looked at, not only tested.** What this task adds is a test, so what there was to look at is the numbers it
prints and whether they move. Both are above: the five statistics, printed on a pass as well as a failure
(`TestContext.Out`, so `dotnet test --logger "console;verbosity=detailed"` shows how far each direction sits
from its limits), and the two mutations with the rows they turned red and the reports they printed.

### Follow-ups noticed

- A one-dimensional spread test is a floor, not a discriminator between strong mixes: T1 measured one
  xorshift-multiply round passing all four directions of this very screen while its *joint* neighbour screen
  (buckets of the pair (top 4 bits for key i, top 4 bits for key i+1)) scored 10,699,634.9. The joint screen is
  the one with teeth against a weak-but-not-absent mix, and it lives only in T1's record and its throwaway
  prototype. A later goal that changes the random function should bring it into the suite beside these five
  cases; this goal's own protection against that change is T8's fingerprint, which moves on any one bit.
- The band's lower end only fires on a statistic far below chance. A mix that is uniform in one dimension but
  correlated between neighbours sits inside the band in every direction, which is the same point as above.

---

## 2026-12-09 - T10: the spike that chose the entity ID layout and the allocator's reuse order

No engine code changed. The prototype is throwaway under git-ignored `tmp/t10/` (questions.md, A2): `spike/`
(six candidate allocators, the churn tick in two shapes, the lookup and is-alive loops, the footprint and
reuse-limit measurements) with its three runs in `tmp/t10/run{1,2,3}.txt`.

### Decision: the entity ID's layout and the allocator's reuse order (T10, 2026-12-09)

**Options - the layout**

1. **A slot index with a reuse counter, 64 bits: slot in the low 32, generation in the high 32.** The shape
   every engine opened below uses, at a width none of them uses: bitsquid's 2014 entity system splits a 30-bit
   ID `ENTITY_INDEX_BITS = 22` / `ENTITY_GENERATION_BITS = 8` (its reason is external: "we need to fit it in a
   32 bit pointer in order to be able to use a Lua light userdata"); its 2011 lookup table suggests 16/16 ("if
   you never have more than 64 K objects live at the same time"); EnTT's write-up takes "32bit identifiers for
   entities ... split them in two parts (for the sake of simplicity 16bit each)", widened to "20bit for the
   entity" when identifiers run short. Bevy's `Entity` is index plus generation with `EntityGeneration`
   wrapping "a u32". Lookup from ID to row is an array indexed by the slot. Limits: live IDs bounded by the
   slot field, reuses of one slot bounded by the generation field.
2. **A counter that is never reused, 64 bits.** No generation, no free list, no aliasing: an ID is unique for
   the life of the world. Nothing in the prior art does this, and the reason shows up in the measurements
   below: an ID that grows without bound cannot index an array, so liveness and the ID-to-row lookup need a
   map (hash lookup, and a `Dictionary` is unordered iteration, which `.claude/rules/determinism.md` bans from
   producing state) or a flag array that grows with every ID ever made and never shrinks.
3. **A 32-bit ID, 24 slot bits and 8 generation bits** - bitsquid's shape, widened. Half the memory of a
   64-bit ID wherever an ID is stored. Its ceilings are the published ones: 16.7 M live IDs, and 127
   allocations of one slot before the generation would wrap.

**Options - the reuse order**

1. **Most-recently-freed first (LIFO).** bitsquid 2011's array-with-holes uses "a standard free list
   implementation that acts as a LIFO stack". EnTT's is a LIFO through an implicit list inside the entity
   array: destroy "increase its version and swap the identifier with next", recycle "swap next with the value
   contained at the position pointed by the identifier stored in next, then return the latter". No queue
   memory: the link lives in the free slot itself.
2. **Least-recently-freed first (FIFO).** bitsquid 2011 recommends changing to it - "make sure that you always
   have a certain number of elements in the free list ... and rewrite it as a FIFO" - because LIFO reuse
   "means you quickly run out of inner_ids for that slot". bitsquid 2014 does it with a `Deque<unsigned>
   _free_indices`, popped at the front and pushed at the back.
3. **FIFO with a minimum free count**, bitsquid 2014's rule: "only reuse values from that queue when it
   contains at least _MINIMUM_FREE_INDICES = 1024_ items" (the code reads `> MINIMUM_FREE_INDICES`, which the
   article's prose calls "at least"; the mismatch is the article's). Its guarantee: "Since we have 256
   generations, an ID will never reappear until its index has run 256 laps through the queue", i.e. "you must
   create and destroy at least 256 * 1024 entities until an ID can reappear".

**Sources** (all opened in this session)

- Niklas Frykholm, "Managing Decoupling Part 4 - The ID Lookup Table", 2011-09-23,
  <https://bitsquid.blogspot.com/2011/09/managing-decoupling-part-4-id-lookup.html>: `INDEX_MASK 0xffff`,
  `NEW_OBJECT_ID_ADD 0x10000`, `MAX_OBJECTS 64*1024`; the LIFO free list and the FIFO recommendation; direct
  indexing "is just array indexing, which means it is very fast" against `std::map`, whose "lookup results in
  tree walking which is also bad for the cache", measured by the author at "40 times faster" (his own words:
  "quick-and-dirty-don't-take-it-too-seriously"); the packed-array variant pays "the cost of an extra array
  lookup whenever we resolve the ID".
- Niklas Frykholm, "Building a Data-Oriented Entity System (part 1)", 2014-08-27,
  <https://bitsquid.blogspot.com/2014/08/building-data-oriented-entity-system.html>: the 22/8 split, "a
  maximum of 4 million simultaneous entities" and "256 different entities created at the same index slot"; the
  wrap it accepts - "If more than 256 entities are created at the same index slot, the generation value will
  wrap around and our new entity will get the same ID as an old entity"; `MINIMUM_FREE_INDICES = 1024`;
  liveness as one byte a slot, which "saves memory, but also gives us better performance, since we will fit
  more in the cache".
- Michele Caini (skypjack), "ECS back and forth, Part 3 - Why you don't need to store deleted entities",
  2019-05-06, <https://skypjack.github.io/2019-05-06-ecs-baf-part-3/>: the 16/16 and 20/12 splits, the
  implicit free list with `next` and `available`, and the flaw it fixes - a destroyed ID must keep its version
  in place while only the entity part is swapped.
- Bevy 0.20.1 API docs, <https://docs.rs/bevy_ecs/latest/bevy_ecs/entity/struct.Entity.html> and
  <https://docs.rs/bevy_ecs/latest/bevy_ecs/entity/struct.EntityGeneration.html>: "No two simultaneously-live
  entities share the same index, but dead entities' indices may collide with both live and dead entities";
  "The generation is incremented each time an entity with a given index is despawned"; the generation "wraps a
  u32", and "Importantly, this can wrap, meaning each generation is not necessarily unique per EntityIndex" -
  "Eventually, generations can (and do) wrap or alias". Bevy neither throws nor errors on a wrap: the only
  signal is the `bool` out of `after_versions_and_could_alias`, and the docs say the engine tolerates aliasing
  rather than detecting it. Bevy also warns the representation is not a save format - `to_bits`: "Do not use
  for serialization between runs"; "The internal bit representation is liable to change from release to
  release".
- Checked and found to say nothing on this: Unity Entities 1.3 "Entity concepts",
  <https://docs.unity3d.com/Packages/com.unity.entities@1.3/manual/concepts-entities.html> (an entity "acts as
  an ID which associates individual unique components together", with no layout, reuse order or limit stated);
  Flecs, whose entity manual page 404s - <https://www.flecs.dev/flecs/Relationships.html> states only that
  "Relationship pairs are two elements encoded into a single 64-bit id".

**Measurements** - Release, the owner's PC (AMD Ryzen 9 9950X3D, Windows 11 Pro, .NET 10.0.15), 16 logical
processors visible to the session (the agent job's affinity limit), workstation GC, what else the machine was
doing not checked. The shape is `entity-ids` exactly: an allocator holding 100,000 live IDs, 1,000 removals
and 1,000 allocations a tick, the removals scattered through the live set by a stride coprime with the live
count, the live count back to 100,000 at the end of every tick; 20 warm-up ticks, then 61 measured, median
reported, and the IDs folded into a guard printed after the pass. Three runs, medians in µs:

| Candidate | phased tick | interleaved tick | bytes a tick | margin on the 100 µs provisional median |
|-----------|-------------|------------------|--------------|------------------------------------------|
| A 32\|32, LIFO | 5.4 / 5.3 / 5.2 | 4.4 / 4.4 / 4.5 | 0 | **19x under** |
| B 32\|32, FIFO | 5.2 / 5.1 / 5.2 | 5.0 / 4.9 / 5.0 | 0 | 19x under |
| C 32\|32, FIFO, min-free 1024 | 5.2 / 5.2 / 5.1 | 4.8 / 4.8 / 4.8 | 0 | 19x under |
| D never reused, dictionary | 14.8 / 11.6 / 13.6 | 12.1 / 11.9 / 11.9 | 0 | 7x under |
| E never reused, flag array | 4.9 / 5.0 / 4.9 | 4.6 / 4.6 / 4.6 | 0 | 20x under |
| F 24\|8, LIFO | 5.4 / 5.4 / 5.3 | 4.9 / 4.9 / 4.8 | 0 | 19x under |

Two shapes are listed because the first one written could not see the reuse order at all: a tick that removes
and allocates in pairs never leaves more than one slot free, so LIFO and FIFO both hand back the slot just
freed and A and B measured the same code path. *Phased* - 1,000 removals, then 1,000 allocations, which is
what a tick applying a command buffer does - keeps ~1,000 slots free and is the shape in which the orders
differ. It is the slower of the two for every candidate and is the one the numbers above are read from.

What the rest of the prototype measured (medians over 61 ticks, run 1; runs 2 and 3 within 3%):

| | 32\|32 slot index | never reused, dictionary |
|---|---|---|
| ID to row, 100,000 live IDs a tick (generation check, then the slot's row) | 36.1 µs, **0.36 ns a lookup** | 260.6 µs, 2.61 ns a lookup - **7.2x** |
| is-alive, 100,000 live IDs a tick | 26.3 µs, 0.26 ns | 261.1 µs, 2.61 ns - **10x** |
| what the allocator holds at 100,000 live | 800,000 B (4 B generation + 4 B free-list link a slot) | 6,308,768 B measured - **7.9x** |
| after 10,100,000 allocations over a session | unchanged: bounded by *live* IDs | flag-array variant at 12,800,000 B and still doubling |

The 24\|8 layout holds 500,000 B at 100,000 live (1 B generation + 4 B link) and is no faster: its gain is 4
bytes wherever an ID is stored, which is m1-entities' and M2's business, not this allocator's.

Reaching the per-slot reuse limit, measured so T12 knows what it is buying: 50,000,000 allocate-and-remove
cycles of one slot ran in 0.18 s, 280 million a second, so driving one slot's 31-bit reuse budget to its end
takes **7.7 s** on this PC (a 24-bit generation: 30 ms; an 8-bit one: nothing at all).

**Chosen: a 64-bit ID, slot index in the low 32 bits and reuse counter in the high 32, freed slots reused
most-recently-freed first through a link in the free slot itself.**

- **Not the counter that is never reused** (option 2), on the measurements: 7.2x the lookup cost that
  `m1-entities` will pay on every ID it resolves, 10x the is-alive cost, 7.9x the memory at the same live
  count and growing with every ID the world has ever made rather than with the IDs it holds. Its flag-array
  variant (E) is as fast as A in the churn tick, which is the honest result, and still grows without bound -
  12.8 MB after 10.1 M allocations, a few hours of one game. Its determinism cost is separate and worse: the
  map a dictionary gives would be the thing storage iterates, and unordered iteration that produces state is
  banned (`.claude/rules/determinism.md`).
- **Not the 32-bit ID** (option 3): nothing measured favours it, and both its ceilings are reachable by a
  game this engine is for - 16.7 M live IDs, and 127 allocations of one slot, which a transient entity created
  and destroyed every tick exhausts in two seconds. bitsquid accepted 8 generation bits for a reason external
  to the design ("in order to be able to use a Lua light userdata") and paid for it with the wrap it
  documents; nothing here pays that.
- **Liveness from the generation's parity, no second array and no live bit.** The generation is bumped on
  every allocation *and* every removal, so a live slot's generation is odd and a free one's is even. Three
  things fall out: is-alive is one array read and one compare (0.26 ns measured), the default ID - slot 0,
  generation 0 - is even and so can never read as alive without being reserved or special-cased, and a
  removed ID can never read as alive again short of the full 31-bit budget. It costs one bit of the
  generation, halving the per-slot budget to 2^31 - 1, which the limits below still make 16 million times
  bitsquid's.
- **Most-recently-freed first, and not the FIFO the 2011 article recommends.** The recommendation is explicit
  and its reason is sound, but its reason is a 16-bit `inner_id` - LIFO reuse "means you quickly run out of
  inner_ids for that slot" - and 2014's threshold protects 8 generation bits. With 31 usable bits the quantity
  being protected is 16.7 million times larger, and the measurements say the protection is not free in either
  direction: LIFO is never slower (equal in the phased shape, 0.5 µs better in the interleaved one, both ~19x
  under budget) and holds less state to snapshot (a free-list head and the links already in the slot array
  against a ring's contents plus a head, a tail and a count). Three further reasons, none of them speed:
  LIFO keeps the live slots concentrated near 0, so a slot-indexed store in `m1-entities` iterates a denser
  range; a minimum-free threshold is a constant this goal's own use cannot justify a value for; and - the
  one that decided it - **a threshold makes the per-slot limit unreachable by any test**, because a slot can
  then only be reused once a lap of the queue, while with LIFO a one-slot allocator reaches it in 7.7 s and
  T12 can prove the throw.
- **What a later goal can still change without moving a single ID.** If a real game ever brings one slot near
  its budget, the fix is to retire the exhausted slot and allocate a fresh one instead of throwing. That
  changes behaviour only for a sequence that reaches 2^31 - 1 reuses of one slot, so it moves no ID any
  fingerprint or replay has ever seen. Switching the *order* would move every ID, which is why it is settled
  here and frozen by T13's fingerprint row.

**The limits this layout carries, and their exact values** (T11 names them, T12 reaches both):

| Limit | Value | Why that value | What passing it does |
|---|---|---|---|
| Live IDs at once | the maximum the allocator is given when it is made, at most **2,147,483,647** | the slot index is a 32-bit field, and the arrays it indexes are indexed by `int` | `InvalidOperationException` naming the limit and its value |
| Allocations of one slot | **2,147,483,647** | the generation is a 32-bit field bumped twice a cycle, so the highest live generation is 4,294,967,293 and the highest free one 4,294,967,294 | `InvalidOperationException` naming the limit and its value |

The maximum live count is handed to the allocator rather than left implicit at 2^31 - 1, because a limit no
test can reach is not a check: at 8 bytes a slot, filling 2^31 - 1 slots needs 17 GB, while a world that
states its bound makes the limit an exact number the message can name and a test can reach in microseconds.
The arrays still start small and double up to that bound, so the bound costs nothing until it is used (the
0-bytes-a-tick test in T12 is after warm-up, so the doubling is behind it).

**What the budget should become.** The provisional median is 100 µs (goal.md *Performance*, set without a
measurement). The chosen candidate's median is 5.2 to 5.4 µs and its worst tick over three runs of 61 was
10.8 µs. T15 sets the budget from a real `econ bench` run; this record recommends **25 µs**, which is 4.6x the
worst tick measured here and leaves room for the harness's own per-tick cost and for the owner's game running
beside it. It is a tightening, never a loosening, as the epic's rule requires.

### Evidence

- `tmp/t10/spike/bin/Release/net10.0/spike.exe`, three runs in `tmp/t10/run{1,2,3}.txt`.
- `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 6.6s (build 1.7s, fast tests 4.0s, guard scan 0.9s), and
  `-Full`: GREEN in 63.2s (build 1.7s, all tests 60.5s, guard scan 0.9s) -
  no engine file changed by this task, so the gate is where T9 left it.

**Looked at, not only measured.** The prototype prints what a reader of this record would otherwise have to
take on trust, and all of it came out as the layout claims: a removed ID reads as not alive (`0000000100000000`
after its removal), the same slot's next ID is `0000000300000000` - the slot back, the generation two on - the
default `0` reads as not alive in all three layouts, and two allocators given the same 75 allocate-and-remove
calls handed out identical IDs. The guard the churn tick prints is an XOR, so it proves no tick was elided but
says nothing about order; the two-allocator check is what shows the sequence repeats.

### Follow-ups noticed

- The ID-to-row and is-alive numbers above are this prototype's loops, not `m1-entities`' code. That child
  should re-measure them on its real storage before it settles its row layout; the 7.2x gap between a slot
  index and a hash lookup is the part that will not move.
- `m1-entities` will want a way to ask the allocator how many IDs are live and what its highest slot is, so a
  slot-indexed store knows how far to iterate. Nothing in this goal needs it, so nothing here adds it.
- The 24|8 layout's one real gain - 4 bytes wherever an ID is stored - belongs to whoever stores millions of
  IDs per component. If M2 or `m1-entities` finds that cost, a narrower *stored* form can be derived from the
  64-bit ID without changing the allocator, since the slot and generation are plain fields of it.

## 2026-12-09 - T11: the entity ID type and the per-world allocator

`EntityId` and `EntityIdAllocator` are public in `Economicon.Core`, built to the layout and reuse order T10
measured and chose: a 64-bit ID with the storage slot in the low 32 bits and the slot's reuse counter in the
high 32, freed slots handed out most-recently-freed first through a link in the free slot itself, and liveness
read from the reuse counter's parity (odd while the slot is live, even while it is free), so is-alive is one
array read and one compare and the default ID - slot 0, counter 0 - is one no allocator can hand out.

What the type and the allocator hold:

- `EntityId`: `Slot`, `Reuse`, `Parse`, `ToString`, equality and one total order (`CompareTo`, `<`, `<=`, `>`,
  `>=`). Its 64 bits are internal (`Bits`), read only by `RandomSource`: an ID is made by an allocator, never
  from bits a caller chose.
- `EntityIdAllocator`: `Allocate`, `Remove`, `IsAlive`, `LiveCount`, the `AllocationsPerSlot` limit as a
  public constant, and a constructor taking the world's maximum live IDs (questions.md A9). No static state:
  two allocators in one process are two worlds and neither can see the other's slots.
- `RandomSource.ForEntity(WorldSeed, NamespacedId, EntityId, long)`: the stream of one entity, the ID folded
  in as the 64-bit number its slot and reuse counter make. The entity that takes a razed entity's slot draws
  its own numbers, which the reuse counter in the high half is what buys.

The limits' guards are in (`SlotNeverUsed` throws when every live ID the world may hold is alive,
`ThrowSlotIsSpent` when a slot has been handed out `AllocationsPerSlot` times). Their tests - the million-cycle
soak, reaching each limit, and the 0-bytes-a-tick proof - are T12's, which is why this task's tests do not
reach them; a guard that wraps silently instead of throwing would be a determinism bug, so the guards were
written with the code they protect rather than left for the next task.

### Decision: how an entity ID reads as text, and how it keys a stream (T11, 2026-12-09)

**Options:**
- (a) `slot#reuse` in plain invariant digits (`1#3`), parsed back by splitting on the one mark. Readable in a
  log or an exception message without a decoder, and the two halves - which slot a store would index, how
  many times it has been handed out - are the two numbers a reader of a bug report needs. Costs a parse that
  has to refuse anything but digits, which `NumberStyles.None` does in one call per half.
- (b) The 16 hex digits of the ID's bits (`0000000300000001`), one token, trivially parsed. T10's prototype
  printed this form, and reading it means splitting 16 characters by eye and knowing which half is which.
- (c) A decimal of the whole 64-bit value (`12884901889`). One token and one parse, and neither half is
  readable at all.
- Keying a stream: (d) the ID's 64 bits as the lane number the fold already takes, or (e) the slot alone.

**Sources:** none opened this session; this is a text form and a key, not a mechanism, and goal.md *Agents
decide* grants both ("the `ToString` form of an entity ID", "how the key parts and the draw index are
combined"). The evidence against (e) is the test `NextBits_OfTwoReusesOfOneSlot_AreDifferentNumbers`, which
fails with it: both reuses of slot 0 drew 17243288677822053476.

**Chosen:** (a) and (d). (a) because the visibility rule asks that an agent read state without a window, and
every message an entity appears in - the allocator's own "Entity ID 1#1 is not alive" - then says which slot
and which reuse without a tool; `#` is not a character `NamespacedId` allows, so an entity ID can never be
mistaken for a `pack:name`. (d) because the reuse counter has to reach the draw: with (e) an entity built on a
razed entity's slot would roll the razed entity's numbers, which is what the test above proves.

### Evidence

- `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 15.7s (build 9.5s, fast tests 4.9s, guard scan 1.3s).
- `pwsh -NoProfile -File scripts/check.ps1 -Full`: GREEN in 81.4s (build 8.9s, all tests 71.1s, guard scan
  1.3s).
- Tests added: `EntityIdAllocatorTests` (12) - `Allocate_OverAFixedScriptOfCalls_GivesTheIdsWrittenHere`
  pins the seven IDs a fixed script hands out as text (`0#1 1#1 2#1 3#1 4#1 3#3 1#3`), which is what "the
  same IDs in two runs" means on another machine and in another process;
  `Allocate_OnTwoAllocatorsGivenTheSameCalls_GivesTheSameIds`;
  `IsAlive_OfARemovedId_IsFalse`; `IsAlive_OfTheDefaultId_IsFalse`;
  `Allocate_FromAFreshAllocator_DoesNotGiveTheDefaultId`;
  `Allocate_OverManyReusesOfAFewSlots_NeverGivesTheDefaultId` (8 slots, 200 reuses each);
  `Allocate_AfterARemoval_GivesTheSlotBackUnderANewId`; `LiveCount_AfterAllocationsAndRemovals_...`;
  `Remove_OfAnIdRemovedAlready_Throws`; `Remove_OfAnIdFromAnotherWorld_Throws`;
  `EntityIdAllocator_GivenNoLiveIdsAtAll_Throws`.
- `EntityIdTests` (21 cases): `ToString_WhateverTheCulture_...` and `Parse_OfTheTextAnIdPrints_GivesAnEqualId`
  under the invariant, `en-US` and `tr-TR` cultures; eleven `Parse_...` refusals, each naming the text it
  refused; `CompareTo_OverIdsOfDifferentSlotsAndReuses_OrdersBySlotAndThenByReuse`, whose inputs put slot 10
  after slot 3 so a text order cannot pass it; `CompareTo_TwoReusesOfOneSlot_PutsTheEarlierReuseFirst`;
  `Equals_TheSameSlotWithDifferentReuseCounters_IsFalse`.
- `RandomSourceTests` gained three: `NextBits_OfTwoEntityIdsAliveAtOnce_AreDifferentNumbers`,
  `NextBits_OfTwoReusesOfOneSlot_AreDifferentNumbers`, and
  `NextBits_OfAnEntityId_IsWhatTheNumberItsSlotAndReuseMakeGives`, which pins the keying against the entity
  number those bits stand for - a number whose draws a second implementation of the fold already pinned in T5.

**The tests were seen failing.** The types' first tests were red as missing types (CS0246). The tests written
after the code were proved to have teeth by mutating the code under them and keeping the messages:

| Mutation | What failed |
|---|---|
| `Remove` stops bumping the reuse counter and drops its is-alive guard | `IsAlive_OfARemovedId_IsFalse` (`Expected: False, But was: True`), `Allocate_OverAFixedScriptOfCalls_...` (`Expected: "3#3", But was: "3#2"`), `Allocate_AfterARemoval_...`, `Remove_OfAnIdRemovedAlready_Throws`, `Remove_OfAnIdFromAnotherWorld_Throws` - 5 failed |
| `CompareTo` compares the ID's bits instead of slot then reuse | `CompareTo_OverIdsOfDifferentSlotsAndReuses_...`: `But was: < "1#1", "3#1", "10#1", "1#3", "2#3", "1#5" >` |
| `Parse` takes `NumberStyles.Integer` instead of `None` | the three refusals of a slot with a sign or a space |
| the stream keys by `entity.Slot` instead of the ID's bits | `NextBits_OfTwoReusesOfOneSlot_AreDifferentNumbers` (both drew 17243288677822053476), `NextBits_OfAnEntityId_...` |

**Looked at, not only measured.** `tmp/t11/look` is a throwaway program against the public API alone
(`dotnet run -c Release --project tmp/t11/look`), which printed:

```
script on allocator A: 0#1 1#1 2#1 3#1 4#1 3#3 1#3
script on allocator B: 0#1 1#1 2#1 3#1 4#1 3#3 1#3
A and B agree: True
live count after the script: 5
the ID removed (1#1) still alive: False
the ID that took its slot (1#3) alive: True
the default ID alive: False
the default ID prints as: 0#0
sorted: 0#1 1#1 1#3 2#1 3#1 3#3 4#1
  0#1  slot 0 reuse 1  first draw 23DD75B878CDFD43
  1#1  slot 1 reuse 1  first draw FBC384D5D2A4B4E2
  2#1  slot 2 reuse 1  first draw C478E663D0233D22
  3#1  slot 3 reuse 1  first draw CCE9F5B0CF30DAE9
  4#1  slot 4 reuse 1  first draw 8EBD0F3530B7819A
  3#3  slot 3 reuse 3  first draw D616CD2D29C621DF
  1#3  slot 1 reuse 3  first draw 6B94D6E9E8CB5546
a world of two, asked for a third: Entity ID allocator holds at most 2 live IDs at once, the maximum this
world was made with, and that many are alive.
removed twice: Entity ID 1#1 is not alive, so it cannot be removed: it was removed already, it was never
allocated, or it belongs to another world. (Parameter 'id')
```

Two worlds in one process agree; the dead ID stays dead while the slot comes back two counters on; the sort is
by slot and then by reuse, dead IDs among the live ones; every ID draws its own number, the two reuses of slot
1 and of slot 3 included; and both guards say what the limit is in words a reader can act on.

### Follow-ups noticed

- `EntityIdAllocator` has no way to ask what its highest slot is, which T10 already noted `m1-entities` will
  want for a slot-indexed store. Still nothing in this goal needs it.
- `RandomSource.ForEntity(..., long entity, ...)` stays beside the `EntityId` overload (questions.md A10).
  Whoever builds `m1-jobs` or `m1-entities` can narrow it if nothing but a chunk ever needs a bare number.

---

## 2026-12-09 - T12: the allocator's two ceilings, its million-cycle soak and its zero bytes

No engine code changed: T11 wrote the two guards beside the code they protect, because a guard that wraps
silently instead of throwing is a determinism bug and not something to leave for the next task. This task is
the proof - three new fixtures, 275 lines of test and nothing else:

- `EntityIdAllocatorSoakTests` (2 cases, 91 ms in Release): a world of 64 slots razed and replaced 1,000,000
  times, once with one entity going at a time (the slot just freed handed straight back) and once with the
  whole population going at once (the free list driven to its full depth before any of it is reused). The
  allocator is made with exactly 64 slots, so a million allocations out of it *are* a million reuses: storage
  reuse is forced by the bound, not hoped for, and the test still checks that the highest slot handed out
  stayed under 64.
- `EntityIdAllocatorLimitTests` (4 cases, one of them slow): the live-ID ceiling in a world of 11 and in one
  of 20 - either side of the 16 slots an allocator starts with, so the larger one reaches its ceiling through
  the growth that doubles the slot arrays up to the bound - and the per-slot ceiling by spending one slot's
  every allocation.
- `EntityIdAllocatorAllocationTests`: a world of 1,000 entities razing and replacing one of them 100,000
  times after 1,000 warm-up runs, measured with `Economicon.Testing.Allocation`.

### Decision: how the soak proves "no removed ID ever reads as alive again" (T12, 2026-12-09)

The first version of the soak asked the allocator, the moment each ID was razed, whether it still read as
alive, and asked again about all 1,000,000 of them at the end. **The first of those two checks cannot catch
the bug it was written for, and the measurement below is what showed it.**

**Options:**
- (a) **Ask the allocator about each razed ID right after it is razed.** Catches a slot handed to two living
  entities at once. Measured against the realistic failure - the reuse counter narrowed to 8 bits, which is
  the width bitsquid's published layout carries - it **stayed green**: when an ID comes round a second time
  the earlier copy of it is *alive* at that moment, and the only ID this check ever asks about is the one
  just razed, which never is.
- (b) **Ask the allocator about all 1,000,000 razed IDs once the cycles are done.** Caught the 8-bit counter
  (`0#19, 1#19, 2#19, ...` read as alive), but it is a check of the final state only: an ID reissued early in
  the run and razed again before the end reads as dead by then, and both copies of it are gone from view.
- (c) **Check every ID the allocator hands out against every ID it has handed out before**, with a set of the
  million-and-sixty-four IDs. Catches a reissue at the moment it happens, whatever the state at the end, and
  the message names the ID rather than a symptom: `IDs the allocator handed out a second time: < 0#1, 1#1,
  2#1, 3#1, 4#1 >`. Costs one hash insert per cycle, which is the whole reason the case still runs in 91 ms.

**Sources:** none opened; this is how a test is written, not a mechanism. The evidence is the mutation run
above: (a) green and (c) red against the same 8-bit counter.

**Chosen:** (c) and (b) together, and (a) dropped. (c) is the property the goal item states - no removed ID
ever reaching a living entity again - and (b) is kept beside it because it is the one that reads the
allocator's own answer rather than a record the test kept, so between them a reissue is caught whether the
bug is in what `Allocate` hands out or in what `IsAlive` says about it.

**To change it later:** nothing outside this fixture. If a future layout makes the ID set too large to hold,
the check becomes a sorted sweep of the razed array instead, which costs time but no memory.

### The two ceilings, and why 11 seconds of the gate buys them

| Ceiling | Reached by | What it threw |
|---|---|---|
| Live IDs at once | filling a world of 11, and of 20, and asking for one more | `Entity ID allocator holds at most 11 live IDs at once, the maximum this world was made with, and that many are alive.` |
| Allocations of one slot | 2,147,483,647 allocate-and-remove cycles on a one-slot allocator, 11 s in Release | `Entity ID allocator hands one slot out at most 2147483647 times, and slot 0 has had that many; no further ID can be made from it.` |

The per-slot case is the expensive one, and the only honest way to reach it: the alternative is a way for a
test to push the counter forward that production code would carry for nobody, which the tests rule forbids
("do not special-case test inputs in production code"). T10 chose most-recently-freed-first reuse partly so
that this ceiling *is* reachable at all - with a minimum-free threshold a slot only comes back once a lap of
the free queue, and no test could ever get there. The case is `[Category("Slow")]`, so it costs the TDD loop
nothing, and the full gate grew by 2.8 s, not 11, because NUnit runs it beside the other fixtures.

Its assertion on the last ID's reuse counter (`last.Reuse` is `(2 x AllocationsPerSlot) - 1` = 4,294,967,293)
is what says the ceiling was met at the counter's end rather than early: a guard one allocation too early
still throws, and only that assertion notices.

### The cases turning red

Every case here was written against code that already worked, so each was proved to have teeth by mutating
the allocator under it and keeping the message:

| Mutation | What failed |
|---|---|
| the live-ID guard in `SlotNeverUsed` deleted | `Allocate_WhenEveryIdTheWorldMayHoldIsAlive_ThrowsNamingTheLimit(11)` and `(20)`: `Expected: <System.InvalidOperationException> But was: <System.IndexOutOfRangeException>` |
| `LastCounterOfASpentSlot` one too high (the guard fires one allocation late) | `Allocate_WhenOneSlotHasBeenHandedOutItsLastTime_ThrowsNamingTheLimit`: `Expected: <System.InvalidOperationException> But was: null` |
| `LastCounterOfASpentSlot` one cycle too low (the guard fires one allocation early) | the same case: the refusal came out of `SpendTheOnlySlot` itself, before the counter reached its end |
| the reuse counter masked to 8 bits (`& 0xFF` on both bumps), the width bitsquid's layout carries | `Allocate_OverAMillionCyclesThroughOneWorldsSlots_NeverGivesARazedIdAgain(1)` and `(64)`: `IDs the allocator handed out a second time: < 0#1, 1#1, 2#1, 3#1, 4#1 >` and `razed IDs that read as alive once the million cycles were done: < 0#19, 1#19, 2#19, 3#19, 4#19 >` |
| `Remove` building its refusal message before it knows it needs one | `AllocateAndRemove_AfterWarmUpAllocateNothing`: `Expected: 0 But was: 69888320` - 699 bytes a raze, which is a string per entity per tick |

The last one is the plausible bug the allocation case exists for: an eager interpolated string in a guard is
invisible in a code review and is 70 MB of garbage over 100,000 removals.

### Evidence

- `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 10.4s (build 3.9s, fast tests 5.2s, guard scan 1.3s).
- `pwsh -NoProfile -File scripts/check.ps1 -Full`: GREEN in 84.2s (build 10.7s, all tests 72.1s, guard scan
  1.4s), against 81.4s at T11: the slow per-slot case added 2.8s of wall clock.
- `dotnet test tests/Economicon.Core.Tests -c Release --filter "FullyQualifiedName~EntityIdAllocatorSoakTests"`:
  2 passed in 91 ms.

**Looked at, not only measured.** `tmp/t12/look` is a throwaway against the public API alone
(`dotnet run -c Release --project tmp/t12/look`), which printed:

```
the per-slot ceiling the allocator publishes: 2147483647
a world of 11, asked for one more: Entity ID allocator holds at most 11 live IDs at once, the maximum this
world was made with, and that many are alive.
  live count after the refusal: 11
a world of 20, asked for one more: Entity ID allocator holds at most 20 live IDs at once, the maximum this
world was made with, and that many are alive.
  live count after the refusal: 20
after 1000000 cycles through 64 slots:
  live count: 64, highest slot: 63, highest reuse counter: 31251
  the first ID razed (0#1) alive: False
  the ID now in its slot (0#31251) alive: True
  a raze and a replacement: 7.17 ns
  1,000 of each, the entity-ids tick: 7.17 us
a slot spent in 14.0 s, asked once more: Entity ID allocator hands one slot out at most 2147483647 times, and
slot 0 has had that many; no further ID can be made from it.
```

What that says beyond the tests: a refused allocation leaves the world exactly as it was (the live count is
still at its bound, so the guard throws before it touches anything); after a million cycles the 64 slots are
still the only 64 slots, their counters at 31,251, the first ID ever razed still dead and the ID that now
holds its slot alive; and both ceilings say what they are in words a reader can act on. The timing line is a
cross-check on T10's spike rather than a budget: 7.17 ns a raze-and-replace here (this loop also tracks the
highest slot and counter, which T10's did not) against T10's 3.6 ns, so the `entity-ids` tick of 1,000 of
each lands at 7.2 us against T10's 5.2-5.4 us. Both are far inside the 25 us T10 recommends and the 100 us
goal.md provisionally set; T15 sets the budget from a real `econ bench` run.

### Follow-ups noticed

- Three fixtures now fill a world by looping `Allocate` into an array. The loops differ (one takes the bound
  as a parameter, one records into a set), so nothing was shared; if a fourth appears, a test helper earns
  its place.
- The per-slot ceiling is reachable only because one slot can come back every cycle. If a later goal adds
  bitsquid's minimum-free threshold to the reuse order, that case has to become something else - which is
  one more reason T10's record argues the threshold's value cannot be justified by this engine's own use.

---

## 2026-12-09 - T13: the allocator in the fingerprint, and the ban on numbers the engine cannot repeat

Two guards, no engine code changed:

- **The allocator's row** in `RandomFingerprintTests`: a fixed script of 1,000,000 allocate-or-remove steps
  over a world of 256 slots, every ID it hands out folded into one 64-bit number and compared with a
  constant. A sibling case pins what the script reached, so the row cannot stay green over a script that
  quietly stopped reusing slots.
- **The ban on floating point and `System.Random`** in the five files every result of a world is made of -
  `RandomSource`, `WorldSeed`, `NamespacedId`, `EntityId`, `EntityIdAllocator` - found by their declarations,
  with the file, the line and the code of each use in the message.

### Decision: what the allocator's fingerprint row folds, and over what script (T13, 2026-12-09)

**Options:**
- (a) **A short script, written out call by call.** T11 already has one
  (`Allocate_OverAFixedScriptOfCalls_GivesTheIdsWrittenHere`, seven IDs), and it does catch a changed reuse
  order - the mutation table below shows it catching the same bug this row caught. What it cannot say is that
  a million steps agree: a seven-step script never reaches a second growth of the slot arrays, a reuse
  counter past 3, or a free list more than a few deep, so the machine-to-machine claim it supports is thin.
- (b) **A million steps over an unbounded world.** Every allocation would take a fresh slot and the row would
  fold the numbers 1, 2, 3, ... with a reuse counter of 1 throughout: a test of the loop, not of the
  allocator.
- (c) **A million steps over a world of 256 slots** (chosen). With a bound that small the population walks
  into both walls repeatedly, so the free list is driven to full depth and emptied, and every slot is handed
  out thousands of times. Measured over the script: 500,090 allocations, 499,910 removals, all 256 slots,
  reuse counters to 6,657, 993 steps with the world full and 3,718 with nothing alive. A random walk over a
  range of 256 mixes in about 256^2 = 65,000 steps, so a million steps crosses the range many times over;
  over 4,096 slots it would need 17,000,000 to do the same and would spend the run near one wall.

**Sources:** no new source opened. The reuse order and the layout the row freezes are T10's record; the fold
and the key generator are T8's (FNV-1a, RFC 9923 section 5; SplitMix64, Vigna's `splitmix64.c`). The evidence
for (c) over (a) and (b) is the spread measured above and the mixing-time arithmetic for a walk over a range.

**Chosen:** (c), with the script's two words a step continuing the same SplitMix64 stream where T8's key set
ends (word 10,000,000 on), so no word of the generator serves two purposes. A removal takes the live ID the
step's second word names and the last live ID takes its place, so which ID goes is a function of the step
alone and not of the order the ones before it went - which is what lets the Python model replay it exactly.

**To change it later:** the constant. The script's shape is pinned by
`TheScript_HandsOutEverySlotManyTimesOverAndReachesBothEndsOfTheWorld`, so an edit to the recipe fails that
case first and the constant second, which is the order that says what happened.

### Decision: how the ban on floating point is read out of the sources (T13, 2026-12-09)

The task asked for a test beside `NoFloatingPointInFixedMathTests`, finding new source files by their
declarations. Reusing that fixture's scanner was the obvious move, and **the mutation run is what showed the
scanner had a hole**: `FloatingPointUse` matched the *words* `float`, `double`, `decimal`, `Single`,
`Double`, `Decimal`, `Math` and `MathF`, so the first planted bug walked straight through it.

**Options:**
- (a) **The word scan as it stood.** Planting `var doubled = (long)(_reuses.Length * 2.0);` in the
  allocator's growth - a plausible bug, and double arithmetic with no floating-point word within a mile of it
  - left the new test **green**. The same hole was in the fixed-math guard, which has shipped since
  `m1-fixed-math`.
- (b) **The word scan plus the literal shapes** (chosen): digits with a point, digits with an exponent, and
  digits with an `f`, `d` or `m` suffix, plus a point in front of digits with no name before it. The planted
  `2.0` now reads `src/Economicon.Core/EntityIdAllocator.cs:154: var doubled = (long)(_reuses.Length * 2.0);`.
  A hex literal is not caught by it, which is right and not luck: its digits run straight on from the `0x`,
  so there is no word boundary in front of the ones an `F` or a `D` could end. `FloatingPointUseTests` pins
  both halves on a fixture holding `2.0`, `1e3`, `.5f`, `2`, `0xFFFF_FFFFUL` and
  `0x9E37_79B9_7F4A_7C15UL`, and expects exactly the first three lines.
- (c) **A semantic scan.** Compile Economicon.Core with Roslyn and ask the model for every expression whose
  type is `Single`, `Double` or `Decimal`. It is the only form with no holes - it would catch a `var` whose
  inferred type is a double, which (b) catches only where the literal is - but the repo has no Roslyn
  workspace package (`quality/Packages.props` carries the three analyzer packages and no `CodeAnalysis.CSharp`),
  adding one is the owner's call (design section 11), and a compilation of Core inside a fast test costs
  seconds where the scan costs 26 ms for all 17 cases.

**Sources:** no new source opened; the evidence is the mutation runs in this session, (a) green and (b) red on
the same planted line.

**Chosen:** (b). It is a strict widening of a guard that already shipped, so the fixed-math guard gained the
same case for nothing: `FixedMathSources_NameFloatingPointOnlyWhereFixed64ConvertsOutForDisplay` still
expects its one line and is still green, which says those sources hold no bare floating-point literal in
code either. (c) is the right answer the day an analyzer project exists; it is a follow-up below, not a
package decision taken here.

### The cases turning red

| Mutation | What failed |
|---|---|
| a freed slot put second in the free chain instead of first (least-recently-freed-ish reuse) | `IdsAnAllocatorHandsOut_OverTheFixedScript_FoldToTheirRecordedFingerprint`: `The allocator's IDs folded to 0xF729907C779D8D96`, and T11's `Allocate_OverAFixedScriptOfCalls_GivesTheIdsWrittenHere`: `Expected: "3#3" But was: "1#3"`. The other seven cases of the fixture stayed green, so the row names what moved |
| `var doubled = (long)_reuses.Length * 2;` → `(long)(_reuses.Length * 2.0)` in `GrowSlots` | with the word scan: **nothing** (the hole above). With the literal shapes: `RandomAndIdSources_NameNoFloatingPointAndNoSystemRandom`: `src/Economicon.Core/EntityIdAllocator.cs:154: var doubled = (long)(_reuses.Length * 2.0);` |
| a new source file `EntityIdSpan.cs` added to Economicon.Core, holding `(long)(Length * 0.5)` | `RandomAndIdSources_AreFoundByTheDeclarationRatherThanListed`: `Values differ at index [2] Expected: "NamespacedId.cs" But was: "EntityIdSpan.cs"`, and the scan itself: `src/Economicon.Core/EntityIdSpan.cs:17: public long Middle => (long)(Length * 0.5);`. A file nobody listed, written after the test, scanned the moment it existed |
| `public double NextShare() => NextBits() / (double)ulong.MaxValue;` added to `RandomSource` | the **build**, before the test could run: `error RS0016: Symbol 'RandomSource.NextShare() -> double' is not part of the declared public API` |
| `private int AnySlot() => new Random().Next(_slotCount);` added to the allocator | the **build**: `error RS0030: The symbol 'Random' is banned in this project: Use the engine's seeded RNG` |

The last two are worth stating plainly: **`System.Math` and `System.Random` cannot reach these files at all.**
Economicon.Core is tier L, and `quality/BannedSymbols.Sim.txt` bans both types there as build errors, which
`SimBannedCallTests` already proves. The new scan is the second line, not the first: it is what catches them
in a source that is not yet compiled, and it is the only check on the three floating-point keywords and on
bare floating-point literals, which no analyzer in the repo bans.

`WorldSeed` is in the scanned set although the goal item names only the streams, the IDs and the allocator: a
seed is the first word of every stream's key, and a `double` seed would be the same bug in the same sentence.

### The `git grep` the goal's summary will show

```
$ git grep -nE '\b(float|double|decimal|System\.Math|System\.Random)\b' -- \
    src/Economicon.Core/RandomSource.cs src/Economicon.Core/WorldSeed.cs \
    src/Economicon.Core/NamespacedId.cs src/Economicon.Core/EntityId.cs \
    src/Economicon.Core/EntityIdAllocator.cs
src/Economicon.Core/EntityIdAllocator.cs:29:    // arrays double from here up to that bound.
```

One hit in five files, and it is the word "double" in a comment about arrays doubling in size. The wider grep
the test's regex uses (adding the framework type names, `Math`, `Random` and the literal shapes) flags 16
lines across the five files - 3 in `EntityId.cs`, 4 in `EntityIdAllocator.cs`, 3 in `NamespacedId.cs`, 5 in
`RandomSource.cs` and 1 in `WorldSeed.cs` - and every one of them is a comment or a doc line: section numbers
(`section 4.5`), arXiv ids (`arXiv:2004.06278`), the SPDX header's `AGPL-3.0-only`, and T10's `0.26 ns`
measurement. That gap is the whole reason the test scans the code with comments and literal text blanked
(`CSharpCode`) rather than running a grep: a grep over these files cannot be clean and still be useful.

### Evidence

- `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 16.2s (build 10.1s, fast tests 4.8s, guard scan 1.2s).
- `pwsh -NoProfile -File scripts/check.ps1 -Full`: GREEN in 83.5s (build 10.3s, all tests 71.8s, guard scan
  1.4s), against 84.2s at T12: the allocator's million steps cost nothing measurable, running beside the
  other slow fixtures.
- CI on `68334dd` (the allocator row): all four jobs green -
  https://github.com/tgg12321/economicon/actions/runs/48208355565 - `check (windows-latest)`,
  `check (ubuntu-latest)`, `check (macos-latest)` and `native-aot`. The row's constant
  `0x442D6ECBAAD2EA86` is the same on Windows x64, Linux x64 and macOS ARM64.
- CI on `975129d` (the ban on numbers the engine cannot repeat): all four jobs green -
  https://github.com/tgg12321/economicon/actions/runs/48209008377
- `dotnet test tests/Economicon.Core.Tests -c Release --filter "FullyQualifiedName~RandomFingerprintTests"`:
  8 passed in 486 ms.
- `dotnet test tests/Economicon.Quality.Tests -c Release --filter "FullyQualifiedName~FloatingPoint|FullyQualifiedName~OrdinalText"`:
  17 passed in 26 ms.

**Three implementations agree on the allocator row.** `tmp/t13/reference.py` models the allocator from T10's
record rather than from `EntityIdAllocator.cs` - slot plus reuse counter, the counter bumped on allocation and
on removal alike, most-recently-freed slot first - and replays the same script; `tmp/t13/look` replays it
through the public API alone (`dotnet run -c Release --project tmp/t13/look`). Both land on
`0x442D6ECBAAD2EA86`, the test's constant, with the same spread:

```
the IDs the script handed out fold to 0x442D6ECBAAD2EA86
  allocations 500090, removals 499910, live at the end 180
  steps with the world full 993, with nothing alive 3718
  highest slot 255, highest reuse counter 6657
  the first IDs: 0#1 0#3 1#1 2#1 3#1 4#1 1#3 3#3 0#5 0#7 0#9 4#3
  every ID the script ever handed out is dead or live, never both: live count 180

the files the scan finds by their declarations, and what it reads in each:
  EntityId.cs                96 lines, 3 the raw grep flags
  EntityIdAllocator.cs      166 lines, 4 the raw grep flags
  NamespacedId.cs           173 lines, 3 the raw grep flags
  RandomSource.cs           204 lines, 5 the raw grep flags
  WorldSeed.cs               18 lines, 1 the raw grep flags
```

The first IDs read the reuse order out loud: slot 0 handed out, freed and handed out again as `0#3` before
slot 1 is ever touched, then slots 1 to 4 taken in turn, then `1#3` and `3#3` as the two most recently freed
come back - most-recently-freed first, as T10 chose, and the same twelve IDs in the Python.

### Follow-ups noticed

- **A semantic floating-point scan.** Option (c) above: with a Roslyn workspace, every expression of
  floating-point type could be found rather than every line that names or spells one. It would catch a `var`
  bound to a double-returning call in a file with no literal and no keyword - a case nothing in the repo
  reaches today, since `System.Math` and `System.Random` are build errors and every other source of a double
  would have to be written here. Needs a package, so it is the owner's call.
- The declaration-based finder the three scans had each copied is now one helper, `CoreSources`. It walks
  `src/Economicon.Core` only; a fourth scan over another project would want its folder as an argument.
- `RandomAndIdSources`' declarations match by substring, so a new `EntityIdSpan` or `EntityIdRange` is
  scanned along with `EntityId`. That is the safe direction - a new type beside an ID gets the ban rather
  than escaping it - and the mutation above is what it looks like when it happens.

## 2026-12-09 - T14: `engine:rng-draws`, a million fresh streams and draws a tick

`EngineSuite` now declares a fourth scenario, `engine:rng-draws`: one tick derives a fresh stream for each of
1,000,000 entities - one system (`engine:rng-draws` itself), one tick, the entity's own ID - takes one 64-bit
draw from each and folds them into a sum read after the pass. The loop is `RngDrawsLoad`
(`src/Economicon.Cli/RngDrawsLoad.cs`), which reaches the streams, the IDs and the allocator through
`Economicon.Core`'s public API alone, as `FixedMathLoad` does.

### Decision: what a tick of `rng-draws` draws for (T14, 2026-12-09)

**Options:**

- **(a) The IDs an allocator handed out, held in an array the tick reads, keyed through
  `RandomSource.ForEntity(EntityId, ...)`.** This is what a system walking a slot-indexed store does: the IDs
  come from memory, and the 64 bits the fold uses are the slot and the reuse counter the allocator gave
  (T10's layout). Measured below at a median of 2.322 ms a tick outside the bench host, of which 0.568 ms is
  the array read and the fold with the draw taken out.
- **(b) Lane numbers generated inline (0 to 999,999), keyed through the plain-number overload.** T1's
  prototype shape, measured there at 1.122 ms a tick. Nothing is read from memory, so the number is the
  function's cost alone.

**Sources:** the measurements below, run in this session on the owner's PC; goal.md's *Performance* table,
which defines the scenario as "1,000,000 entity IDs, one system ID, one tick, one 64-bit draw from each
entity's stream"; T10's record for what an ID's 64 bits are.

**Chosen: (a).** goal.md names entity IDs, and the shape M1's later children will actually run is a system
reading IDs out of a store, not counting from zero: a scenario that leaves the 8 MB of IDs out would report a
draw cost that no tick of a real world ever sees. The cost of the choice is known rather than hidden, because
the same loop with the draw removed is measured beside it (0.568 ms of the 2.322 ms), which is the number
T17's report sets a draw's own cost against: about 1.75 ns a fresh stream and draw, against T1's 1.12 ns for
the same function with no array to read.

### The budget

| | median | 99th percentile | slowest tick | bytes |
|-|--------|-----------------|--------------|-------|
| five Release runs through `econ bench` | 2.3978 / 2.4169 / 2.4243 / 2.4263 / 2.4457 ms | to 2.5238 ms | to 2.5932 ms | 0 |
| the budget now declared | 4.6 ms | 6.3 ms | 6.9 ms | 0 |
| goal.md's provisional | 6.9 ms | - | - | 0 |

Tightened by the convention the two `m1-fixed-math` scenarios set: the median at 1.9x the slowest median
measured (1.88x here), the 99th percentile at 2.5x the worst measured, and the slowest tick at the 6.9 ms
frame, because a million draws may not cost a whole frame however loaded the machine. The owner games on this
PC while agents work, and gaming load moved `fixed-math`'s 99th percentile 1.9x (work/m1-fixed-math/progress.md,
T6), so the margin is there on purpose. A provisional budget may be tightened and never loosened (goal.md,
*Performance*).

The 2.4 ms median is 2.9x under the frame: a million fresh streams and draws cost a third of one frame at
144 fps, which is the *You'll get* line "a million random numbers within the time of one frame".

### Evidence

- `dotnet run -c Release --project src/Economicon.Cli -- bench engine` (five runs, the owner's PC, AMD Ryzen
  9 9950X3D, Windows 11, 16 of 32 logical processors under the agent job's affinity mask 0xFFFF0000):
  `FAILED  engine:rng-draws: median 2445700 ns, 99th percentile 2491500 ns, maximum 2562900 ns, hitches 0,
  bytes 0`, then medians 2426300, 2424300, 2416900 and 2397800 ns. The one failure on every run is the
  missing baseline for this machine - "the baseline for this machine is missing, so nothing says whether it
  got slower" - which T17 records; the scenario is inside its budget and at zero bytes on all five.
- `dotnet run -c Release --project src/Economicon.Cli -- bench engine --json`: the row reads
  `"scenario": "engine:rng-draws", "medianNanoseconds": 2397800, "percentile99Nanoseconds": 2459600,
  "maximumNanoseconds": 2568200, "hitches": 0, "allocatedBytes": 0, "baseline": null,
  "produced": "0xD1E940238A00AE71"`. That is what was looked at for this task: the scenario is visible from
  the CLI with its times, its zero bytes and the fold of its pass, with no window and no test run.
- `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 11.9s. `-Full`: GREEN in 79.6s (83.5s at T13), so the
  new tests cost nothing measurable.
- `dotnet test tests/Economicon.Cli.Tests --filter "FullyQualifiedName~EngineSuiteTests|FullyQualifiedName~RngDrawsLoadTests"`:
  18 passed.
- The scenario's own tick allocates nothing at its own size: the suite's pass test asserts `bytes 0` on a
  pass of 106 million-draw ticks measured by the bench host
  (`Bench_TheEnginesSuite_RunsEveryTickOfRngDraws_AndReportsItWithNoByteAllocated`), and
  `RunTick_AfterWarmUp_AllocatesNothing` measures the loop directly with `Economicon.Testing.Allocation`.
  The pass's million IDs are made in the scenario's start, which is setup and not a tick.

**Three implementations agree on what a tick folds.** `tmp/t14/reference.py` computes a tick's sum from
squares64's listing, T1's fold and T10's ID layout rather than from `RngDrawsLoad.cs`, and lands on
`0xBE13922EA0E00EE4` for a thousand entities and `0x040DC15DDA0D72FD` for the scenario's million - the
constants `RngDrawsLoadTests` pins. `tmp/t14/look` replays the pass through the public API without
`RngDrawsLoad` (`dotnet run -c Release --project tmp/t14/look`) and reaches the pass sum the suite's test
pins:

```
the pass's 106 ticks fold to 0xD1E940238A00AE71  15125691344883854961
  tick 0 alone:      0x040DC15DDA0D72FD
  ticks 0 and 1:     0x65B41F9B07A45A31
  a tick with the draws:    median 2.322 ms, 99th 2.358 ms, max 2.376 ms
  the same loop, no draws:  median 0.568 ms, 99th 0.605 ms, max 0.609 ms
```

The pass sum is what says the host ran 106 ticks numbered 0 to 105 and no tick twice: the sum is keyed by the
tick, so a skipped, repeated or misnumbered tick reaches another number. The report prints the same number
(`produced 0xD1E940238A00AE71`), so a reader of a report on another machine can compare it without running a
test - which is A11.

### Follow-ups noticed

- The scenario's tick is 2.3 ms of which 0.57 ms is reading 8 MB of entity IDs, so a future store that keeps
  IDs in the same cache lines as the rows it draws for would measure faster here than this scenario does.
  Worth remembering when `m1-entities` reports its own numbers: this is a draw-cost scenario, not a
  store-iteration one.
- `RngDrawsLoad` fixes its own seed (1) because nothing hands it a world yet. When `m1-world-schedule` brings
  the `World` that owns a seed, the scenario should take its seed from one; the sums pinned in the tests would
  then move with it.

## 2026-12-09 - T15: `engine:entity-ids`, a thousand allocations and removals a tick at 100,000 live IDs

`EngineSuite` now declares a fifth scenario, `engine:entity-ids`: a world of 100,000 live entity IDs in which
one tick removes 1,000 of them and allocates 1,000 fresh ones in their places, folding the new IDs into a sum
read after the pass. The loop is `EntityIdsLoad` (`src/Economicon.Cli/EntityIdsLoad.cs`), which reaches the
IDs and the allocator through `Economicon.Core`'s public API alone, as `RngDrawsLoad` does.

### Decision: what shape a tick of `entity-ids` churns (T15, 2026-12-09)

**Options:**

- **(a) Phased - every removal first, then every allocation - at places a stride apart.** 1,000 places
  scattered through the live set by a stride coprime with it (7,919 against 100,000 = 2^5 * 5^5), so a tick
  touches 1,000 different places and 100 ticks replace every ID the world holds exactly once. The removals
  leave 1,000 slots on the free list at once. Measured below at a median of 7.4 us.
- **(b) Interleaved - a removal and an allocation in turn.** T10's first prototype shape. It is 0.5 us
  faster there, and it never leaves more than one slot free, so most-recently-freed-first and
  least-recently-freed-first hand back the same slot and the scenario cannot see the reuse order it is
  meant to be measuring at all (progress.md, T10, on why two shapes were measured).
- **(c) Phased at consecutive places.** The 1,000 places a tick churns side by side rather than scattered.
  One cache line holds eight IDs, so a consecutive run reads 125 lines where the scattered one reads 1,000:
  it would measure the allocator against memory traffic no real world has, since entities die here and
  there rather than in a block.

**Sources:** the measurements below, run in this session on the owner's PC; T10's record for the layout, the
reuse order and the two tick shapes it measured; goal.md's *Performance* table, which defines the scenario as
"1,000 allocations and 1,000 removals in an allocator holding 100,000 live IDs".

**Chosen: (a).** It is the shape a tick applying a command buffer has - `m1-entities`' own shape - it is the
slower of the two orders T10 measured, and it is the only one in which the reuse order the goal chose is
visible, so a later change of that order would show here rather than measure the same code path under another
name. The allocator is made at exactly 100,000 maximum live IDs, so a pass never takes a slot that was never
used after the start: what the scenario measures is the steady state, the free list and the reuse counters,
which is what a running world pays.

### The budget

| | median | 99th percentile | slowest tick | bytes |
|-|--------|-----------------|--------------|-------|
| five Release runs through `econ bench` | 7.5 / 7.4 / 7.4 / 7.5 / 7.4 us | to 12.7 us | to 119.3 us | 0 |
| the budget now declared | 14 us | 32 us | 300 us | 0 |
| goal.md's provisional | 100 us | - | - | 0 |

The median and the 99th percentile follow the convention the `fixed-math` and `rng-draws` scenarios set: the
median at 1.9x the slowest median measured (1.87x here), the 99th percentile at 2.5x the worst measured. The
median is **7x under** the provisional 100 us, and a provisional budget may be tightened and never loosened
(goal.md, *Performance*).

The maximum is the one goal.md's row did not name, and it is deliberately not the 6.9 ms frame the two
millisecond scenarios use, nor the provisional median: a tick here is 7.4 us, so its worst tick out of 10,001
is the operating system taking the core away and not the work - the loop allocates nothing, branches on
nothing unbounded and did 7.4 us on the other 10,000 ticks. The maximum is also what counts a hitch
(`ScenarioMeasurement`'s own words: "the ticks longer than the scenario's maximum budget"), so a maximum the
owner's own game trips reports hitches that are nothing of the sort - and it did: the 100 us placeholder the
scenario was first wired with reported `hitches 1` on one of the five runs. It is set at 2.5x the worst tick
measured, the same multiplier the 99th percentile gets, and the three runs after it was set reported worst
ticks of 24.5, 24.5 and 58.5 us with no hitch.

7.4 us a tick is 1,000 allocations and 1,000 removals, so **3.7 ns a call** including the removal's liveness
check - against T10's 5.2-5.4 us for the same shape in a throwaway prototype that did not keep a live array
or fold the IDs, and T13's 7.2 us estimate for a loop that did.

### Evidence

- `dotnet run -c Release --project src/Economicon.Cli -- bench engine` (the owner's PC, AMD Ryzen 9 9950X3D,
  Windows 11, 16 of 32 logical processors under the agent job's affinity mask 0xFFFF0000). Five runs at the
  placeholder budget, then three at the declared one:
  `FAILED  engine:entity-ids: median 7400 ns, 99th percentile 10700 ns, maximum 24500 ns, hitches 0, bytes 0`.
  The one failure on every run is the missing baseline for this machine - "the baseline for this machine is
  missing, so nothing says whether it got slower" - which T17 records, as it does rng-draws'; the scenario is
  inside its budget and at zero bytes on all eight runs.
- `dotnet run -c Release --project src/Economicon.Cli -- bench engine --json`: the row reads
  `"scenario": "engine:entity-ids", "medianNanoseconds": 7400, "percentile99Nanoseconds": 8600,
  "maximumNanoseconds": 44000, "hitches": 0, "allocatedBytes": 0, "baseline": null,
  "produced": "0x3E04D91D9703ECE4"`. That is what was looked at for this task: the scenario is visible from
  the CLI with its times, its zero bytes and the fold of its pass, with no window and no test run.
- `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 8.3s. `-Full`: GREEN in 78.3s (79.6s at T14), so the
  new tests cost nothing measurable.
- `dotnet test tests/Economicon.Cli.Tests --filter "FullyQualifiedName~EntityIdsLoadTests"`: 8 passed.
- The scenario's own tick allocates nothing at its own size: the suite's pass test asserts `bytes 0` on a
  pass of 10,101 ticks measured by the bench host
  (`Bench_TheEnginesSuite_RunsEveryTickOfEntityIds_AndReportsItWithNoByteAllocated`), and
  `RunTick_AfterWarmUp_AllocatesNothing` measures the loop directly with `Economicon.Testing.Allocation`.
  The pass's 100,000 IDs are made in the scenario's start, which is setup and not a tick.

**Two implementations agree on what a pass folds.** `tmp/t15/reference.py` models the allocator from T10's
record of the layout and the reuse order - slot in the low 32 bits, counter in the high 32, bumped on every
allocation and every removal, freed slots coming back through a link in the slot itself - and the tick from
goal.md's shape, not from `EntityIdsLoad.cs`. It lands on `0x00000BB802F88174` after one tick,
`0x0000177005F28988` after two and `0x3E04D91D9703ECE4` after a pass of 10,101: the three constants
`EntityIdsLoadTests` and `EngineSuiteTests` pin, and the third is the number the CLI prints as
`produced 0x3E04D91D9703ECE4`. The first tick's sum reads the layout out loud - its high half is 0xBB8, 3,000,
which is 1,000 IDs each on their slot's third use, because the start's allocation made counter 1 and the
tick's removal and allocation made 2 and 3.

The reference also reports what the pass costs the counters: the highest any slot reached over 10,101 ticks is
**205**, against the 2^31 - 1 the layout allows (T10), so nothing in a pass comes near the limit T12 proves
the throw for.

### Why the tick takes no tick number

`RunTick()` has no parameter, unlike the suite's four other loads, which seed their work from the tick so a
skipped tick shows in the sum. Here the allocator's own state does that: a reuse counter climbs with every
churn of its slot and the churn cursor walks on, so the IDs of tick 7 are not the IDs of any other tick, and a
pass that skipped a tick, ran one twice or stopped early reaches another sum. The start wraps the loop once
(`_ => load.RunTick()`), which is a closure made per pass and not per tick - the measured `bytes 0` is the
proof. Taking a parameter only to ignore it is what the analyzer rejects (IDE0060) and what a reader would
have to be told to ignore.

### Follow-ups noticed

- The scenario churns at the allocator's exact ceiling (100,000 maximum live IDs), so it never measures the
  array doubling in `GrowSlots` or the path that takes a slot never used before. Both are setup costs a world
  pays once while it fills, not a tick cost; a scenario for a world that keeps growing would be a different
  shape and belongs with `m1-entities`' own numbers.
- `EntityIdsLoad.Live` hands the world's IDs out as a read-only span so the tests can see what the tick did
  to them. When `m1-entities` brings a store, the scenario should churn that store's rows rather than a bare
  array, and the sums pinned in the tests would move with it.
- The removal path pays a liveness check per call (`EntityIdAllocator.Remove` calls `IsAlive` and throws if
  it fails). That is 1,000 of the tick's 2,000 calls carrying a branch a command buffer applying known-live
  IDs would not need. Worth remembering if `m1-entities` ever wants a remove that trusts its caller: the
  3.7 ns a call measured here is with the check.

## 2026-12-09 - T16: a mod names its own IDs, draws from its own streams and allocates its own entity IDs

`testmods/TestMod` now reaches all three of this goal's pieces through `Economicon.Core`'s public API alone.
`WidgetSampling` (`testmods/TestMod/WidgetSampling.cs`) holds the mod's own ID `testmod:sampling` in its own
pack, an `EntityIdAllocator` of its own, and a tick that takes an entity ID for every widget it samples, draws
that widget's batch size (`NextLong`) and the share of it that passes (`NextFraction`) from a `RandomSource`
keyed by the mod's ID, and gives the IDs back. `SamplingBenchmark` declares the mod's third scenario,
`testmod:sampling`, with its own size and its own budget.

### Decision: what the mod's own piece does, and which part of it the report reads (T16, 2026-12-09)

**Options:**

- **(a) A tick that takes its IDs, draws two kinds from each ID's stream, and gives the IDs back.** One class
  reaches all three pieces, and the fold a pass produces (`Passed`) is a number both draw kinds and the
  widget's own ID reach, so a report that prints it says every part of the tick really ran. Chosen.
- **(b) Three small pieces, one per engine type.** An ID holder, a drawing system and an allocator user,
  each with its own test. It proves the same three calls and costs three scenarios or an arbitrary choice of
  which one the benchmark measures, and nothing of it shows that a mod's ID, its allocator's IDs and its
  streams fit together in one tick, which is the thing a mod really does.
- **(c) Put the draws inside the existing `Workshop` tick.** The mod's `econ diag` run would then carry the
  draws too, but `testmod:workshop`'s numbers and its recorded baseline are a zone, a metric value and a log
  line (`WorkshopBenchmark`), and folding a thousand samples into that tick would change what the scenario
  measures and make its committed baseline wrong - a re-recording, which is the owner's (goal.md, *Owner
  decides*).

**Sources:** `testmods/TestMod/PricingBenchmark.cs` and `WorkshopBenchmark.cs`, the two scenarios a mod
already declares, for how a mod hands a scenario in and what a pass reports; `src/Economicon.Cli/RngDrawsLoad.cs`
and `EntityIdsLoad.cs` for the loop shapes the engine's own scenarios measure; goal.md's *Done when*, "A mod
can use it", which asks for one result of each of the three and a scenario that draws from the mod's streams.

**Chosen: (a).** The widgets a pass passes is the one number that moves when any part of the tick is dropped:
it is the sum over a thousand widgets of the batch each drew times the share each drew, keyed by the ID the
allocator handed out, so a skipped allocation, a skipped draw of either kind or a tick run twice all reach
another number. The CLI prints it as `produced 27802398` on every run.

### What the mod's tick is

- 1,000 widgets a tick, each with an entity ID of its own from an allocator made at exactly that many
  maximum live IDs: the mod says how large its own world may get, which is what the allocator names when one
  too many is asked for (questions.md, A9).
- Every ID taken first, then the draws, then every ID given back, so the mod's world is empty between ticks
  and a tick costs what the next one does. The slots come back most-recently-freed first with further reuse
  counters (T10), so the second tick's first widget is the first tick's last slot on its second use - which
  is what `RunTick_ASecondTick_SamplesWidgetsWhoseSlotsCameBackWithFurtherCounters` pins as `999#3`.
- Each widget's stream is `RandomSource.ForEntity(seed, testmod:sampling, widget, tick)`: a batch of 1 to 100
  widgets from `NextLong`, then the share that passes from `NextFraction`, turned into whole widgets by
  `DMath.Scale`'s nearest-with-half-to-even rounding. Both counts are kept with `DMath.Add`, so an overflow
  would throw rather than wrap.

### Two implementations agree on what the mod's ticks fold

`tmp/t16/reference.py` models each piece from its own source rather than from `WidgetSampling.cs`: squares64
from Widynski's listing, T1's key fold, Lemire's algorithm 5 for the bounded draw, the top 32 bits of a word
for the fraction, the money rule's rounding for `Scale`, and T10's layout and reuse order for the allocator.
It lands on the five numbers the tests pin, each of them first computed by the reference and then met by the
C# on its first run:

| what | the reference | the tests |
|------|---------------|-----------|
| tick 0: widgets batched / passed | 49,276 / 24,811 | `RunTick_OneTick_BatchesAndPassesWhatEveryWidgetsOwnStreamDrew` |
| ticks 0 and 1 | 100,248 / 50,031 | `RunTick_ASecondTick_DrawsThatTicksOwnNumbersAndNotTheFirstsAgain` |
| a pass of 1,101 ticks: passed | 27,802,398 | `Bench_TheModsSuite_ReportsItsSamplingScenarioWithItsOwnNumbers_AndExitsZero`, and `produced` in every CLI run |
| the mod's own draw for slot 0 counter 1, tick 0 | 0xF39D09B90EA327A1 | `Sampler_OnTheSameSeedEntityAndTick_DrawsOtherNumbersThanAnEngineSystem` |
| an engine system's draw, same seed, entity and tick | 0x1E17030A32991F2F | the same test |

The last two are the goal's own point about a mod: the system's ID is the only part of the key that differs,
and the two words share no structure, so adding this mod changes no engine system's draws and the mod's
draws are its own.

### The scenario's numbers and its budget

| | median | 99th percentile | slowest tick | bytes | hitches |
|-|--------|-----------------|--------------|-------|---------|
| thirteen Release runs through the real verb | 17.5 to 17.8 us | to 22.8 us | to 73.0 us | 0 | 0 |
| the budget the mod declares | 34 us | 56 us | 200 us | 0 | - |

The median is 1.9x the slowest median measured and the 99th percentile 2.5x the worst, the multipliers
`fixed-math`, `rng-draws` and `entity-ids` use. The maximum is 2.7x the worst tick measured rather than a
frame, for the reason `entity-ids`' maximum is not a frame either: at 17.7 us a tick the worst of 1,101 is the
operating system taking the core away, and the maximum is also what counts a hitch, so a tighter one would
report hitches that are nothing of the sort. 17.6 us for a thousand widgets is **17.6 ns a widget**, which is
an entity ID allocated, a stream derived and two draws taken from it, the rounding, two checked adds and the
ID given back again.

### Evidence

- `pwsh -NoProfile -File scripts/check.ps1 -Full`: GREEN in 74.0s (78.3s at T15). Fast tier: GREEN in 11.9s.
- `dotnet test tests/Economicon.Cli.Tests --filter "FullyQualifiedName~WidgetSamplingTests"`: 10 passed.
  `--filter "FullyQualifiedName~TestModBenchTests|FullyQualifiedName~NamesAlreadyInUseTests|FullyQualifiedName~WidgetSamplingTests"`:
  27 passed.
- **What was looked at, not only the tests.** `econ bench` runs the engine's suite; a mod's scenarios are
  handed in in-process until the mod loader exists (M6), so the mod's suite was run through the real verb
  from a throwaway under git-ignored `tmp/t16/bench/` (A2) that references only the built `econ.dll`,
  `Economicon.Core.dll` and `TestMod.dll` with no project reference, and puts the mod's own assembly into the
  optimizer check (`BenchmarkHost.UnoptimisedAmong(typeof(SamplingBenchmark))`, which answered `none`). The
  baseline file is a temporary one under `tmp/t16/`, so nothing was recorded into
  `benchmarks/baselines.jsonl`: T17 records the baselines.

```
tmp\t16\bench\bin\Release\net10.0\modbench.exe bench testmod --baselines tmp\t16\baselines.jsonl
FAILED  testmod:sampling: median 17600 ns, 99th percentile 21000 ns, maximum 29300 ns, hitches 0, bytes 0
        testmod:sampling: the baseline for this machine is missing, so nothing says whether it got slower.
        produced 27802398
```

- The one failure on every run is the missing baseline for this machine, as `rng-draws`' and `entity-ids`'
  runs report until T17 records them; the scenario is inside its budget and at **exactly 0 bytes** on all
  thirteen runs. The `--json` row of one of them:

```
{"scenario":"testmod:sampling","passes":false,"medianNanoseconds":17700,"percentile99Nanoseconds":21700,"maximumNanoseconds":73000,"hitches":0,"allocatedBytes":0,"baseline":null,"failures":["testmod:sampling: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine."],"againstTheBaseline":[],"recorded":null,"produced":"27802398"}
```

- Zero bytes a tick is proved twice: `WidgetSamplingTests.RunTick_AfterWarmUp_AllocatesNothing` measures the
  mod's tick directly with `Economicon.Testing.Allocation`, and the verb's own report says `bytes 0` over a
  pass of 1,101 ticks. The allocator's storage doubles to its bound during the warm-up, which is where a
  growth belongs.
- `NamesAlreadyInUseTests.ScenariosOfTheStandInMod_AreNamesTheIdRuleAllows` now reads the mod's third
  scenario name against the ID rule too, so `testmod:sampling` is held to the same rule as the engine's own
  names.
- `TestModTests` is untouched and still green: the mod references `Economicon.Core` alone and sees none of its
  internals, which is what "through the public API alone" means here.

### Follow-ups noticed

- The mod's tick empties its own world every tick, so it never measures an allocator holding entities across
  ticks the way `engine:entity-ids` does. That is deliberate - the two scenarios would otherwise measure the
  same thing - but a mod that kept its entities would be the shape `m1-entities` wants a mod scenario for.
- `WidgetSampling` draws two kinds and not the third: nothing in the mod reaches `RandomSource.ForChunk`,
  because a chunk is a slice of a job's work and the job scheduler arrives with `m1-jobs`. A mod's chunk
  stream belongs in that child's own mod scenario.
- The mod's sampling does not take part in `econ diag`, where `Workshop` reports its metrics, zones and log
  lines. Adding the draws to that run would change `testmod:workshop`'s recorded baseline, which is the
  owner's to re-record; a mod's draws become visible in a run of their own with M2's `inspect`.

## 2026-12-09 - T17: the scenarios' first baselines on the owner's PC, and the numbers for the owner to read

**What changed.** `benchmarks/baselines.jsonl` gains three entries, every one of them a first record where no
baseline existed: `engine:rng-draws`, `engine:entity-ids` and `testmod:sampling`, the three scenarios this
goal added. No source file changed, and every entry that was already in the file - `engine:diag-load`
(both machine identities), `engine:dmath`, `engine:fixed-math`, `testmod:pricing`, `testmod:workshop` - is
untouched, byte for byte (`git diff --stat benchmarks/baselines.jsonl`: `3 +++`, three insertions and no
deletion).

```
{"scenario":"engine:entity-ids","cpu":"AMD Ryzen 9 9950X3D 16-Core Processor","architecture":"x64","os":"windows","logicalProcessors":16,"medianNanoseconds":7300,"percentile99Nanoseconds":10400,"maximumNanoseconds":80100}
{"scenario":"engine:rng-draws","cpu":"AMD Ryzen 9 9950X3D 16-Core Processor","architecture":"x64","os":"windows","logicalProcessors":16,"medianNanoseconds":2346900,"percentile99Nanoseconds":2410000,"maximumNanoseconds":2435600}
{"scenario":"testmod:sampling","cpu":"AMD Ryzen 9 9950X3D 16-Core Processor","architecture":"x64","os":"windows","logicalProcessors":16,"medianNanoseconds":17500,"percentile99Nanoseconds":19100,"maximumNanoseconds":26200}
```

Each is the median of five runs, each run its own process, which is what `--record` takes and what the store
was built for (`src/Economicon.Cli/BaselineRecording.cs`; work/m1-measurement/progress.md, T1). The machine
identity is the one an agent session reads inside the agent job - 16 logical processors - which is the
identity work/m1-fixed-math/progress.md's T19 decision record settled and the one every other entry recorded
by an agent already uses; nothing new was decided here.

**The machine, and what else was running.** AMD Ryzen 9 9950X3D, x64, windows, inside the agent job: cores
16-31, mask `0xFFFF0000`, BelowNormal (`pwsh scripts/agent-job.ps1 -Show`, and every report line below says
the same). Nothing else of mine ran during the recording runs - no build, no test host, no gate - and the
owner's game was not running. Each run below was taken one at a time, in its own process, nothing else
measuring beside it; the wider maxima in the tables are the machine's own background, not a second pass of
mine.

### The engine suite

Built with `dotnet build -c Release Economicon.slnx`, then, from the repository root, five times:

```
src\Economicon.Cli\bin\Release\net10.0\econ.exe bench engine --record --json
```

| run | `rng-draws` median / 99th / max | `entity-ids` median / 99th / max | bytes | hitches | `produced` |
|---|---|---|---|---|---|
| 1 | 2,350,200 / 2,421,100 / 2,435,600 | 7,200 / 7,600 / 80,100 | 0 | 0 | `0xD1E940238A00AE71`, `0x3E04D91D9703ECE4` |
| 2 | 2,346,900 / 2,410,000 / 2,412,900 | 7,300 / 11,200 / 84,000 | 0 | 0 | the same two |
| 3 | 2,344,600 / 2,401,400 / 2,622,500 | 7,300 / 10,700 / 90,700 | 0 | 0 | the same two |
| 4 | 2,343,500 / 2,381,000 / 2,392,200 | 7,300 / 7,800 / 70,400 | 0 | 0 | the same two |
| 5 | 2,351,300 / 2,428,400 / 2,530,300 | 7,200 / 10,400 / 44,300 | 0 | 0 | the same two |

All times in nanoseconds. Every run of both new scenarios is inside its budget (`rng-draws` 4.6 / 6.3 /
6.9 ms, T14; `entity-ids` 14 / 32 / 300 us, T15) and at **exactly 0 bytes**, with no hitch. The three
scenarios that already had a baseline passed on all five runs (`diag-load` medians 55,700 / 55,700 / 55,600 /
55,500 / 55,800 ns, `fixed-math` 1,312,400 / 1,310,800 / 1,310,200 / 1,314,400 / 1,311,600 ns, `dmath`
4,095,800 / 4,085,700 / 4,109,300 / 4,167,900 / 3,974,700 ns), so each run's exit 1 was the two missing
baselines alone and nothing else. The fifth run wrote both baselines, which is the `recorded` field of its
report below.

`produced` is the same pair of folds in all five runs - `0xD1E940238A00AE71` for `rng-draws`' 106 ticks of a
million draws and `0x3E04D91D9703ECE4` for `entity-ids`' 10,101 ticks of a thousand allocations and removals -
so the five runs the baseline is the median of all did the same work, down to the bits (A11).

The `--json` report of each run, in order:

```
{"suite":"engine","machine":{"cpu":"AMD Ryzen 9 9950X3D 16-Core Processor","architecture":"x64","os":"windows","logicalProcessors":16},"allowedProcessors":"16-31 (mask 0xFFFF0000)","baselineFile":"C:\\Users\\Trenton\\source\\repos\\economicon--m1-rng-ids\\benchmarks\\baselines.jsonl","passed":3,"failed":2,"scenarios":[{"scenario":"engine:diag-load","passes":true,"medianNanoseconds":55700,"percentile99Nanoseconds":62100,"maximumNanoseconds":179100,"hitches":0,"allocatedBytes":0,"baseline":{"medianNanoseconds":59400,"percentile99Nanoseconds":66500,"maximumNanoseconds":186000},"failures":[],"againstTheBaseline":["engine:diag-load: the median of 55700 ns is -6.2 % against its baseline of 59400 ns.","engine:diag-load: the 99th percentile of 62100 ns is -6.6 % against its baseline of 66500 ns."],"recorded":null,"produced":null},{"scenario":"engine:fixed-math","passes":true,"medianNanoseconds":1312400,"percentile99Nanoseconds":1340800,"maximumNanoseconds":1344000,"hitches":0,"allocatedBytes":0,"baseline":{"medianNanoseconds":1355100,"percentile99Nanoseconds":1382100,"maximumNanoseconds":1403800},"failures":[],"againstTheBaseline":["engine:fixed-math: the median of 1312400 ns is -3.2 % against its baseline of 1355100 ns.","engine:fixed-math: the 99th percentile of 1340800 ns is -3.0 % against its baseline of 1382100 ns."],"recorded":null,"produced":"192056.1716371523"},{"scenario":"engine:dmath","passes":true,"medianNanoseconds":4095800,"percentile99Nanoseconds":4152300,"maximumNanoseconds":4452900,"hitches":0,"allocatedBytes":0,"baseline":{"medianNanoseconds":4235800,"percentile99Nanoseconds":4347100,"maximumNanoseconds":4366800},"failures":[],"againstTheBaseline":["engine:dmath: the median of 4095800 ns is -3.3 % against its baseline of 4235800 ns.","engine:dmath: the 99th percentile of 4152300 ns is -4.5 % against its baseline of 4347100 ns."],"recorded":null,"produced":null},{"scenario":"engine:rng-draws","passes":false,"medianNanoseconds":2350200,"percentile99Nanoseconds":2421100,"maximumNanoseconds":2435600,"hitches":0,"allocatedBytes":0,"baseline":null,"failures":["engine:rng-draws: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine."],"againstTheBaseline":[],"recorded":{"run":1,"ofRuns":5,"baseline":null},"produced":"0xD1E940238A00AE71"},{"scenario":"engine:entity-ids","passes":false,"medianNanoseconds":7200,"percentile99Nanoseconds":7600,"maximumNanoseconds":80100,"hitches":0,"allocatedBytes":0,"baseline":null,"failures":["engine:entity-ids: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine."],"againstTheBaseline":[],"recorded":{"run":1,"ofRuns":5,"baseline":null},"produced":"0x3E04D91D9703ECE4"}]}
{"suite":"engine","machine":{"cpu":"AMD Ryzen 9 9950X3D 16-Core Processor","architecture":"x64","os":"windows","logicalProcessors":16},"allowedProcessors":"16-31 (mask 0xFFFF0000)","baselineFile":"C:\\Users\\Trenton\\source\\repos\\economicon--m1-rng-ids\\benchmarks\\baselines.jsonl","passed":3,"failed":2,"scenarios":[{"scenario":"engine:diag-load","passes":true,"medianNanoseconds":55700,"percentile99Nanoseconds":58200,"maximumNanoseconds":116000,"hitches":0,"allocatedBytes":0,"baseline":{"medianNanoseconds":59400,"percentile99Nanoseconds":66500,"maximumNanoseconds":186000},"failures":[],"againstTheBaseline":["engine:diag-load: the median of 55700 ns is -6.2 % against its baseline of 59400 ns.","engine:diag-load: the 99th percentile of 58200 ns is -12.5 % against its baseline of 66500 ns."],"recorded":null,"produced":null},{"scenario":"engine:fixed-math","passes":true,"medianNanoseconds":1310800,"percentile99Nanoseconds":1316400,"maximumNanoseconds":1335900,"hitches":0,"allocatedBytes":0,"baseline":{"medianNanoseconds":1355100,"percentile99Nanoseconds":1382100,"maximumNanoseconds":1403800},"failures":[],"againstTheBaseline":["engine:fixed-math: the median of 1310800 ns is -3.3 % against its baseline of 1355100 ns.","engine:fixed-math: the 99th percentile of 1316400 ns is -4.8 % against its baseline of 1382100 ns."],"recorded":null,"produced":"192056.1716371523"},{"scenario":"engine:dmath","passes":true,"medianNanoseconds":4085700,"percentile99Nanoseconds":4138900,"maximumNanoseconds":4163600,"hitches":0,"allocatedBytes":0,"baseline":{"medianNanoseconds":4235800,"percentile99Nanoseconds":4347100,"maximumNanoseconds":4366800},"failures":[],"againstTheBaseline":["engine:dmath: the median of 4085700 ns is -3.5 % against its baseline of 4235800 ns.","engine:dmath: the 99th percentile of 4138900 ns is -4.8 % against its baseline of 4347100 ns."],"recorded":null,"produced":null},{"scenario":"engine:rng-draws","passes":false,"medianNanoseconds":2346900,"percentile99Nanoseconds":2410000,"maximumNanoseconds":2412900,"hitches":0,"allocatedBytes":0,"baseline":null,"failures":["engine:rng-draws: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine."],"againstTheBaseline":[],"recorded":{"run":2,"ofRuns":5,"baseline":null},"produced":"0xD1E940238A00AE71"},{"scenario":"engine:entity-ids","passes":false,"medianNanoseconds":7300,"percentile99Nanoseconds":11200,"maximumNanoseconds":84000,"hitches":0,"allocatedBytes":0,"baseline":null,"failures":["engine:entity-ids: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine."],"againstTheBaseline":[],"recorded":{"run":2,"ofRuns":5,"baseline":null},"produced":"0x3E04D91D9703ECE4"}]}
{"suite":"engine","machine":{"cpu":"AMD Ryzen 9 9950X3D 16-Core Processor","architecture":"x64","os":"windows","logicalProcessors":16},"allowedProcessors":"16-31 (mask 0xFFFF0000)","baselineFile":"C:\\Users\\Trenton\\source\\repos\\economicon--m1-rng-ids\\benchmarks\\baselines.jsonl","passed":3,"failed":2,"scenarios":[{"scenario":"engine:diag-load","passes":true,"medianNanoseconds":55600,"percentile99Nanoseconds":58200,"maximumNanoseconds":111600,"hitches":0,"allocatedBytes":0,"baseline":{"medianNanoseconds":59400,"percentile99Nanoseconds":66500,"maximumNanoseconds":186000},"failures":[],"againstTheBaseline":["engine:diag-load: the median of 55600 ns is -6.4 % against its baseline of 59400 ns.","engine:diag-load: the 99th percentile of 58200 ns is -12.5 % against its baseline of 66500 ns."],"recorded":null,"produced":null},{"scenario":"engine:fixed-math","passes":true,"medianNanoseconds":1310200,"percentile99Nanoseconds":1316700,"maximumNanoseconds":1318400,"hitches":0,"allocatedBytes":0,"baseline":{"medianNanoseconds":1355100,"percentile99Nanoseconds":1382100,"maximumNanoseconds":1403800},"failures":[],"againstTheBaseline":["engine:fixed-math: the median of 1310200 ns is -3.3 % against its baseline of 1355100 ns.","engine:fixed-math: the 99th percentile of 1316700 ns is -4.7 % against its baseline of 1382100 ns."],"recorded":null,"produced":"192056.1716371523"},{"scenario":"engine:dmath","passes":true,"medianNanoseconds":4109300,"percentile99Nanoseconds":4164900,"maximumNanoseconds":4368800,"hitches":0,"allocatedBytes":0,"baseline":{"medianNanoseconds":4235800,"percentile99Nanoseconds":4347100,"maximumNanoseconds":4366800},"failures":[],"againstTheBaseline":["engine:dmath: the median of 4109300 ns is -3.0 % against its baseline of 4235800 ns.","engine:dmath: the 99th percentile of 4164900 ns is -4.2 % against its baseline of 4347100 ns."],"recorded":null,"produced":null},{"scenario":"engine:rng-draws","passes":false,"medianNanoseconds":2344600,"percentile99Nanoseconds":2401400,"maximumNanoseconds":2622500,"hitches":0,"allocatedBytes":0,"baseline":null,"failures":["engine:rng-draws: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine."],"againstTheBaseline":[],"recorded":{"run":3,"ofRuns":5,"baseline":null},"produced":"0xD1E940238A00AE71"},{"scenario":"engine:entity-ids","passes":false,"medianNanoseconds":7300,"percentile99Nanoseconds":10700,"maximumNanoseconds":90700,"hitches":0,"allocatedBytes":0,"baseline":null,"failures":["engine:entity-ids: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine."],"againstTheBaseline":[],"recorded":{"run":3,"ofRuns":5,"baseline":null},"produced":"0x3E04D91D9703ECE4"}]}
{"suite":"engine","machine":{"cpu":"AMD Ryzen 9 9950X3D 16-Core Processor","architecture":"x64","os":"windows","logicalProcessors":16},"allowedProcessors":"16-31 (mask 0xFFFF0000)","baselineFile":"C:\\Users\\Trenton\\source\\repos\\economicon--m1-rng-ids\\benchmarks\\baselines.jsonl","passed":3,"failed":2,"scenarios":[{"scenario":"engine:diag-load","passes":true,"medianNanoseconds":55500,"percentile99Nanoseconds":62800,"maximumNanoseconds":211800,"hitches":0,"allocatedBytes":0,"baseline":{"medianNanoseconds":59400,"percentile99Nanoseconds":66500,"maximumNanoseconds":186000},"failures":[],"againstTheBaseline":["engine:diag-load: the median of 55500 ns is -6.6 % against its baseline of 59400 ns.","engine:diag-load: the 99th percentile of 62800 ns is -5.6 % against its baseline of 66500 ns."],"recorded":null,"produced":null},{"scenario":"engine:fixed-math","passes":true,"medianNanoseconds":1314400,"percentile99Nanoseconds":1364900,"maximumNanoseconds":1388100,"hitches":0,"allocatedBytes":0,"baseline":{"medianNanoseconds":1355100,"percentile99Nanoseconds":1382100,"maximumNanoseconds":1403800},"failures":[],"againstTheBaseline":["engine:fixed-math: the median of 1314400 ns is -3.0 % against its baseline of 1355100 ns.","engine:fixed-math: the 99th percentile of 1364900 ns is -1.2 % against its baseline of 1382100 ns."],"recorded":null,"produced":"192056.1716371523"},{"scenario":"engine:dmath","passes":true,"medianNanoseconds":4167900,"percentile99Nanoseconds":4222500,"maximumNanoseconds":4222500,"hitches":0,"allocatedBytes":0,"baseline":{"medianNanoseconds":4235800,"percentile99Nanoseconds":4347100,"maximumNanoseconds":4366800},"failures":[],"againstTheBaseline":["engine:dmath: the median of 4167900 ns is -1.6 % against its baseline of 4235800 ns.","engine:dmath: the 99th percentile of 4222500 ns is -2.9 % against its baseline of 4347100 ns."],"recorded":null,"produced":null},{"scenario":"engine:rng-draws","passes":false,"medianNanoseconds":2343500,"percentile99Nanoseconds":2381000,"maximumNanoseconds":2392200,"hitches":0,"allocatedBytes":0,"baseline":null,"failures":["engine:rng-draws: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine."],"againstTheBaseline":[],"recorded":{"run":4,"ofRuns":5,"baseline":null},"produced":"0xD1E940238A00AE71"},{"scenario":"engine:entity-ids","passes":false,"medianNanoseconds":7300,"percentile99Nanoseconds":7800,"maximumNanoseconds":70400,"hitches":0,"allocatedBytes":0,"baseline":null,"failures":["engine:entity-ids: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine."],"againstTheBaseline":[],"recorded":{"run":4,"ofRuns":5,"baseline":null},"produced":"0x3E04D91D9703ECE4"}]}
{"suite":"engine","machine":{"cpu":"AMD Ryzen 9 9950X3D 16-Core Processor","architecture":"x64","os":"windows","logicalProcessors":16},"allowedProcessors":"16-31 (mask 0xFFFF0000)","baselineFile":"C:\\Users\\Trenton\\source\\repos\\economicon--m1-rng-ids\\benchmarks\\baselines.jsonl","passed":3,"failed":2,"scenarios":[{"scenario":"engine:diag-load","passes":true,"medianNanoseconds":55800,"percentile99Nanoseconds":58600,"maximumNanoseconds":135500,"hitches":0,"allocatedBytes":0,"baseline":{"medianNanoseconds":59400,"percentile99Nanoseconds":66500,"maximumNanoseconds":186000},"failures":[],"againstTheBaseline":["engine:diag-load: the median of 55800 ns is -6.1 % against its baseline of 59400 ns.","engine:diag-load: the 99th percentile of 58600 ns is -11.9 % against its baseline of 66500 ns."],"recorded":null,"produced":null},{"scenario":"engine:fixed-math","passes":true,"medianNanoseconds":1311600,"percentile99Nanoseconds":1339800,"maximumNanoseconds":1359400,"hitches":0,"allocatedBytes":0,"baseline":{"medianNanoseconds":1355100,"percentile99Nanoseconds":1382100,"maximumNanoseconds":1403800},"failures":[],"againstTheBaseline":["engine:fixed-math: the median of 1311600 ns is -3.2 % against its baseline of 1355100 ns.","engine:fixed-math: the 99th percentile of 1339800 ns is -3.1 % against its baseline of 1382100 ns."],"recorded":null,"produced":"192056.1716371523"},{"scenario":"engine:dmath","passes":true,"medianNanoseconds":3974700,"percentile99Nanoseconds":4002200,"maximumNanoseconds":4056600,"hitches":0,"allocatedBytes":0,"baseline":{"medianNanoseconds":4235800,"percentile99Nanoseconds":4347100,"maximumNanoseconds":4366800},"failures":[],"againstTheBaseline":["engine:dmath: the median of 3974700 ns is -6.2 % against its baseline of 4235800 ns.","engine:dmath: the 99th percentile of 4002200 ns is -7.9 % against its baseline of 4347100 ns."],"recorded":null,"produced":null},{"scenario":"engine:rng-draws","passes":false,"medianNanoseconds":2351300,"percentile99Nanoseconds":2428400,"maximumNanoseconds":2530300,"hitches":0,"allocatedBytes":0,"baseline":null,"failures":["engine:rng-draws: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine."],"againstTheBaseline":[],"recorded":{"run":5,"ofRuns":5,"baseline":{"medianNanoseconds":2346900,"percentile99Nanoseconds":2410000,"maximumNanoseconds":2435600}},"produced":"0xD1E940238A00AE71"},{"scenario":"engine:entity-ids","passes":false,"medianNanoseconds":7200,"percentile99Nanoseconds":10400,"maximumNanoseconds":44300,"hitches":0,"allocatedBytes":0,"baseline":null,"failures":["engine:entity-ids: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine."],"againstTheBaseline":[],"recorded":{"run":5,"ofRuns":5,"baseline":{"medianNanoseconds":7300,"percentile99Nanoseconds":10400,"maximumNanoseconds":80100}},"produced":"0x3E04D91D9703ECE4"}]}
```

### The mod's scenario

`econ bench` runs the engine's suite; a mod's scenarios are handed in in-process until the mod loader exists
(M6), so the mod's suite was run through the real verb from a throwaway under git-ignored `tmp/t17/bench/`
(A2) that references only the built `econ.dll`, `Economicon.Core.dll` and `TestMod.dll` with no project
reference, hands in `PricingBenchmark.Scenario()`, `WorkshopBenchmark.Scenario()` and
`SamplingBenchmark.Scenario()` - the mod's whole suite, so the two with baselines are judged against them in
the same pass the third is recorded in - and leaves the baseline file at the verb's default, so, run from the
repository root, it records into `benchmarks/baselines.jsonl` itself. It passes
`BenchmarkHost.UnoptimisedAmong(typeof(SamplingBenchmark))` beside the host's own check, which answered
`none`: the mod's own assembly is in the optimizer check too.

```
tmp\t17\bench\bin\Release\net10.0\modbench.exe bench testmod --record --json
```

| run | `sampling` median / 99th / max | `pricing` median / 99th / max | `workshop` median / 99th / max | bytes | hitches |
|---|---|---|---|---|---|
| 1 | 17,600 / 19,100 / 24,600 | 522,300 / 529,900 / 530,200 | 200 / 300 / 2,900 | 0 | 0 |
| 2 | 17,500 / 21,400 / 35,000 | 523,100 / 529,800 / 534,100 | 200 / 300 / 6,600 | 0 | 0 |
| 3 | 17,600 / 19,900 / 52,200 | 521,700 / 529,300 / 554,600 | 200 / 300 / 3,300 | 0 | 0 |
| 4 | 17,500 / 18,800 / 26,200 | 522,400 / 527,600 / 539,200 | 200 / 300 / 3,500 | 0 | 0 |
| 5 | 17,500 / 17,700 / 25,100 | 523,400 / 529,300 / 533,900 | 200 / 300 / 3,500 | 0 | 0 |

Nanoseconds again. `sampling` is inside its budget (34 / 56 / 200 us, T16) and at **0 bytes** on all five, and
`produced` is the same `27802398` every run - the widgets a pass of 1,101 ticks passes, the number T16's
Python reference computed from the pieces' own sources. `pricing` and `workshop` passed against the baselines
they already had on all five runs, so each run's exit 1 was `sampling`'s missing baseline alone. The fifth run
wrote its baseline.

The `--json` report of each run, in order:

```
{"suite":"testmod","machine":{"cpu":"AMD Ryzen 9 9950X3D 16-Core Processor","architecture":"x64","os":"windows","logicalProcessors":16},"allowedProcessors":"16-31 (mask 0xFFFF0000)","baselineFile":"C:\\Users\\Trenton\\source\\repos\\economicon--m1-rng-ids\\benchmarks\\baselines.jsonl","passed":2,"failed":1,"scenarios":[{"scenario":"testmod:pricing","passes":true,"medianNanoseconds":522300,"percentile99Nanoseconds":529900,"maximumNanoseconds":530200,"hitches":0,"allocatedBytes":0,"baseline":{"medianNanoseconds":553500,"percentile99Nanoseconds":584100,"maximumNanoseconds":664400},"failures":[],"againstTheBaseline":["testmod:pricing: the median of 522300 ns is -5.6 % against its baseline of 553500 ns.","testmod:pricing: the 99th percentile of 529900 ns is -9.3 % against its baseline of 584100 ns."],"recorded":null,"produced":"171001579522"},{"scenario":"testmod:workshop","passes":true,"medianNanoseconds":200,"percentile99Nanoseconds":300,"maximumNanoseconds":2900,"hitches":0,"allocatedBytes":0,"baseline":{"medianNanoseconds":200,"percentile99Nanoseconds":300,"maximumNanoseconds":4900},"failures":[],"againstTheBaseline":["testmod:workshop: the median of 200 ns is \u002B0.0 % against its baseline of 200 ns.","testmod:workshop: the 99th percentile of 300 ns is \u002B0.0 % against its baseline of 300 ns."],"recorded":null,"produced":null},{"scenario":"testmod:sampling","passes":false,"medianNanoseconds":17600,"percentile99Nanoseconds":19100,"maximumNanoseconds":24600,"hitches":0,"allocatedBytes":0,"baseline":null,"failures":["testmod:sampling: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine."],"againstTheBaseline":[],"recorded":{"run":1,"ofRuns":5,"baseline":null},"produced":"27802398"}]}
{"suite":"testmod","machine":{"cpu":"AMD Ryzen 9 9950X3D 16-Core Processor","architecture":"x64","os":"windows","logicalProcessors":16},"allowedProcessors":"16-31 (mask 0xFFFF0000)","baselineFile":"C:\\Users\\Trenton\\source\\repos\\economicon--m1-rng-ids\\benchmarks\\baselines.jsonl","passed":2,"failed":1,"scenarios":[{"scenario":"testmod:pricing","passes":true,"medianNanoseconds":523100,"percentile99Nanoseconds":529800,"maximumNanoseconds":534100,"hitches":0,"allocatedBytes":0,"baseline":{"medianNanoseconds":553500,"percentile99Nanoseconds":584100,"maximumNanoseconds":664400},"failures":[],"againstTheBaseline":["testmod:pricing: the median of 523100 ns is -5.5 % against its baseline of 553500 ns.","testmod:pricing: the 99th percentile of 529800 ns is -9.3 % against its baseline of 584100 ns."],"recorded":null,"produced":"171001579522"},{"scenario":"testmod:workshop","passes":true,"medianNanoseconds":200,"percentile99Nanoseconds":300,"maximumNanoseconds":6600,"hitches":0,"allocatedBytes":0,"baseline":{"medianNanoseconds":200,"percentile99Nanoseconds":300,"maximumNanoseconds":4900},"failures":[],"againstTheBaseline":["testmod:workshop: the median of 200 ns is \u002B0.0 % against its baseline of 200 ns.","testmod:workshop: the 99th percentile of 300 ns is \u002B0.0 % against its baseline of 300 ns."],"recorded":null,"produced":null},{"scenario":"testmod:sampling","passes":false,"medianNanoseconds":17500,"percentile99Nanoseconds":21400,"maximumNanoseconds":35000,"hitches":0,"allocatedBytes":0,"baseline":null,"failures":["testmod:sampling: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine."],"againstTheBaseline":[],"recorded":{"run":2,"ofRuns":5,"baseline":null},"produced":"27802398"}]}
{"suite":"testmod","machine":{"cpu":"AMD Ryzen 9 9950X3D 16-Core Processor","architecture":"x64","os":"windows","logicalProcessors":16},"allowedProcessors":"16-31 (mask 0xFFFF0000)","baselineFile":"C:\\Users\\Trenton\\source\\repos\\economicon--m1-rng-ids\\benchmarks\\baselines.jsonl","passed":2,"failed":1,"scenarios":[{"scenario":"testmod:pricing","passes":true,"medianNanoseconds":521700,"percentile99Nanoseconds":529300,"maximumNanoseconds":554600,"hitches":0,"allocatedBytes":0,"baseline":{"medianNanoseconds":553500,"percentile99Nanoseconds":584100,"maximumNanoseconds":664400},"failures":[],"againstTheBaseline":["testmod:pricing: the median of 521700 ns is -5.7 % against its baseline of 553500 ns.","testmod:pricing: the 99th percentile of 529300 ns is -9.4 % against its baseline of 584100 ns."],"recorded":null,"produced":"171001579522"},{"scenario":"testmod:workshop","passes":true,"medianNanoseconds":200,"percentile99Nanoseconds":300,"maximumNanoseconds":3300,"hitches":0,"allocatedBytes":0,"baseline":{"medianNanoseconds":200,"percentile99Nanoseconds":300,"maximumNanoseconds":4900},"failures":[],"againstTheBaseline":["testmod:workshop: the median of 200 ns is \u002B0.0 % against its baseline of 200 ns.","testmod:workshop: the 99th percentile of 300 ns is \u002B0.0 % against its baseline of 300 ns."],"recorded":null,"produced":null},{"scenario":"testmod:sampling","passes":false,"medianNanoseconds":17600,"percentile99Nanoseconds":19900,"maximumNanoseconds":52200,"hitches":0,"allocatedBytes":0,"baseline":null,"failures":["testmod:sampling: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine."],"againstTheBaseline":[],"recorded":{"run":3,"ofRuns":5,"baseline":null},"produced":"27802398"}]}
{"suite":"testmod","machine":{"cpu":"AMD Ryzen 9 9950X3D 16-Core Processor","architecture":"x64","os":"windows","logicalProcessors":16},"allowedProcessors":"16-31 (mask 0xFFFF0000)","baselineFile":"C:\\Users\\Trenton\\source\\repos\\economicon--m1-rng-ids\\benchmarks\\baselines.jsonl","passed":2,"failed":1,"scenarios":[{"scenario":"testmod:pricing","passes":true,"medianNanoseconds":522400,"percentile99Nanoseconds":527600,"maximumNanoseconds":539200,"hitches":0,"allocatedBytes":0,"baseline":{"medianNanoseconds":553500,"percentile99Nanoseconds":584100,"maximumNanoseconds":664400},"failures":[],"againstTheBaseline":["testmod:pricing: the median of 522400 ns is -5.6 % against its baseline of 553500 ns.","testmod:pricing: the 99th percentile of 527600 ns is -9.7 % against its baseline of 584100 ns."],"recorded":null,"produced":"171001579522"},{"scenario":"testmod:workshop","passes":true,"medianNanoseconds":200,"percentile99Nanoseconds":300,"maximumNanoseconds":3500,"hitches":0,"allocatedBytes":0,"baseline":{"medianNanoseconds":200,"percentile99Nanoseconds":300,"maximumNanoseconds":4900},"failures":[],"againstTheBaseline":["testmod:workshop: the median of 200 ns is \u002B0.0 % against its baseline of 200 ns.","testmod:workshop: the 99th percentile of 300 ns is \u002B0.0 % against its baseline of 300 ns."],"recorded":null,"produced":null},{"scenario":"testmod:sampling","passes":false,"medianNanoseconds":17500,"percentile99Nanoseconds":18800,"maximumNanoseconds":26200,"hitches":0,"allocatedBytes":0,"baseline":null,"failures":["testmod:sampling: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine."],"againstTheBaseline":[],"recorded":{"run":4,"ofRuns":5,"baseline":null},"produced":"27802398"}]}
{"suite":"testmod","machine":{"cpu":"AMD Ryzen 9 9950X3D 16-Core Processor","architecture":"x64","os":"windows","logicalProcessors":16},"allowedProcessors":"16-31 (mask 0xFFFF0000)","baselineFile":"C:\\Users\\Trenton\\source\\repos\\economicon--m1-rng-ids\\benchmarks\\baselines.jsonl","passed":2,"failed":1,"scenarios":[{"scenario":"testmod:pricing","passes":true,"medianNanoseconds":523400,"percentile99Nanoseconds":529300,"maximumNanoseconds":533900,"hitches":0,"allocatedBytes":0,"baseline":{"medianNanoseconds":553500,"percentile99Nanoseconds":584100,"maximumNanoseconds":664400},"failures":[],"againstTheBaseline":["testmod:pricing: the median of 523400 ns is -5.4 % against its baseline of 553500 ns.","testmod:pricing: the 99th percentile of 529300 ns is -9.4 % against its baseline of 584100 ns."],"recorded":null,"produced":"171001579522"},{"scenario":"testmod:workshop","passes":true,"medianNanoseconds":200,"percentile99Nanoseconds":300,"maximumNanoseconds":3500,"hitches":0,"allocatedBytes":0,"baseline":{"medianNanoseconds":200,"percentile99Nanoseconds":300,"maximumNanoseconds":4900},"failures":[],"againstTheBaseline":["testmod:workshop: the median of 200 ns is \u002B0.0 % against its baseline of 200 ns.","testmod:workshop: the 99th percentile of 300 ns is \u002B0.0 % against its baseline of 300 ns."],"recorded":null,"produced":null},{"scenario":"testmod:sampling","passes":false,"medianNanoseconds":17500,"percentile99Nanoseconds":17700,"maximumNanoseconds":25100,"hitches":0,"allocatedBytes":0,"baseline":null,"failures":["testmod:sampling: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine."],"againstTheBaseline":[],"recorded":{"run":5,"ofRuns":5,"baseline":{"medianNanoseconds":17500,"percentile99Nanoseconds":19100,"maximumNanoseconds":26200}},"produced":"27802398"}]}
```

### Both suites after the recording: exit 0

The owner's own check (goal.md, *How the owner will check it*, step 2), exactly as written there:

```
dotnet run -c Release --project src/Economicon.Cli -- bench engine --json
```

**exit 0**, five scenarios passed, every one inside its budget at 0 bytes, each with its baseline and the
difference from it:

```
{"suite":"engine","machine":{"cpu":"AMD Ryzen 9 9950X3D 16-Core Processor","architecture":"x64","os":"windows","logicalProcessors":16},"allowedProcessors":"16-31 (mask 0xFFFF0000)","baselineFile":"C:\\Users\\Trenton\\source\\repos\\economicon--m1-rng-ids\\benchmarks\\baselines.jsonl","passed":5,"failed":0,"scenarios":[{"scenario":"engine:diag-load","passes":true,"medianNanoseconds":56000,"percentile99Nanoseconds":61100,"maximumNanoseconds":129400,"hitches":0,"allocatedBytes":0,"baseline":{"medianNanoseconds":59400,"percentile99Nanoseconds":66500,"maximumNanoseconds":186000},"failures":[],"againstTheBaseline":["engine:diag-load: the median of 56000 ns is -5.7 % against its baseline of 59400 ns.","engine:diag-load: the 99th percentile of 61100 ns is -8.1 % against its baseline of 66500 ns."],"recorded":null,"produced":null},{"scenario":"engine:fixed-math","passes":true,"medianNanoseconds":1313200,"percentile99Nanoseconds":1349000,"maximumNanoseconds":1350400,"hitches":0,"allocatedBytes":0,"baseline":{"medianNanoseconds":1355100,"percentile99Nanoseconds":1382100,"maximumNanoseconds":1403800},"failures":[],"againstTheBaseline":["engine:fixed-math: the median of 1313200 ns is -3.1 % against its baseline of 1355100 ns.","engine:fixed-math: the 99th percentile of 1349000 ns is -2.4 % against its baseline of 1382100 ns."],"recorded":null,"produced":"192056.1716371523"},{"scenario":"engine:dmath","passes":true,"medianNanoseconds":3972800,"percentile99Nanoseconds":4022000,"maximumNanoseconds":4121100,"hitches":0,"allocatedBytes":0,"baseline":{"medianNanoseconds":4235800,"percentile99Nanoseconds":4347100,"maximumNanoseconds":4366800},"failures":[],"againstTheBaseline":["engine:dmath: the median of 3972800 ns is -6.2 % against its baseline of 4235800 ns.","engine:dmath: the 99th percentile of 4022000 ns is -7.5 % against its baseline of 4347100 ns."],"recorded":null,"produced":null},{"scenario":"engine:rng-draws","passes":true,"medianNanoseconds":2337000,"percentile99Nanoseconds":2397400,"maximumNanoseconds":2456900,"hitches":0,"allocatedBytes":0,"baseline":{"medianNanoseconds":2346900,"percentile99Nanoseconds":2410000,"maximumNanoseconds":2435600},"failures":[],"againstTheBaseline":["engine:rng-draws: the median of 2337000 ns is -0.4 % against its baseline of 2346900 ns.","engine:rng-draws: the 99th percentile of 2397400 ns is -0.5 % against its baseline of 2410000 ns."],"recorded":null,"produced":"0xD1E940238A00AE71"},{"scenario":"engine:entity-ids","passes":true,"medianNanoseconds":7400,"percentile99Nanoseconds":8400,"maximumNanoseconds":72500,"hitches":0,"allocatedBytes":0,"baseline":{"medianNanoseconds":7300,"percentile99Nanoseconds":10400,"maximumNanoseconds":80100},"failures":[],"againstTheBaseline":["engine:entity-ids: the median of 7400 ns is \u002B1.4 % against its baseline of 7300 ns.","engine:entity-ids: the 99th percentile of 8400 ns is -19.2 % against its baseline of 10400 ns."],"recorded":null,"produced":"0x3E04D91D9703ECE4"}]}
```

And the mod's suite through the throwaway, `modbench.exe bench testmod --json`: **exit 0**, all three
scenarios passed, `sampling` at its baseline to the hundred nanoseconds:

```
{"suite":"testmod","machine":{"cpu":"AMD Ryzen 9 9950X3D 16-Core Processor","architecture":"x64","os":"windows","logicalProcessors":16},"allowedProcessors":"16-31 (mask 0xFFFF0000)","baselineFile":"C:\\Users\\Trenton\\source\\repos\\economicon--m1-rng-ids\\benchmarks\\baselines.jsonl","passed":3,"failed":0,"scenarios":[{"scenario":"testmod:pricing","passes":true,"medianNanoseconds":520700,"percentile99Nanoseconds":527100,"maximumNanoseconds":527700,"hitches":0,"allocatedBytes":0,"baseline":{"medianNanoseconds":553500,"percentile99Nanoseconds":584100,"maximumNanoseconds":664400},"failures":[],"againstTheBaseline":["testmod:pricing: the median of 520700 ns is -5.9 % against its baseline of 553500 ns.","testmod:pricing: the 99th percentile of 527100 ns is -9.8 % against its baseline of 584100 ns."],"recorded":null,"produced":"171001579522"},{"scenario":"testmod:workshop","passes":true,"medianNanoseconds":200,"percentile99Nanoseconds":300,"maximumNanoseconds":3200,"hitches":0,"allocatedBytes":0,"baseline":{"medianNanoseconds":200,"percentile99Nanoseconds":300,"maximumNanoseconds":4900},"failures":[],"againstTheBaseline":["testmod:workshop: the median of 200 ns is \u002B0.0 % against its baseline of 200 ns.","testmod:workshop: the 99th percentile of 300 ns is \u002B0.0 % against its baseline of 300 ns."],"recorded":null,"produced":null},{"scenario":"testmod:sampling","passes":true,"medianNanoseconds":17500,"percentile99Nanoseconds":19500,"maximumNanoseconds":24500,"hitches":0,"allocatedBytes":0,"baseline":{"medianNanoseconds":17500,"percentile99Nanoseconds":19100,"maximumNanoseconds":26200},"failures":[],"againstTheBaseline":["testmod:sampling: the median of 17500 ns is \u002B0.0 % against its baseline of 17500 ns.","testmod:sampling: the 99th percentile of 19500 ns is \u002B2.1 % against its baseline of 19100 ns."],"recorded":null,"produced":"27802398"}]}
```

**What was looked at, not only the tests.** The text report of both suites, which is the form the owner and an
agent read without a window:

```
econ bench engine on AMD Ryzen 9 9950X3D 16-Core Processor, x64, windows, 16 logical processors
processors this run may use: 16-31 (mask 0xFFFF0000)
baselines: C:\Users\Trenton\source\repos\economicon--m1-rng-ids\benchmarks\baselines.jsonl (the default, 'benchmarks\baselines.jsonl' under the folder econ was run in)
the stored baseline is information: a difference from it does not fail the run, and --against <commit> is how a slowdown is judged.

ok      engine:diag-load: median 55400 ns, 99th percentile 58000 ns, maximum 106100 ns, hitches 0, bytes 0
        engine:diag-load: the median of 55400 ns is -6.7 % against its baseline of 59400 ns.
        engine:diag-load: the 99th percentile of 58000 ns is -12.8 % against its baseline of 66500 ns.
ok      engine:fixed-math: median 1305600 ns, 99th percentile 1313400 ns, maximum 1317400 ns, hitches 0, bytes 0
        engine:fixed-math: the median of 1305600 ns is -3.7 % against its baseline of 1355100 ns.
        engine:fixed-math: the 99th percentile of 1313400 ns is -5.0 % against its baseline of 1382100 ns.
        produced 192056.1716371523
ok      engine:dmath: median 4085400 ns, 99th percentile 4129200 ns, maximum 4138900 ns, hitches 0, bytes 0
        engine:dmath: the median of 4085400 ns is -3.6 % against its baseline of 4235800 ns.
        engine:dmath: the 99th percentile of 4129200 ns is -5.0 % against its baseline of 4347100 ns.
ok      engine:rng-draws: median 2373800 ns, 99th percentile 2398700 ns, maximum 2406600 ns, hitches 0, bytes 0
        engine:rng-draws: the median of 2373800 ns is +1.1 % against its baseline of 2346900 ns.
        engine:rng-draws: the 99th percentile of 2398700 ns is -0.5 % against its baseline of 2410000 ns.
        produced 0xD1E940238A00AE71
ok      engine:entity-ids: median 7200 ns, 99th percentile 10500 ns, maximum 42800 ns, hitches 0, bytes 0
        engine:entity-ids: the median of 7200 ns is -1.4 % against its baseline of 7300 ns.
        engine:entity-ids: the 99th percentile of 10500 ns is +1.0 % against its baseline of 10400 ns.
        produced 0x3E04D91D9703ECE4

5 scenarios: 5 passed, 0 failed.
```

```
ok      testmod:pricing: median 521100 ns, 99th percentile 525400 ns, maximum 525500 ns, hitches 0, bytes 0
        testmod:pricing: the median of 521100 ns is -5.9 % against its baseline of 553500 ns.
        testmod:pricing: the 99th percentile of 525400 ns is -10.0 % against its baseline of 584100 ns.
        produced 171001579522
ok      testmod:workshop: median 200 ns, 99th percentile 300 ns, maximum 2900 ns, hitches 0, bytes 0
        testmod:workshop: the median of 200 ns is +0.0 % against its baseline of 200 ns.
        testmod:workshop: the 99th percentile of 300 ns is +0.0 % against its baseline of 300 ns.
ok      testmod:sampling: median 17500 ns, 99th percentile 19400 ns, maximum 24600 ns, hitches 0, bytes 0
        testmod:sampling: the median of 17500 ns is +0.0 % against its baseline of 17500 ns.
        testmod:sampling: the 99th percentile of 19400 ns is +1.6 % against its baseline of 19100 ns.
        produced 27802398

3 scenarios: 3 passed, 0 failed.
```

Every scenario of both suites now says `ok`, prints its own times, its zero bytes and the fold of its pass,
and names the difference from the baseline this task recorded. The three folds are the same in every run
above, so a reader of a report on another machine can compare them without running a test.

### What a million fresh streams and draws cost, against the same loop's own cost

The number goal.md's *You'll get* line stands on ("a million random numbers within the time of one frame"),
remeasured on the code as it now stands, in a throwaway under git-ignored `tmp/t17/probe/` (A2) that calls
the real `RngDrawsLoad.RunTick` - the `engine:rng-draws` tick itself, through the built `econ.dll` with no
project reference - and beside it the same loop over the same million IDs with the draw taken out: the array
read, the key parts and the fold, which is what a tick costs before a single stream is derived. Medians of
101 ticks after 5 warm-up ticks, Release, `TieredCompilation` off, in the agent job; three runs:

| run | a tick with the draws | the same loop, no draws | a fresh stream and a draw |
|---|---|---|---|
| 1 | 2.347 ms | 0.556 ms | 1.791 ns |
| 2 | 2.340 ms | 0.555 ms | 1.784 ns |
| 3 | 2.356 ms | 0.556 ms | 1.800 ns |

```
tmp\t17\probe\bin\Release\net10.0\drawprobe.exe
a tick with the draws:    median 2.347 ms, 99th 2.418 ms, max 2.447 ms
the same loop, no draws:  median 0.556 ms, 99th 0.621 ms, max 0.623 ms
a fresh stream and a draw: 1.791 ns each (4.22x the loop's own cost)
(accumulated 0xD1E940238A00AE71, sink 53005618000000)
```

So **deriving a fresh stream and taking one 64-bit draw from it costs about 1.79 ns**, and a tick of a million
of them costs 2.35 ms, of which 0.56 ms is reading the 8 MB of entity IDs and folding the result. Against the
frame: the recorded median of 2.3469 ms is **51 % of the 4.6 ms** budget the scenario is held to (T14) and
**34 % of the 6.9 ms frame** at 144 fps, so a million draws cost about a third of one frame. Against T1's
prototype, which drew for lane numbers generated inline and never read memory: 1.12 ns there against 1.79 ns
here, the difference being the array the real scenario reads its IDs out of.

The probe's `accumulated` is `0xD1E940238A00AE71`, the same fold `econ bench` reports for the scenario's pass:
the probe runs 5 + 101 = 106 ticks numbered 0 to 105, which is exactly the suite's pass, so the loop the
numbers above were taken from is provably the loop the report measures and not a copy of it.

For `engine:entity-ids` the same arithmetic needs no probe: 7,300 ns for 1,000 allocations and 1,000 removals
is **3.65 ns a call**, which is T15's number against the recorded baseline rather than a single run.

### Evidence

- `src\Economicon.Cli\bin\Release\net10.0\econ.exe bench engine --record --json`, five runs, and
  `tmp\t17\bench\bin\Release\net10.0\modbench.exe bench testmod --record --json`, five runs: the tables and
  the reports above. The three baselines were written by the fifth run of each.
- `benchmarks/baselines.jsonl`: `git diff --stat` shows `3 +++` - three insertions, no deletion and no
  modified line - so no baseline was re-recorded. The transient
  `benchmarks/baselines.recording.jsonl` is gone, which is how "nothing is being recorded" looks
  (`BaselineRecording.Write`).
- Both suites after the recording: **exit 0**, 5 of 5 and 3 of 3 scenarios passed, every one inside its
  budget at 0 bytes with no hitch.
- `pwsh -NoProfile -File scripts/check.ps1 -Full`: GREEN in 69.8s (74.0s at T16). Fast tier: GREEN in 8.2s.
  No source file changed in this task, so nothing of the suite could have moved.
- The medians the baselines hold are the medians of the five runs' own numbers, which anyone can check from
  the tables: `rng-draws` 2,346,900 is the middle of 2,343,500 / 2,344,600 / **2,346,900** / 2,350,200 /
  2,351,300; `entity-ids` 7,300 of 7,200 / 7,200 / **7,300** / 7,300 / 7,300; `sampling` 17,500 of 17,500 /
  17,500 / **17,500** / 17,600 / 17,600.

### Follow-ups noticed

- The mod's suite still needs a throwaway host to be run at all, because `econ bench` knows only the engine's
  scenarios until the mod loader lands (M6). `m1-fixed-math`'s T19 noticed the same thing and it is still
  true: a mod's baseline can be recorded into the committed file by a throwaway built against the shipped
  assemblies, which is what both goals did, but the owner cannot repeat that step with `econ` alone. Worth a
  verb option or a mod path when M6 brings the loader.
- Every baseline in the file is this one PC at 16 logical processors, except `engine:diag-load`'s older entry
  at 32. CI never records one (the epic: CI never judges a time on a shared runner), so a second machine's
  baselines arrive only when the owner records them, and until then a run on another machine reports its
  times with "the baseline for this machine is missing".

## 2026-12-09 - T18: green here, green in the game repo, green on CI, and what the gates cost

The goal's last task proves the three gates of *Done when* item 9 and records what the goal added to the
developer loop. No source file changed in this task; everything below is measurement and record.

### 1. Both gates here

```
pwsh -NoProfile -File scripts/check.ps1
[ok  ] build             1.9s
[ok  ] tests (fast)      4.6s
[ok  ] guard scan        1.6s
GREEN in 8.1s

pwsh -NoProfile -File scripts/check.ps1 -Full
[ok  ] build             1.9s
[ok  ] tests (all)      67.2s
[ok  ] guard scan        1.6s
GREEN in 70.8s
```

### 2. What the goal cost the gates, measured in interleaved pairs

"Before the goal" is this branch's own starting point, `83e1dc0` (the merge-base with `main`, the commit this
branch's first code commit sat on), checked out detached in a throwaway worktree under git-ignored
`tmp/t18/before` (A2) and given one discarded warm-up run first so neither side paid a cold restore. The two
worktrees' gates then ran one after the other, twice per tier, in the agent job on the same machine minute:

| pair | tier | before (`83e1dc0`) | after (`e26f245`) |
|---|---|---|---|
| 1 | full | GREEN in 67.5s (build 1.9, tests 65.2, guard 0.4) | GREEN in 71.1s (build 1.9, tests 67.5, guard 1.7) |
| 2 | full | GREEN in 69.1s (build 2.0, tests 66.8, guard 0.4) | GREEN in 71.2s (build 2.0, tests 67.6, guard 1.6) |
| 1 | fast | GREEN in 16.5s (build 11.0, fast tests 5.1, guard 0.4) | GREEN in 8.2s (build 2.0, fast tests 4.6, guard 1.7) |
| 2 | fast | GREEN in 6.8s (build 1.9, fast tests 4.4, guard 0.4) | GREEN in 8.1s (build 1.9, fast tests 4.6, guard 1.6) |

(Fast pair 1's "before" build is 11.0s because the fast tier builds Debug, which that worktree had not built
yet; pair 2 is the warm reading and the one to read.)

So, **before the goal: full 67.5 / 69.1 s, fast 6.8 s. After: full 70.8 / 71.1 / 71.2 s, fast 8.1 / 8.2 s.**
The goal costs about **+2 s on the full tier and +1.3 s on the fast tier**, and the two parts are separable:

- **tests: +1.5 s full (65.2/66.8 -> 67.5/67.6), +0.2 s fast.** The goal added **223 test cases** - NUnit
  lists 3,568 here against 3,345 at `83e1dc0` (`dotnet test --list-tests` over the seven test projects:
  `Economicon.Core.Tests` 2,972 -> 3,148, `Economicon.Cli.Tests` 249 -> 286, `Economicon.Quality.Tests`
  85 -> 95, the other four unchanged) - of which the slow ones are five million-draw chi-squared cases (T9),
  a 1,000,000-key fingerprint (T8/T13) and a 1,000,000-cycle allocator soak (T12). `quality/TestAssemblyInfo.cs` runs fixtures in parallel, so they hide behind the
  suite's longest fixture; the full tier is still bounded by `Economicon.Core.Tests`' slowest fixture rather
  than by the sum of this goal's work.
- **guard scan: +1.2 s (0.4 -> 1.6 s) on both tiers, and none of it lands on `main`.** The scan walks the
  branch's diff against `main`; the "before" worktree is detached at a commit `main` already holds, so its
  diff is empty and it scans nothing. The 1.6 s is this branch's 37 commits and its granted
  `PublicAPI.Unshipped.txt` edits being checked, which is the cost of *having* a branch, not of the code the
  branch merges. Earlier sessions read the same 1.2 to 1.7 s (T13 to T17).

Against goal.md's *Performance* line - "no new limit; each fast test stays within the gate's 1 s" - the fast
tier holds: its tests moved 4.4 -> 4.6 s, and no fast test of this goal's own is near a second (T9's and
T12's million-draw work is `[Category("Slow")]`, which is why the fast tier barely moved).

### 3. `../tradegame-game` built against this worktree

That repo on `main` at `89dfc51`, nothing in it edited: `git -C ../tradegame-game status --porcelain` printed
nothing **before and after** the run (goal.md, *Out*: "Any change to `tradegame-game`").

To make sure the green could not be a stale no-op, this worktree's `src/Economicon.Core/bin/Release` and
`obj/Release` were deleted first, so the game's gate had to compile this worktree's engine itself. Then, with
the working directory in that repo and the environment variable `EngineRoot` set to
`C:/Users/Trenton/source/repos/economicon--m1-rng-ids/` (the trailing slash matters; its own
`Directory.Build.props:5` otherwise walks up to the main checkout), that repo's own gate:

```
EngineRoot=C:/Users/Trenton/source/repos/economicon--m1-rng-ids/ pwsh -NoProfile -File scripts/check.ps1 -Full
[ok  ] build             5.8s
[ok  ] tests (all)       2.2s
[ok  ] guard scan        0.2s
GREEN in 8.2s
exit=0
```

**It is this worktree's engine, and it carries this goal's types.** The dll beside the game and the dll this
run compiled in this worktree are the same bytes, and both differ from the main checkout's Release engine:

| `Economicon.Core.dll` | bytes | sha256 (first 8) |
|---|---|---|
| `../tradegame-game/src/Game/bin/Release/net10.0/` | 47,616 | `80d274af` |
| this worktree's `src/Economicon.Core/bin/Release/net10.0/` | 47,616 | `80d274af` |
| the main checkout's `src/Economicon.Core/bin/Release/net10.0/` | 39,936 | `a118ee4d` |

and the game's copy has all five of the goal's public types in its metadata (`grep -ac` on the dll finds
`NamespacedId`, `WorldSeed`, `RandomSource`, `EntityId` and `EntityIdAllocator`). The 39,936-byte engine the
game had linked before this run carried none of them: the main checkout's Release dll is that same size and
has no match for any of the five - nor for `Fixed64`, so that build predates `m1-fixed-math`'s merge. A game repo therefore gets this goal's API with no file of its
own changed, which is item 9's game-repo clause and *Moddability*'s "a C# mod reaches exactly what the
engine's own code reaches" seen from outside the engine.

### 4. CI on the goal branch

Run **[48217432584](https://github.com/tgg12321/economicon/actions/runs/48217432584)** on `e26f245`, the
goal's last code commit, 2026-12-09T02:59:49Z to 03:05:04Z, **success** in all four jobs:

| job | result |
|---|---|
| `check (windows-latest)` | success |
| `check (ubuntu-latest)` | success |
| `check (macos-latest)` | success |
| `native-aot` | success |

Each `check` job runs `-Full` **with `main`'s gate script** (`.github/workflows/ci.yml:23`), so the three OS
jobs are the cross-machine proof of items 1, 2, 3 and 6: T8's and T13's fingerprint constants and T9's
chi-squared statistics are the same on Windows x64, Linux x64 and macOS ARM64, judged by a gate this branch
cannot have edited. `native-aot` publishes `econ` with NativeAOT and requires byte-identical `info --json`,
`log.jsonl` and `metrics.json` from the native and the regular-runtime builds, so the goal's code is
AOT-clean. The twelve earlier runs on this branch are linked in their own sessions' entries.

**The branch's whole CI history, and the three reds in it.** 37 runs on this branch: **34 success, 3
failure**, and every red is a timing flake on the Windows runner in a test this goal did not write, green
again on the next run of the same code:

| run | commit | job | what failed |
|---|---|---|---|
| [48182504426](https://github.com/tgg12321/economicon/actions/runs/48182504426) | `a5b5fc1` (docs) | `check (macos-latest)` **cancelled** | not a test failure; the other three jobs succeeded |
| [48184035957](https://github.com/tgg12321/economicon/actions/runs/48184035957) | `653e3bf` (docs) | `check (windows-latest)` | `PublicApiGateTests.Check_WithAPublicApiChangeAndTheDeclaredApiUntouched_IsRedNamingTheSymbolUntilItIsReverted`: the nested gate run it starts to prove the declared-API check goes green again exited 1 because two *other* fast tests overran the 1 s fast-test limit on the loaded runner (`ReadFrom_AnEntryOnAMachineWithNoProcessor_ThrowsNamingTheFile` 1.1 s, `DiagJson_ExitsZero_AndPrintsOneJsonObjectWithTheRunIdAndThePathsOfTheThreeFiles` 1.2 s) |
| [48200777459](https://github.com/tgg12321/economicon/actions/runs/48200777459) | `8b204b3` | `check (windows-latest)` | `Dispose_OfAFolderReleasedWhileItWaits_RemovesItWithoutThrowing`: `IOException`, `held.txt` "used by another process" - the Windows file-lock race the test itself is about |

All three tests are older than this goal (`Economicon.Quality.Tests`, `Economicon.Cli.Tests` and
`Economicon.Testing.Tests`, none of them touched by it), all three pass here and on the tip's run, and both
reds are the shared runner's timing rather than a result: nothing about them differs by machine in the way
items 1 to 6 are about. They are follow-ups below, not this goal's work to fix - but they are why the branch's
run list is not 37 greens, and the owner should not read the two reds as this goal's code.

This task's own commit is docs, and its run is green too:
**[48219661540](https://github.com/tgg12321/economicon/actions/runs/48219661540)** on `f25af18`, 03:16:49Z to
03:21:45Z, all four jobs success - so the branch **tip** is green on the three OS jobs and the NativeAOT job,
not only the last code commit. `finish-goal` checks the tip again before the pull request, as the workflow
now says.

### 5. Looked at it, not only at the gates

- `econ info --json` on the Release build:
  `{"engine":"Economicon","contractVersion":0,"assemblies":[{"name":"Economicon.Core","tier":"L"},{"name":"econ","tier":null}]}`
  - exit 0, and `Economicon.Core`, which now holds the IDs, the allocator and the streams, still reports tier L.
- `src\Economicon.Cli\bin\Release\net10.0\econ.exe bench engine` (no `--record`), one run after the game's
  gate had rebuilt the engine: **5 of 5 scenarios ok, exit 0**, every one at **0 bytes** with **0 hitches**,
  and both of this goal's scenarios inside their budgets - `engine:rng-draws` median 2,385,000 ns (+1.6 % on
  its baseline, budget 4.6 ms) folding to `0xD1E940238A00AE71`, `engine:entity-ids` median 7,400 ns (+1.4 %,
  budget 14 µs) folding to `0x3E04D91D9703ECE4`. Both folds are the ones T14, T15 and T17 recorded, so the
  passes did the work they did then.
- `git status --porcelain benchmarks/` printed nothing after that run: no baseline was touched (the run had
  no `--record`, and item 3 of T17 stays true).
- The throwaway `tmp/t18/before` worktree was removed with `git worktree remove` after the pairs were read
  (A2: the numbers are kept here, the throwaway is not).

### 6. The goal's follow-ups, collected

None of these is a *Done when* item and none was needed by this goal's own use (workflow doc, *Keep the goal
the size it was approved at*); they are written down for whoever meets them next. The summary will carry them
to the owner.

**For `m1-world-schedule`** (the world and the schedule that will own these types)
- `WorldSeed` has no `ToString`; whoever first logs a seed should add an invariant one with the three-culture
  test `NamespacedId` has (T5).
- A source keyed by the default `NamespacedId` draws from system key 0 and nothing refuses it: a guard would
  be a branch in the engine's hottest path, so the place to refuse a system without an ID is where a system
  is handed its sources (T5).
- `RngDrawsLoad` and `EntityIdsLoad` fix their own seed and hold their own array because nothing hands them a
  world yet; when a `World` owns a seed and a store, both scenarios should take them from it and the sums
  their tests pin would move with them (T14, T15).

**For `m1-entities`** (the storage that will read these IDs)
- The allocator says how many IDs are live (`LiveCount`, T15) but not what its highest slot is, which a
  slot-indexed store will want so it can size its rows (T10, T11).
- The allocator exposes no way to read back or restore its own state (the reuse counters, the free-list head,
  the slot count), so `m1-table-stores-hashing` and M2's snapshots will have to add members to it (round 1).
- T10's ID-to-row and is-alive numbers are a prototype's loops, not real storage; re-measure them on the real
  rows, where the 7.2x gap between a slot index and a hash lookup is the part that will not move (T10).
- A narrower *stored* form of an entity ID (4 bytes instead of 8) can be derived from the 64-bit ID without
  changing the allocator, if storing millions per component ever shows that cost (T10).
- `Remove` pays a liveness check per call - 1,000 of `engine:entity-ids`' 2,000 calls - which a command buffer
  applying known-live IDs would not need; the 3.7 ns a call measured here includes it (T15).
- `engine:entity-ids` churns at the allocator's exact ceiling, so it never measures `GrowSlots` or a
  never-used slot; a growing world is a different scenario shape and belongs with that child's numbers (T15).
- A spent slot is never retired: after the per-slot ceiling throws, the spent slot stays at the head of the
  free list, so every later `Allocate` throws even with free and never-used slots left. T10's record names the
  fix (retire the exhausted slot and take a fresh one); nothing in the repo reaches a slot's two-billionth
  allocation (T10, round 1).
- `RandomSource.ForEntity(..., long entity, ...)` stays beside the `EntityId` overload (A10); narrow it if
  nothing but a chunk ever needs a bare number (T11).

**For `m1-jobs`**
- Nothing in TestMod reaches `RandomSource.ForChunk`, because a chunk is a slice of a job's work; a mod's
  chunk stream belongs in that child's own mod scenario (T16).

**The quality suite and the checks**
- `CultureSensitiveTextUse` scans only the ID's sources; the same hazard reaches any engine code that compares
  text for identity, so widening it to every tier L source is a goal of its own (T3).
- A *semantic* floating-point scan (every expression of floating-point type, not every line that spells one)
  needs a Roslyn workspace package, so it is the owner's call (T13).
- `CoreSources` walks `src/Economicon.Core` only; a fourth scan over another project would want its folder as
  an argument (T13).
- T1's *joint* neighbour screen - buckets of the pair (top bits of key i, top bits of key i+1), which scored
  10,699,634.9 against a mix that passed all five of T9's one-dimensional cases - lives only in T1's record.
  A later goal that changes the random function should bring it into the suite; this goal's protection against
  that change is the fingerprint, which moves on any one bit (T9).
- `squares64` has no published known-answer vectors; if the author's download is ever reachable, a
  known-answer test against it would be a cheap extra check beside the fingerprint (T1).
- Three fixtures fill a world by looping `Allocate` into an array; a fourth would earn a test helper (T12).
- The fraction row of the fingerprint reads the generator's top 32 bits only, so a future 32-bit draw kind
  wants a row of its own rather than leaning on it (T8).

**Two flaky tests on the Windows CI runner** (both older than this goal, both red once on this branch and
green on every other run; section 4 has the runs)
- `PublicApiGateTests.Check_WithAPublicApiChangeAndTheDeclaredApiUntouched_IsRedNamingTheSymbolUntilItIsReverted`
  starts a nested gate run and asserts it exits 0, so **any** fast test overrunning the 1 s limit on a loaded
  runner fails this test instead of its own. Two did (a baselines-file test at 1.1 s and a `diag --json` test
  at 1.2 s). Whoever owns that gate test should make it judge only the symbol it changed, and the two fast
  tests are near enough the limit to be worth a look.
- `Dispose_OfAFolderReleasedWhileItWaits_RemovesItWithoutThrowing` in `Economicon.Testing.Tests` races a real
  Windows file lock; it wants a retry window longer than the runner's worst moment.

**Smaller gaps, each with nothing in the repo reaching it**
- No closed-span `long` draw (`[min, max]`), so `[0, long.MaxValue]` cannot be asked for (T6).
- No `Fixed64` draw in a span other than `[0, 1)`; a caller multiplies by the width in one line (T7).
- The range draw and the fraction draw have no bench scenario of their own: `engine:rng-draws` measures
  `NextBits`, which goal.md's *Performance* table defines. The numbers they would report are in T6's and T7's
  entries (+2.4 ns a range draw, 2.39 ms against 2.35 ms for a million fractions) (T6, T7).
- `MetricSampler.CreateMeter`'s meter name is a pack name that nothing validates; it belongs with whatever
  first gives a pack an identity (T4).
- `engine:entity-ids`' maximum budget is 41x its median because a 7 µs tick sits near the timer's resolution,
  and the maximum is also what counts a hitch, so a hitch under 300 µs reads as none. A tighter maximum for
  the short scenarios wants the bench harness to measure a hitch against the median instead (T15, round 1).
- `NamespacedId` checks the length before the characters, so an over-long name that also holds an illegal
  character reports only the length; reporting every fault at once would want a collected message (T2,
  round 1).
- A `readonly RandomSource` field or an `in RandomSource` parameter would silently copy the struct and repeat
  its draws; nothing in the repo does it, and an analyzer would be worth more than a comment (T5).
- TestMod's sampling does not take part in `econ diag`; adding it would change a recorded baseline, which is
  the owner's to re-record (T16).
- A mod's bench suite still needs a throwaway host, because `econ bench` knows only the engine's scenarios
  until the mod loader lands in M6 - the owner cannot repeat the mod baseline step with `econ` alone (T17,
  and `m1-fixed-math`'s T19 before it).
- Every baseline in `benchmarks/baselines.jsonl` is this one PC; another machine's run reports "the baseline
  for this machine is missing" until the owner records one there (T17).

### 7. The assumptions the owner reads at the end

Eleven technical choices were taken under *Log and continue* and are written up in
`work/m1-rng-ids/questions.md` as **A1 to A11**: how proof that needs the owner's PC is recorded (A1), that
research prototypes keep their numbers and not their code (A2), one fingerprint row per piece (A3), the
metric test whose uppercase name became a legal one (A4, A7), that a stream can be keyed by a plain number so
streams could be built before entity IDs (A5, A10), the three-culture tests and the source scans that have
teeth (A6), the spread tests' two-sided band (A8), a world stating how many entities it may hold (A9), and the
one number `engine:rng-draws` reports to prove every draw ran (A11). **No question was parked for the owner:
`questions.md` holds no `Q` entry**, so nothing in this goal is waiting on an answer.

### Evidence

- `pwsh -NoProfile -File scripts/check.ps1 -Full`: GREEN in 70.8s, and 71.1s / 71.2s in the pairs above
  (69.8s at T17). Fast tier: GREEN in 8.1s / 8.2s.
- `../tradegame-game`'s own `-Full` gate against this worktree: GREEN in 8.2s, exit 0, that repo's
  `git status --porcelain` empty before and after, its engine dll byte-identical to this worktree's.
- CI runs [48217432584](https://github.com/tgg12321/economicon/actions/runs/48217432584) on `e26f245` and
  [48219661540](https://github.com/tgg12321/economicon/actions/runs/48219661540) on the tip `f25af18`: four
  jobs each, all success. The branch's 37 runs: 34 success, 3 failure, the three listed and explained in section 4.
- `dotnet test --list-tests`: 3,568 test cases here against 3,345 at `83e1dc0`.
- `econ bench engine`: 5 of 5 scenarios ok, exit 0, 0 bytes, 0 hitches, no baseline touched.

### Follow-ups noticed

- The guard scan's 1.2 s is proportional to the branch's diff against `main`, so a long-lived branch pays it
  on every gate run, fast tier included. 37 commits cost 1.2 s here; nothing is wrong, but a branch an order
  of magnitude longer would feel it, and the scan reads the diff once per run rather than caching it.
- The full tier is bounded by one fixture: this goal added five million-draw chi-squared tests, a
  million-key fingerprint and a million-cycle soak for +1.5 s, because the parallel fixtures hide behind
  `Economicon.Core.Tests`' longest one. That also means the next goal's slow tests are free only until they
  become the longest fixture, at which point the full tier jumps by whatever that fixture costs alone.

## 2026-12-09 - Adversary round 1

**Verdict: FIX FIRST.** The gate was green here before the review (`check.ps1 -Full`: GREEN in 70.3s) and
green again in the reviewer's own worktree (GREEN in 79.9s, exit 0). The review ran 15 mutations of the
goal's production code against the full Release suite; **13 were caught** by the suite as it stands (the
`squares64` output bit, the counter stride, the fold dropping the tick, the fold dropping the entity/chunk
salt, Lemire's rejection removed, the ID key without its finalizer, the fraction taken from the wrong word,
the removal bumping the counter twice, the allocator never reusing a slot, the entity-ID order without its
reuse tiebreak, and the ID length limit removed). **Two survived**, both in `EntityIdAllocator.IsAlive`.
Everything else the reviewer raised is a NOTE or a follow-up.

### Finding 1 (blocking, untested): both guards of `IsAlive` survive mutation

`src/Economicon.Core/EntityIdAllocator.cs:134-143`. Two one-character mutations leave
`check.ps1 -Full` fully green:

- dropping the parity half of `return reuse == id.Reuse && (reuse & 1) == 1;`. That half is what makes the
  layout need no live-flag array at all (T10's record), and without it `IsAlive` says yes to an ID whose
  counter is the *free* (even) counter of its slot - so `Remove` accepts it too, writes an odd counter back
  into a free slot and pushes that slot onto the free list a second time, after which two live IDs share one
  slot. The suite misses it because every case it has uses an ID the allocator itself handed out, whose
  counter differs from the free one, so the first half of the compare is enough on its own.
- widening the slot bound `if ((uint)slot >= (uint)_slotCount)` to `>`. `IsAlive` then throws
  `IndexOutOfRangeException` for a slot one past the end - which is exactly the case `Remove`'s own message
  names ("or it belongs to another world"), reachable by asking one world about another world's ID.

The shipped code is right in both places; what is missing is the test that holds it there. *Done when* item 2
rests on it ("a removed ID reads as not alive", "the default value ... reads as not alive"), and
`m1-entities` and M2's hashing will read `IsAlive` on IDs they did not allocate, so this is a task, not a
follow-up: **T19**, with the reviewer's three probes as its acceptance. No production change.

### What the review proved held

- An **independent Python reimplementation** of `squares64` from the five-round listing in arXiv:2004.06278,
  with the documented fold, Lemire bound and FNV-1a+Moremur key, reproduces **every pinned constant** exactly:
  the three ID keys, the first and second bits draws, the seed-0/entity-0/tick-0 and maximum-seed/-1/maximum-tick
  rows, both chunk constants, all five `NextLong` constants including `[long.MinValue, long.MaxValue)` =
  -2005662148988930144, and the fraction's raw `0x642A74E6`. The constants are therefore the algorithm's
  output and not whatever this code happened to print.
- **Stream separation**, checked against the fold's arithmetic rather than by sampling: an exact two-stream
  collision needs an entity-lane delta of 2,903,665,777 *together with* a tick delta of 378,684,245
  (Gauss-reduced basis of the lattice); the chunk salt lands on the entity salt only at a lane delta of
  5,117,314,309,545,539,306. Over every lane and tick delta up to 300,000 the nearest two stream starts are
  68,424,948 counter steps apart, so no two reachable streams overlap within any plausible draw count.
- **Scale**, at 1x, 4x and 16x the scenarios' sizes, 0 bytes at every size: `rng-draws` 1.99 / 7.96 / 34.4 ms
  median; allocator churn 7.4 µs at 100k live, 111 µs at 1M, 456 µs at 4M; `testmod:sampling` 16.6 / 142.1 /
  1421.4 µs - linear in the work, no steady-state allocation, no worst tick beyond about 1.6x its median.
- `econ bench engine --json`: 5 of 5 pass, 0 bytes and 0 hitches each, both of the goal's scenarios inside
  budget, and the folds `0xD1E940238A00AE71` / `0x3E04D91D9703ECE4` identical to the committed baselines and
  to the constants `EngineSuiteTests` pins.
- **The guardrails**: the only protected path touched is the granted `PublicAPI.Unshipped.txt`;
  `benchmarks/baselines.jsonl` gains exactly three lines with no deletion and no modification; nothing under
  `quality/`, `.github/`, `scripts/`, `.claude/` or `docs/agents/` changed; the three existing tests this goal
  edited got **stricter**, and so did the floating-point scan.
- **The decision records**: every mechanism the goal chose has one with at least two real options, sources
  opened in session and its own measurements, and the numbers do separate the candidates (Philox-4x64-10 at
  9.15 ms misses the frame; the unmixed fold and a one-round mixer score 1e7 against a 330.6 limit on the
  joint-neighbour screen).

### NOTES from round 1, and where each went

None of these blocks (workflow doc: wording, comments, naming and notes never block). Two were fixed in this
session, the rest are follow-ups the summary will carry.

Fixed here:
- The `m1-entities` follow-up above said the allocator "cannot say how many IDs are live"; `LiveCount` landed
  in T15, so the line now names only the highest slot. Its sibling line about reading back the allocator's
  state for snapshots is new.

Follow-ups (each already in section 6 of T18, or added there now):
- A `readonly RandomSource` field or an `in RandomSource` parameter copies the struct before every call, so it
  redraws its first word forever. Deterministic but silently wrong, and neither the API nor the gate catches
  it. Already a follow-up under T5; the reviewer's probe confirms it, and an analyzer is still worth more than
  a comment.
- A spent slot is never retired: once the per-slot ceiling throws, the spent slot stays at the head of the
  free list, so every later `Allocate` throws even with free and never-used slots left. T10's record already
  names "retire the exhausted slot and allocate a fresh one" as the fix; nothing in the repo reaches a slot's
  two-billionth allocation.
- `econ bench testmod` exits 2 ("Unknown suite 'testmod'"), so goal.md's *How the owner will check it* step 2
  reads `bench engine --json` for the two engine scenarios; the mod's scenario still needs a throwaway host
  until the mod loader lands in M6. Already a follow-up under T16 and T17; the summary will say which command
  the owner runs.
- `default(NamespacedId)` has key 0 and keys a perfectly usable stream, so two systems that forgot to set
  their ID would share one. Already a follow-up under T5: the place to refuse it is where a system is handed
  its sources, not in the engine's hottest path.
- `engine:entity-ids`' maximum budget (300 µs) is 41x its median, and the maximum is also what counts a hitch,
  so a hitch under 300 µs would be reported as none. The scenario's comment argues the trade-off (a 7 µs tick
  is at the timer's resolution); a tighter maximum for the short scenarios is a follow-up.
- `NamespacedId`'s length check runs before its character check, so an over-long name that also holds an
  illegal character reports only the length. Both messages quote the text and name a reason, which is what
  *Done when* item 1 asks; reporting the first fault only is ordinary validation.

### Risks the reviewer leaves on the record

- Stream separation rests on a linear fold into one shared counter space. Sound for every key this goal and
  the children named in its *Out* can reach (the lattice numbers above), but worth re-checking if a later
  child keys a lane by bits spanning 2^32 while ticks run into the billions.
- Cross-machine identity is proven by CI's three OS jobs; the reviewer could run only Windows x64 locally.
  The fingerprint constants make drift red, so anything CI does not cover is unproven rather than wrong.
- The live-ID ceiling is a constructor argument with no default (A9), so every later caller picks that number
  and under-stating it surfaces as an exception mid-tick. With the spent-slot note, both of the allocator's
  refusals are terminal for the world that hits them.

## 2026-12-09 - T19: the allocator's liveness guards, held by tests

Three tests in `tests/Economicon.Core.Tests/EntityIdAllocatorTests.cs`, beside the existing liveness cases.
No production file changed (`git diff --stat` over the task: one file, 73 insertions, all in the test file),
and `econ bench engine --json` still folds `engine:entity-ids` to `0x3E04D91D9703ECE4`, the committed
baseline's number, which is the allocator saying for itself that its behaviour is untouched.

- `IsAlive_OfAnIdCarryingAFreeSlotsCounter_IsFalse`: with `new EntityIdAllocator(4)`, one `Allocate` and one
  `Remove`, both `IsAlive(EntityId.Parse("0#2"))` (the even counter the freed slot now carries) and
  `IsAlive(EntityId.Parse("0#0"))` (the counter a slot has before its first hand-out) are false.
- `Remove_OfAnIdCarryingAFreeSlotsCounter_ThrowsAndLeavesTheAllocatorAlone`: after the same setup,
  `Remove(EntityId.Parse("0#2"))` and `Remove(EntityId.Parse("9#1"))` each throw `ArgumentException` and
  `LiveCount` is still zero.
- `IsAlive_OfASlotPastTheEnd_IsFalse`: an allocator of exactly 16 (`FirstSlots`, so its arrays are full) with
  16 allocations reads `IsAlive(EntityId.Parse("16#1"))` and `IsAlive(EntityId.Parse("2147483647#4294967295"))`
  as false without throwing - the cross-world case `Remove`'s own message names.

### The mutations each test catches

Run against the shipped `EntityIdAllocator` the three pass (15 of 15 in the class, 44 ms). Each mutation was
applied to `src/Economicon.Core/EntityIdAllocator.cs`, the class's tests run, and the file reverted with
`git checkout --`:

| Mutation | Result |
|----------|--------|
| `IsAlive`'s parity half dropped: `return reuse == id.Reuse && (reuse & 1) == 1;` -> `return reuse == id.Reuse;` | **Failed: 2** - `IsAlive_OfAnIdCarryingAFreeSlotsCounter_IsFalse` and `Remove_OfAnIdCarryingAFreeSlotsCounter_ThrowsAndLeavesTheAllocatorAlone`; 13 of 15 passed, so nothing else in the class covers it |
| the slot bound widened: `if ((uint)slot >= (uint)_slotCount)` -> `if ((uint)slot > (uint)_slotCount)` | **Failed: 1** - `IsAlive_OfASlotPastTheEnd_IsFalse`, with `System.IndexOutOfRangeException : Index was outside the bounds of the array.`; 14 of 15 passed |

The second mutation is why the test needs an allocator of exactly `FirstSlots`: at 16 live slots the arrays
are full, so slot 16 is a read off the end rather than a read of an unused element that would quietly return
zero. The maximum ID in the same test holds the `(uint)` cast that keeps a negative slot out.

### Evidence

- `pwsh -NoProfile -File scripts/check.ps1 -Full`: `GREEN in 79.3s` (build 10.1s, tests (all) 67.6s, guard
  scan 1.6s).
- `dotnet run -c Release --project src/Economicon.Cli -- bench engine --json`: `"passed":5,"failed":0`, every
  scenario 0 bytes and 0 hitches; `engine:entity-ids` median 7300 ns against its 7300 ns baseline,
  `engine:rng-draws` 2345300 ns against 2346900 ns.

No decision was needed: the task is the three probes the review wrote, with the guards they hold already
shipped. No new follow-up noticed; the allocator's two terminal refusals (the live-ID ceiling and the spent
slot) stay as the follow-ups round 1 recorded.

## 2026-12-09 - Adversary round 2

**Verdict: SHIP.** Round 2 re-checked round 1's findings only, as the finish-goal skill requires. The gate was
green in the reviewer's own fresh worktree at the branch tip `edda5b1`: `GREEN in 78.5s` (build 10.8s, tests
(all) 66.0s, guard scan 1.6s). **No finding survives, and round 2 found no new blocking problem in its scope.**

### Round 1's blocking Finding 1 is closed, re-proved by the reviewer's own mutations

The reviewer re-ran both mutations rather than reading T19's record, and each now turns the suite red:

- **`IsAlive`'s parity half dropped** (`src/Economicon.Core/EntityIdAllocator.cs:132`,
  `return reuse == id.Reuse && (reuse & 1) == 1;` -> `return reuse == id.Reuse;`): full gate **`RED in 73.3s`**,
  red through **both** of the tests T19 claims, not one. `IsAlive_OfAnIdCarryingAFreeSlotsCounter_IsFalse`
  fails `Expected: False But was: True`, and
  `Remove_OfAnIdCarryingAFreeSlotsCounter_ThrowsAndLeavesTheAllocatorAlone` fails twice over:
  `Expected: <System.ArgumentException> But was: null` **and** `allocator.LiveCount Expected: 0 But was: -1`.
  The negative live count is round 1's corruption showing itself, so the test witnesses the consequence and
  not only the refusal.
- **the slot bound widened** (`EntityIdAllocator.cs:126`, `>=` -> `>`): `Failed: 1, Passed: 14, Total: 15` in
  `EntityIdAllocatorTests`, the failure `IsAlive_OfASlotPastTheEnd_IsFalse` with `IndexOutOfRangeException`
  inside `IsAlive`. The reviewer confirmed the test's allocator is exactly `FirstSlots` (16) with 16
  allocations, so `_slotCount == _reuses.Length` and slot 16 is a genuine read off the end.

The three tests are **not self-fulfilling**: all three feed IDs built by `EntityId.Parse` of literal strings
(`"0#2"`, `"0#0"`, `"9#1"`, `"16#1"`, `"2147483647#4294967295"`), never a value the allocator handed them, and
`EntityId.Parse`/`Slot`/`Reuse` confirm `"0#2"` is slot 0, reuse 2 - the even counter a slot carries after one
allocate-and-remove. The reviewer's own extra mutation, **inverting** the parity test to `(reuse & 1) == 0`,
fails 10 of 15, so the class is not narrowly tuned to the two reported mutations.

**T19 changed no production behaviour.** `git diff 7178d1a..HEAD -- src/ benchmarks/ testmods/ quality/
scripts/ .github/` is empty; `ec5d836` touches only the test file (+73) and three `work/m1-rng-ids` files, and
`edda5b1` only status.md. `econ bench engine --json`: `"passed":5,"failed":0`, every scenario 0 bytes and 0
hitches, `engine:entity-ids` folding `0x3E04D91D9703ECE4` and `engine:rng-draws` `0xD1E940238A00AE71` -
both identical to the committed baselines and to round 1's numbers; `engine:entity-ids` median 7,300 ns
against its 7,300 ns baseline, `engine:rng-draws` 2,368,800 ns against 2,346,900 ns (+0.9 %), both in budget.

**CI at the code tip:** run [48226141002](https://github.com/tgg12321/economicon/actions/runs/48226141002) on
`ec5d836` - `native-aot`, `check (windows-latest)`, `check (ubuntu-latest)` and `check (macos-latest)` all
success. The branch tip `edda5b1` is a status.md-only commit, so those four jobs cover every line of code on
the branch. The two earlier red runs are the two pre-existing flaky tests section 4 already records; both
re-ran green.

### Round 1's notes and follow-ups: each still where round 1 put it

The reviewer checked all eight follow-up lines round 1 named against section 6 of T18 and found every one
present, including the two round 1 added there (the allocator exposing no way to read back or restore its
state, and the spent slot never being retired). The `m1-entities` line now names only the highest slot, as
round 1 said it had been corrected. The `readonly`/`in RandomSource` copy hazard, `default(NamespacedId)`
keying stream 0, `econ bench testmod` exiting 2, the `engine:entity-ids` maximum-against-median gap and
`NamespacedId`'s length-before-character ordering are all still follow-ups; round 1's judgement that none
blocks stands on the facts round 2 checked - none is a *Done when* item, none is reached by this goal's own
use, and none changed in T19.

### Round 2's own NOTES, and where each went

Neither blocks (workflow doc: notes never block), and both are answered by this session's remaining steps:

- summary.md was still empty when the reviewer looked, so the owner-facing text that carries the follow-ups
  and the bench-command caveat had not been written or reviewed by anyone. It is written in this session,
  right after this record, and it does name which `bench` command the owner runs.
- No CI run exists for the docs-only tip `edda5b1`. The code is byte-identical to `ec5d836`, which is green
  on all four jobs, and pushing this session's commits will produce a run of their own.

### Risks the reviewer leaves on the record

- Cross-machine identity still rests on CI's three OS jobs; the reviewer could run only Windows x64 locally.
  The fingerprint constants make any drift red, so what CI does not cover is unproven rather than wrong.
- The allocator's two terminal refusals (the live-ID ceiling with no default, A9, and the never-retired spent
  slot) remain follow-ups: whichever caller first under-states `maximumLiveIds` meets an exception mid-tick.
