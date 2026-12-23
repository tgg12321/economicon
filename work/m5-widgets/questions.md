# Questions for the owner

Nothing is parked: no task waits on an answer. Planning found no creative or guardrail choice, and goal.md
already names the recommendation for how the interface claims the pointer, so that is T3's to log rather than
to ask.

The choices goal.md leaves to agents (the widget-type interface, how state is stored, pointer capture rules,
which nested area takes the wheel, the tooltip's delay and placement, the first header click's direction,
whether a click on the selected row clears it, the engine type ids, the neutral default colours and sizes) are
recorded in progress.md by the task that makes each one.

Assumptions the owner can reverse are listed below as they are taken, each under an `A<n>` heading. T3's
claiming decision will be headed `Owner review:`, since it settles how clicks behave in every game built on
the engine.

## A1 (T1, 2026-12-22): Text too wide for its box takes more lines and is clipped, never shortened
**Question:** What does a text widget do with text wider than the box it is given?
**Options:** Wrap it at the box width with the character wrapping `TextLayout.Of` already does (what tables
use, no new code, long words break mid-word); shorten it with an ellipsis (needs a measuring pass per line and
a decision about where the ellipsis goes); let it overflow (the clip already cuts it, but the text reads as cut
off at a random character with nothing to say it continues).
**Chosen:** wrap at the content-box width through `TextLayout.Of`, and let the widget's clip cut whatever does
not fit the height. It is the one path tables already draw text through, so a text widget and a table cell wrap
the same way, and `TextWidgetTests` holds a line wider than its box to two lines.
**To change it later:** an ellipsis is a `TextType` change plus a look parameter for the character; nothing
outside `TextType` reads the laid-out glyphs, so no caller changes.

## A2 (T1, 2026-12-22): Colours, paddings and the tooltip delay all live in one looks value
**Question:** Where do a widget's colours and sizes come from, with no theme system in the engine yet?
**Options:** A `WidgetLooks` value passed into layout and draw (no state anywhere, a game or mod can pass its
own, nothing to register); static defaults on each kind (no parameter to thread, but a mod could not change
them and a presentation assembly must hold no static state); a theme registry (the shape a theme system would
want, but nothing in the goal needs one and it would be speculative).
**Chosen:** `WidgetLooks`, a readonly record struct with `WidgetLooks.Neutral` for its defaults, handed to
`WriteDrawList`. The tooltip delay (500 ms, the delay Windows itself uses) and the button padding sit in it
beside the colours, so every number a kind draws by comes from the caller rather than from the kind.
**To change it later:** a theme system would produce a `WidgetLooks` rather than replace it; the kinds read
their fields and would not change.

## A3 (T1, 2026-12-22): The test mod's own widget kind takes its highest value as a parameter
**Question:** Should the stand-in mod's warmth bar hold its full-scale value as a constant or take it in?
**Options:** A constructor parameter (the bar is content the mod configures, and the test can fill it at any
scale); a constant in the mod (one less parameter, but the number would be baked into code where a pack should
hold it).
**Chosen:** a constructor parameter, because the point of the stand-in mod is to show the path a real pack
takes, and a real pack's numbers come from data.
**To change it later:** one parameter on one test-mod type; nothing in the engine reads it.
