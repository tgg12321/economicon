# Updating the engine

The engine moves on while your game is being built. This page is the whole of what that means for you: where
the engine version your game is checked against is written, how to move it, what to do when the move turns
your game red, and what it can cost you in saves.

It is not a step in building your first game, which is why it has no number. Come back to it the first time
the engine has something you want.

## Where the version is

Your game names the engine twice, and only one of them is a version.

- **Beside your game.** `Directory.Build.props` walks up for a folder called `economicon` and builds against
  whatever is in it. There is no version in that: your game is built against the engine checkout you have,
  whichever commit it happens to be on.
- **`engine-version.txt`.** One line, one commit. This is the version, and the only thing that reads it is
  `.github/workflows/check.yml`: on every push and every pull request, your game's CI checks the engine out at
  that commit and runs your full gate against it.

So the pin does not change what you build on your own machine - your checkout does - and your checkout does not
change what CI builds on. Moving the engine means moving both, and leaving one behind is the one mistake this
page exists to stop: a green machine and a red CI, or the other way round.

The commit in `engine-version.txt` has to be one that is pushed to the engine's own repository. A commit that
exists only in your checkout is one CI cannot check out, and the job fails before it builds anything.

## Moving it

Three steps, in this order. Nothing here is automatic: you choose when the engine moves.

**1. Move your checkout.** From your game's folder:

```pwsh
git -C ../economicon fetch origin
git -C ../economicon switch main
git -C ../economicon pull --ff-only
git -C ../economicon rev-parse HEAD
```

The last line prints the commit you are now on. Keep it - it is what you write down in step 3.

To move to a particular commit rather than the newest, `git -C ../economicon switch --detach <commit>`.

**2. Run your gate.** This is the whole of the check, and it is where a problem shows up:

```pwsh
pwsh -NoProfile -File scripts/check.ps1 -Full
```

`-Full` because that is what your CI runs: Release, and the slow tests as well. Fix whatever it says before
going on - the next section is about the kinds of breakage you will see. Your own gate forwards to the
engine's, so a check the engine gained since you last moved runs over your game the moment you do.

**3. Write the commit down, and commit it.**

```pwsh
# Put the commit from step 1 in engine-version.txt, then:
git add engine-version.txt
git commit -m "build against engine <commit>"
git push
```

Your CI now checks the engine your machine checks. If you changed your own code to get the gate green, that
goes in the same commit: the code and the engine it needs belong together in history, so going back is one
revert and not two.

## Trying an engine before you move to it

You do not have to move to find out whether you can.

- **The nightly run.** Your game's CI already runs itself against the engine's newest `main` every night, pin
  or no pin. A break coming towards you turns that run red days before you move, and your own pushes stay
  green meanwhile. Read it as a warning, not as a failure of what you pushed.
- **One run against one commit.** In your repository's Actions tab, run the check workflow by hand and give it
  an engine commit or branch. It checks that engine against your game once and changes nothing: no pin moves,
  and the next push is checked against the pin again.

Both of these exist so that moving the engine is never a surprise.

## When the engine's shared settings changed under the game

Your game imports two files from the engine checkout, and neither of them is yours:

| What you import | What it carries |
|-----------------|-----------------|
| `quality/Economicon.props`, from your `Directory.Build.props` | The target framework, the analyzers, warnings as errors, the determinism bans on your simulation half, and the settings a game on this engine is built with. |
| `quality/Packages.props`, from your `Directory.Packages.props` | Every package version your game uses. Your game pins none of its own. |

That is deliberate - a game on this engine is built and checked exactly the way the engine is - and it is why
an engine update can turn your own unchanged code red. The forms it takes, and what to do about each:

- **A new rule, or a rule raised to an error.** Your code compiled yesterday and does not today, and the
  message names an analyzer. **Fix the code.** The engine holds itself to the same rule in the same build, so
  there is a way to write what you meant that passes. Never reach for `#pragma warning disable`, a
  `[SuppressMessage]` or a setting of your own that switches the rule off: the next engine update will not
  put it back, and you will have lost the rule for good.
