# Questions for the owner

Nothing is waiting on the owner. Technical assumptions agents make as they work are added here as `A`
entries for review at the end.

## A1 (T1, 2026-12-22): A screen's data is marked with one tag on the class and one on each value

**Question:** What does a mod write on a view model, and on each value or button a screen can use?

**Options:**

- One attribute on the class, every public property and method bound automatically. Shortest to write, but a
  property the author did not mean for a screen becomes part of the surface silently, and a property of a type
  the generator has no kind for would be dropped without a word (or make the build fail for the author's own
  reason).
- One attribute on the class plus one on each bound member. A line more per value, and in exchange a view
  model may hold anything else, and a marked property of an unsupported type is a clear build error (T3) rather
  than a silent omission.

**Chosen:** `[ViewModel]` on the class and `[Bound]` on each property or method, both in `Economicon.UI` as
goal.md requires. A bound property is a value a screen reads; a bound method is a command a button raises, so
one attribute covers both and the member kind says which. Opt-in is what makes T3's refusals possible.

**To change it later:** the two attribute types, the generator's two metadata-name constants and every marked
class in the repo (one today). The generated members and everything built on them are unaffected.

## A2 (T1, 2026-12-22): An unknown name is answered, not thrown, and kinds reuse the table vocabulary

**Question:** How does the lookup answer a name nothing has, and what names the kind of a value?

**Options:**

- Answer with the repo's `Try` pattern: `TryPropertyNamed(string, out int)` returning false and -1, as
  `TryFace`, `TryFind` and `TryGet` already do. A screen that names a value wrongly reports the name it could
  not bind, with the rest of the screen still working.
- Throw on an unknown name. Loses the name the binder wanted to report and makes a mod's typo fatal; the goal
  asks for not-found instead.
- A new enum for the kinds of value a view model holds, beside `ColumnKind`, which tables already use. Two
  words for the same three kinds.

**Chosen:** the `Try` pattern with -1, and `KindOf(int)` returning the existing public `ColumnKind`, so a table
column and a bound value speak one vocabulary. A wrong *index* still throws `ArgumentOutOfRangeException`
naming the view model: an index comes from this type's own lookup, so a bad one is a bug in the binder, not
input. No public type was added beyond the two attributes.

**To change it later:** the generated member signatures and their callers. `ColumnKind` gains `Truth` in T2
either way.
