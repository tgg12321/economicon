# Questions for the owner

Nothing is waiting on the owner. Technical assumptions agents made and carried on with are listed here as
`A` entries as the work reaches them; the entries headed `Owner review:` are the ones worth a look at the end.

## A1 (T2, 2026-12-23): The code is spelled out in a refusal only when a pack brought some
**Question:** Should `WithItsParts()` write `code: none` for a run whose packs carry no code, as it writes
`packs: none` and `modules: none`?
**Options:**
- *Leave the part out when it is empty.* Every refusal message and golden of a run without code mods reads
  exactly as it read before the part existed, which is what goal.md asks for under *Nothing moves without code
  mods* and what T2's first acceptance item spells out ("goldens pass unedited"). Two goldens carry the text
  (`ReplayRefusedJson.verified.txt`, `ReplayStoppedAtAReloadJson.verified.txt`).
- *Write `code: none`.* Reads uniformly with the other two lists, and says out loud that neither side brought
  code. It re-records two goldens and changes the wording of every refusal in a game with no code mods.
**Chosen:** Leave it out. An empty pack list is a statement about a run ("it read no pack at all"); an empty
code part is not - no pack of the run carries code, so there is nothing of the run to name. The number is
unaffected either way: `ValueOf` writes no `code` line for an empty part.
**To change it later:** one branch in `ContentFingerprint.WithItsParts`, the two goldens re-recorded, and the
one test that pins the no-code text (`WithItsParts_AFingerprintOfPacksThatBroughtNoCode_LeavesTheCodeOut`).

## A2 (T2, 2026-12-23): Every caller of the fingerprint now says what code it loaded, even when none
**Question:** Should the code part reach `ContentFingerprint.Of` as a required argument, or as an optional one
that defaults to no code?
**Options:**
- *Required.* No caller can build a fingerprint that silently leaves out code it did in fact load, which in a
  type whose whole job is to be exactly right is the failure worth preventing. It costs an explicit `[]` at
  every call site that has no code yet - 9 in `src/`, 20 in tests - and each is a visible place for T3, T4 and
  T6 to fill in.
- *Optional, defaulting to none.* No call site moves at all. The public API analyzer refuses it outright:
  `Of` is overloaded, and RS0026 bans optional parameters on an overloaded public method
  ("Do not add multiple overloads with optional parameters").
- *A second overload beside the three-argument one.* Allowed by the analyzer and moves no call site, but
  leaves two ways to build the same value, one of which quietly drops the code.
**Chosen:** Required, with the code part sitting where it is compared - after the modules, before the content
hash. T2's first acceptance item asks that the existing fingerprint tests pass "unedited"; what it is after is
that the numbers, goldens and recorded fingerprints do not move, and they do not. What moved is argument
lists: an added `[]`, with no expectation of any test touched.
**To change it later:** give the parameter a default (which needs RS0026 to stop applying) or add the second
overload; no stored format and no number depends on the choice.