- **A package version moved.** You take the engine's versions, so a package your code calls can change under
  you. The compiler points at the call; the package's own release notes say what to write instead.
- **A package went away.** `Directory.Packages.props` no longer has a version for something your game
  references, and the build says so by name. Either the engine stopped using it - in which case add it to your
  own `Directory.Packages.props`, with a version of your own - or it was renamed.
- **The SDK moved.** The engine's `global.json` says which .NET SDK builds it, and your CI takes the SDK from
  that file, not from your repository. If your gate says the SDK is missing, install the one the engine's
  `global.json` names.

To see what actually changed in those two files between the engine you were on and the one you are moving to,
ask git for exactly that:

```pwsh
git -C ../economicon diff <the old commit>..<the new commit> -- quality
```

It is usually a short read, and it tells you what to expect before you spend a build finding out.

## What an update does not touch

- **Your content.** The packs, screens, looks and words in `src/Game/pack` are yours and are loaded by their
  own files, not compiled into the engine.
- **Your pin, until you move it.** Nothing in the engine reaches into your repository. The engine never opens
  a pull request on your game, and no engine change can move your pin.

## What an update can end: your saves

A save records what wrote it twice over: the content - the packs, their versions and a hash over their defs -
and the engine's own **simulation version**, the number that says which results this engine gives. A build
whose simulation version differs from the one written into the save refuses the save at its first bytes,
naming both numbers, and refuses it before any of the world reaches a store, so the world you were playing is
left as it was. Changing your own content refuses a save too, and says which pack differs.

The engine raises that number by hand, and only when a change can make the same seed, the same content and the
same commands give a different world: a system's arithmetic, the order the systems run in, the bytes a store
is written as. Most engine commits do not raise it, and across those your saves go on loading. The ones that
do raise it end every save made before them, because the world those saves hold is no longer the world this
engine would compute from the same inputs.

So when a move raises it, you choose:

- **Keep the old build for the saves that matter.** Your old checkout and your old pin still load them. This
  is the answer while a save is worth something: a run you are studying, a bug you are chasing, a game
  somebody is in the middle of.
- **Let the update end them.** Make new saves on the new engine and throw the old ones away. This is the usual
  answer while a game is being built, when a save is a few ticks of a test world.

Nothing you write brings a save across that number. Your own stores can declare a version and a step that
brings an older save's rows up to it - that is how a save outlives a change you make
([a save](7-a-save.md)) - but no step of yours can turn a world one engine computed into the world another
would have.

The save format carries a version of its own as well, and a build reads only the layouts it was written to
read - this one reads two, the current layout and the one before it. That is what this build happens to read,
and not a promise that a newer engine reads anything older.

## Going back

If a move turns out badly, both halves go back the way they came:

```pwsh
git -C ../economicon switch --detach <the old commit>
git revert <the commit that moved the pin>
pwsh -NoProfile -File scripts/check.ps1 -Full
```

Because the pin and whatever code the move needed are one commit, that revert is the whole of it.

## How this page is kept true

The commands on this page are not run by the numbered pages' walk: they name your own commits and folders,
so read them as the shape of what to type rather than as lines to paste. What the page claims, though, is held.

A test in the engine creates a game, builds it and runs its tests against one engine commit, makes a later
commit that changes the engine's shared settings, moves the game's pin to it, and builds and runs the game's
tests again. It is green against both, and it reads the version out of the engine assembly the game was built
against, so a move that quietly kept building the old engine would fail it.

What this page says about saves is held by two more tests. One reads this page: it fails if the section above
stops naming the simulation version and the refusal, if it stops telling you what to do when that number
moves, or if saves drift back into what an update does not touch. The other loads a save of another
simulation version into a world that has already run, and fails unless the engine refuses it naming both
numbers and leaves that world exactly as it was.
