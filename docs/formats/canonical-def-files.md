# The canonical def files

Loaded content can be written back out as def files. The written form is *canonical*: the same loaded
content gives the same bytes on every machine, in any working directory, under any culture, however many
threads loaded it and whatever order the file system handed the files over. That is what makes it the form
the content fingerprint is taken over, and it is why these rules are stated here rather than left to a
writer's defaults.

The files are ordinary def files: the engine's own content reader loads them back, and a person or an agent
writing a pack by hand can follow the same rules and have the writer agree with them byte for byte.
`Economicon.Content.CanonicalContent.Of` builds the files and `WriteTo` puts them on the disk.

## Layout

One folder per pack of the load, in load order, named by the pack's ID. Each folder holds its manifest,
`pack.json`, and one def file, `defs/defs.json`, holding that pack's defs. A pack with no defs of its own
still gets the file, holding `[]`.

A def is written under the pack of the *file that declared it*, not the pack its own ID names. A mod that
replaces a def of the base game declares that def, so the replacement is written under the mod. This is the
grouping the dense IDs come from, so a written set of folders loads back to the same dense ID for every def.

## Text

UTF-8 with no byte order mark. A line feed (U+000A) for every line end, including one at the end of each
file. Two spaces of indentation a level, one value to a line, a field's value on the field's own line. No
comments. A container nothing was written in closes on the line it opened on (`[]`, `{}`).

A string is quoted and escaped only where JSON must escape: the quote, the backslash, and the control
characters. Everything else, `<` and `&` and every character beyond ASCII included, stands as itself.

## A def

A def is written as an object holding `type`, then `id`, then its own fields. Nothing else: by the time
content is written, inheritance has been resolved and patches applied, so what is written is the def the
simulation sees, with no `parent` and no patch operation.

Fields are written **in the order the def type's record declares them**, not sorted by name. The declaring
record is the one thing about a def type that no content file decides, so two defs of one type write their
fields alike however their files were written. A field holding nothing is left out, inside a nested record
too: leaving a field out is what gave it nothing, so the written file says exactly as much as the file it
came from.

| What the field holds | How it is written |
|------|------|
| A whole number (`long`) | Decimal ASCII digits with a leading `-` when negative, and nothing else: no grouping, no sign when positive, no exponent. The full range of a `long` is written as itself. |
| A rate or ratio (`Fixed64`) | The shortest decimal that reads back as the same value: the ten decimal places a `Fixed64` is written with, with trailing zeros, and then a trailing point, trimmed. So `0`, `2`, `-0.5`, and the smallest step a `Fixed64` holds as `0.0000000002`. The decimal separator is always a point. |
| Truth | `true` or `false`. |
| Text | A quoted string. |
| A reference to another def | The quoted `pack:name` of the def it points at. A dense integer means nothing outside the run that assigned it, so it never appears. |
| A rule | The quoted text of the rule, as the file that declared it wrote it. |
| A list | A JSON array, its items in the order its file wrote them. A list holds content, and nothing about its order is arbitrary, so nothing is sorted. An empty list is `[]`; an item holding nothing is `null`, which is the one place the form writes a null. |
| A nested record | A JSON object, under all the same rules. |

## The manifest

`id`, `version` and `gameVersions` always, in that order. `dependencies` after them when the pack has any,
each entry the plain ID of the pack it needs, or an object of `id` and `versions` when it needs a range of
versions. `carriesCode` last, and only when it is true: leaving it out is what says a pack carries no code.

A version range is written as the text the manifest declared it with. Two texts can mean one range
(`[1.0.0]` and `[1.0.0,1.0.0]`), and the canonical form keeps the one the pack wrote rather than inventing a
shortest spelling.

## An example

The sample base pack, written out. `sample/pack.json`:

```json
{
  "id": "sample",
  "version": "1.0.0",
  "gameVersions": "(,)"
}
```

and the first two defs of `sample/defs/defs.json`, a group and a thing:

```json
[
  {
    "type": "sample:group",
    "id": "sample:group-001",
    "members": [
      "sample:thing-001",
      "sample:thing-002"
    ],
    "measures": [
      {
        "weight": 0.5,
        "limit": 1
      },
      {
        "weight": 1.5,
        "limit": 2
      }
    ],
    "labels": [
      "one",
      "two"
    ],
    "flags": [
      true,
      false
    ],
    "rates": [
      0.25,
      0.75
    ]
  },
  {
    "type": "sample:thing",
    "id": "sample:thing-001",
    "count": 1,
    "rate": 0.5,
    "enabled": true,
    "label": "thing one",
    "needs": "sample:thing-002",
    "steps": [
      1,
      2,
      3
    ],
    "measure": {
      "weight": 0.25,
      "limit": 4
    },
    "source": {
      "from": "sample:thing-002"
    },
    "output": "self.rate * 2.0 + sqrt(self.rate)",
    "note": "a thing that leaves nothing out"
  },
  ... the pack's six other things
]
```

## Why not sorted field names

A canonical JSON scheme with no schema has to sort an object's field names, because a JSON object is an
unordered set of pairs and sorting is the only order two writers can agree on
([RFC 8785](https://www.rfc-editor.org/rfc/rfc8785.html), section 3.2.3). Here a def's fields come from a
record type both writers already hold, so the declared order is an order they agree on without sorting, and
it is the order a person reads a def in. Canonical XML takes the same line: children keep document order
and only genuinely unordered constructs - namespace and attribute nodes - are sorted
([Canonical XML 1.1](https://www.w3.org/TR/xml-c14n11/), sections 2.3 and 2.4).

For the same reason the form keeps its line ends and indentation, where RFC 8785 strips all whitespace
(section 3.2.1): stripping whitespace is how a scheme without a schema makes a form unique, and RFC 8785
itself notes that the single line it produces "may be less than ideal for debugging and logging"
(Appendix C). Uniqueness here comes from the rules above, so the files stay readable.

Numbers are the one place no scheme fits. RFC 8785 requires every number to be expressible as an IEEE 754
double and serialized the way ECMAScript would (sections 3.1 and 3.2.2.3); a `Fixed64` is neither, and a
whole number here runs to the full range of a `long`, past the +-9007199254740991 that RFC 8785 says
implementations should stay within (Appendix B). RFC 8785 (Appendix D) and Protocol Buffers' JSON mapping
both answer that by writing such values as quoted strings - ProtoJSON writes every `int64` as "a decimal
string" so that "no precision loss will occur"
([Protobuf JSON mapping](https://protobuf.dev/programming-guides/json/)). This form answers it the other
way: the numbers are written as bare JSON numbers in the engine's own decimal grammar, exactly as the
engine's reader parses them, and never through a double.
