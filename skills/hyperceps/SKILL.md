---
name: hyperceps
description: Guide to reading and editing Grasshopper definitions with Hyperceps. For canvas work use the running plugin's built-in guide, available through gh_inspect(action='skill'). Skip it for a connection check alone.
---

# Working with Grasshopper through Hyperceps

This skill is for Hyperceps 1.1.5.
If you read this through `gh_inspect(action='skill')` or `gh://skill`, you're ready. If you opened
a standalone copy, call `gh_inspect(action='skill')` before canvas work, even at the same version.
Skip the guide for a connection check alone.

**Start here** applies to every task; the topics after it add detail. `topic='read'` is this core and
`outline`; `topic='edit'` adds `batch` and `trees`. If a topic you need is missing, load it without
the core: `gh_inspect(action='skill', topic='batch,trees')`.
- `outline`: reading the canvas in detail
- `batch`: before any change (conventions, writing a batch, results, examples)
- `trees`: data-tree mistakes and their fixes
- `sweep`: a slider, value list or toggle at several values
- `scripts`: checks in one call; script components

## Start here

Every call is a round trip. Choose when to batch without waiting to be asked.

| Situation | Use |
| --- | --- |
| Reading the canvas | `gh_canvas(action='outline')`, then `group='NAME'` for how a group is wired inside or `id='NAME'` for what is around an object; a JSON list reads several in one call. Without groups, `group='network 1'` for one network or `group='ungrouped'` alone for everything, including loose items |
| Whole-canvas problems | `outline` gives a summary and `problems`. Reserve `gh_inspect(action='status')` for detailed component states. Narrow with `category=` where possible |
| Expression formulas and Point On Curve positions | `gh_inspect(action='settings', id='["LOWER","9ac1d04b"]')` returns the stored `expression` or `parameter`, for one name or a JSON list of up to 50. Check `errors` alongside `settings` for partial results |
| Checking branch paths | `gh_inspect(action='tree', id='[...]')` - several outputs at once |
| Two or more changes of any kind (add + wire, several values, a whole block) | **one `gh_batch` call**, with `options={"watch": ["OUTPUT"]}` for the item counts |
| Exactly one change (one value, one wire, one move) | the single-step tool (`gh_canvas`, `gh_wire`) |
| Results at several slider (value list, toggle) values | one `gh_document(action='sweep', id='SLIDER', values='[...]', watch='[...]')` |
| Checking geometry or results | `gh_script(action='check')`: a short script on outputs you name, nothing placed on the canvas |
| Script code (C#, Python) | `gh_script`: `edit` with only the changed passages; `solve=true` for results and errors |

A `"nudge"` field in a result means several single-step edits in a row: switch to `gh_batch`.

If your app loads tools on demand (Claude Code does), load `gh_canvas`, `gh_batch`, `gh_inspect`
and `gh_script` in one step: each step costs a turn. Skip tools you won't use (the `rhino_*` tools are long).

**Read once.** Open just the groups you need; without groups, one network or `ungrouped`.
Combining them repeats the network.

**Stop when the result answers the question.** Skip a repeat outline after a solved batch with
expected `watch` values and no unresolved problems, or a completed sweep that
restored its control. Check unexpected or missing results. A batch
reports new or changed problems. Use `outline` for a whole-canvas check.

**Names.** A **ref** from a batch on the same document, a **unique nickname** (both case-sensitive),
or a **GUID** or **GUID prefix** of 8+ characters (the short ids `outline` shows) works as the `id` in
**every** Hyperceps tool; group actions also take a group's name. Default
nicknames are not unique ("Item", "Split"): use the GUID prefix unless an object has a capitalised
nickname. Refs last until Grasshopper restarts; then re-read with `outline`.

**Always:**
- **Saving is the user's**: save the definition only when the user asks (`gh_document(action='save')`).
- **Never rename native components.**
- **The solver**: if the user has turned it off, it stays off; never turn it on yourself without asking.
- **Busy Grasshopper**: a call waits up to 15 s, then says what is solving and does nothing. Check with
  `gh_inspect(action='connection')`, which answers at once, rather than sending other calls;
  `modal_inferred=true` means a dialog in Rhino that only the user can close. If a solve runs for
  minutes, `gh_document(action='rescue')` still saves a copy: tell the user where. The Claude app may
  give up on a call after about a minute: keep each solve well under that.
- **Lichen Thalli** (groups shown as `THALLUS`): read their `authorDescription` and `authorProperties`
  (`outline` with `group=`) before guessing a block's purpose. Hyperceps never
  changes a Thallus (members, name, colour, T output). Put new
  objects that belong in one in a group of their own and tell the user which to add (Thallus
  right-click menu, "Add selected objects to Thallus").

## Topic `outline`: reading the canvas

```
gh_canvas(action='outline')
→ summary:  "342 objects · 19 groups · 0 errors · 0 warnings"
→ controls: ["DIVISION COUNT = 8 (5..9) [INPUTS]", ...]
→ groups:   ["GRID LINES · #B8D8E8 · 11 objects · in ← BOUNDARY CURVE, DIVISION COUNT · out: GRID LINES (28) → UPPER CURVES, LOWER CURVES", ...]
gh_canvas(action='outline', group='CROSS LINES')
→ objects:  ["267acc87 Panel \"FIRST OFFSET\" = \"-99 | 0\" (2 lines)",
             "fd89dbf9 List Item · L ← LOWER CRVS [LOWER CURVES] · i ← dd74af1f.R (graft)", ...]
```

- Groups come in data-flow order. `in ←` names what feeds a group from outside; `out:` names what
  leaves it, with item counts and the groups it goes to.
- In a group's lines, `PORT ← SOURCE` is a wire, `PORT = value` is what an unwired input holds,
  `(graft)` is a port setting, and `[GROUP]` says where an outside source sits. A child group is one
  line; open it with its own name.
- For an unnamed group, copy the label into `group='(unnamed group 12ab34cd)'` or use the bare ID
  `group='12ab34cd'`. Both work in a list. Use the ID if a group name also matches.
- `remark: …` on an object's line is a remark its component added (a script's `AddRuntimeMessage`):
  information, not a problem, so it isn't counted in the summary or listed in `problems`.
- Without groups, the overview lists each separate network (largest first) with its inputs, named
  objects and ends. `group='network 2'` (or `'network'` when there is one; a JSON list for several)
  lists every object of that network in the group view's format, upstream first, up to 250 lines; any
  rest are named so you can open them with `id=`.
- `group='ungrouped'` lists objects outside groups, up to 250 lines per call. Without groups this
  includes every network. Use the overview's `unconnected` list for loose items. Real group names win.
- `id='NAME'` (and `depth=`, wires each way) shows what is around an object, or several.

## Topic `batch`: making changes

`gh_batch`'s schema lists its fields; this topic says how to use them.

1. **Plan one block**: one stage that makes something (typically 20-80 objects), with its inputs,
   components, port settings, the parameter that carries its result, and its group.
2. **Send it as one real `gh_batch`, not a dry run of it**, with `options={"watch": ["PAIRS"]}` on the
   outputs whose counts show it worked. A batch with an error changes nothing and lists every problem,
   as a dry run would, so a dry run of the whole block means writing it twice. Use
   `options={"dryRun": true}` only to try a few guessed type names or ports first - never add
   components one by one "to see what happens".
3. **Read the result** (below), then check the trees of the outputs whose branch paths matter:
   `gh_inspect(action='tree', id='["item.0", "PAIRS"]')`.
4. **Fix with a small follow-up batch** that reuses the refs.
5. **Sweep a slider only when the request is about results across its values**, or after changing
   logic it drives. A value you set, or a slider you just added, needs no sweep: `watch` shows it.
   Never set a slider by hand several times to test it, and never leave it changed.

### Conventions

1. **Give custom script components a descriptive name**; native components keep theirs.
2. **Capitalised nicknames on the parameters at a block's edges** (`LOWER CRVS`, `PAIRS`) **and on
   input panels and sliders**, with units or meaning in brackets: `OFFSET (m)`. They are the handles
   you and later agents find things by. Refs stay lowercase.
3. **Each new block in a group named in capitals after what it makes**, in the colour the file already
   uses for that kind of group; otherwise one colour per block.
4. **Data flows left to right**: leave out x/y; new objects go right of what feeds them.
5. **Port settings** (`inputModifiers` / `outputModifiers`) **instead of Graft Tree, Flatten Tree,
   Simplify Tree and Reverse List components.** Graft and flatten can't both be on one port: "flatten
   then graft" is flatten on the upstream output plus graft on this input.
6. **A list of values is one panel, one value per line** - not a comma list plus Text Split.

Don't convert existing Graft/Flatten components or Text Splits unless the user asks you to tidy up.

### Writing a batch

Entries always run in this order, whatever order you write them in:
**delete, disconnect, create, set, insert, wires, groups, then one solve.** So an object deleted in the
batch can't be used later in it; an object renamed by `set` is named by its new nickname (or its ref)
in `insert`, `wires` and `groups`; and `insert` needs a wire that exists before the batch.

- **Types** are never matched loosely: a near miss is an error with suggestions. "Line" and "Circle"
  are both a component and a parameter: write `"Curve/Line"` or `"param": "Line"`. A deprecated type is
  used only when it is the only match (with a warning). A name a plugin shares with a built-in (Offset
  Curve in Pufferfish) means the built-in one; the warning names the plugin's. If two plugins share a
  name, pick one with `Category/Name` or its GUID.
- **Ports** (`"obj.port"`) match exactly; case is ignored only when that is unambiguous. In a wire the
  first item is always an output and the second an input. A single-port object (parameter, panel,
  slider) can be named alone: `"SEPARATOR"` is `"SEPARATOR.0"`.
- **`set`**: `{"target": "item.i", "value": 2}`, `{"target": "COUNT", "slider": {"min": 1, "max": 20,
  "value": 8}}`, `{"target": "cull", "inputModifiers": {"L": "graft"}}`, `{"target": "merge",
  "inputs": 4}`, `{"target": "NEW OUTPUT", "nickname": "PAIRS"}`. A value on a wired input is ignored
  by Grasshopper (with a warning). Port settings replace that port's settings (`[]` clears). Reducing
  a port count is refused while the port is wired.
- **Wires**: a wire that already exists is skipped with a warning. `insert` (`{"ref": "cull", "on":
  ["POINTS.0", "POINT OUT.0"], "in": "L", "out": "L"}`) keeps the wire's place among the input's
  sources.
- **Groups**: to reuse a colour the file already has, pass the `#RRGGBB` that `outline` (or
  `group_list`) shows - the new group takes that group's transparency too.

### Reading the result

- `ok: false` with `changed: false`: nothing happened. Every error names its entry (`wires[3]: ...`) and
  usually the fix (`Did you mean 'P' (Cull Pattern)?`). Fix them all and resend the whole batch.
- `rolledBack: true`: applying failed and was undone; the canvas is as before.
- `solved: false` with a warning: the solver is off. The batch is applied; tell the user.
- `watch`: one line per watched output (up to 10; a component without a port watches each output):
  item count, `(N empty)` for empty (null) items, branches when more than one, up to three short
  values, `(not solved)` if it didn't solve.
- `runtime`: errors and warnings from new objects and from existing objects downstream whose messages
  changed.
- `created`: up to 40 refs (`createdMore` counts the rest). Keep using refs rather than ids.
- `hints`: e.g. a Graft Tree that could be a port setting. Act on them in the next batch.

### Worked examples

**Building a block**: index pairs for the lower curves, one result per index.

```json
gh_batch({
  "components": [
    {"ref": "idx",  "panel": "0\n0\n2\n2\n4\n4\n6\n6\n8\n8", "nickname": "LOWER CURVE INDEX"},
    {"ref": "item", "type": "List Item", "addOutputs": 1, "inputModifiers": {"i": "graft"}},
    {"ref": "out",  "param": "Curve", "nickname": "PAIRS"}
  ],
  "wires": [["LOWER CRVS", "item.L"], ["idx", "item.i"], ["item.0", "out"]],
  "groups": [{"name": "PAIRS", "members": ["idx", "item", "out"]}],
  "options": {"watch": ["PAIRS"]}
})
→ "watch": ["PAIRS 10 in 10 branches"]
```

No Text Split, no Graft Tree (graft is a setting on `item.i`), and one call builds and checks the
block: 10 items in 10 branches is one pair per index.

**Swapping a component** and keeping its wiring: read its wires with
`gh_canvas(action='outline', id='3f2a9c1e', depth=1)`, then one batch deletes it, creates the new one
and wires it the same way. The delete runs first, so the new wires can't clash with the old ones.

### Also worth knowing

- **Merge grows by itself**: once its last input is wired, Grasshopper adds a spare empty input. Ask for
  the count you need.
- **Undo**: one Ctrl+Z reverts a whole batch (which pauses the solver and solves once);
  `gh_document` undo/redo stay disabled.
- **Limits**: 1,000 entries per batch by default (`options.maxOperations`, up to 5,000) and 60 s
  (`options.timeoutSeconds`). Split big work into blocks anyway.

## Topic `trees`: data trees

Decide before wiring: should two lists pair item by item (same structure) or combine every A with every
B (graft one of them)? Then check with the tree action:

```
gh_inspect(action='tree', id='["part.0", "grafted", "PAIRS"]')
→ part.0:  branches 3, items 6, depth 2, perBranch 2,  paths ["{0;0}..{0;2}: 2 each"]
→ grafted: branches 6, items 6, perBranch 1,          paths ["{0;0}..{0;5}: 1 each"], notes ["one item per branch (grafted shape)"]
```

| Symptom in the result or tree | Likely cause | Fix |
| --- | --- | --- |
| Expected N×M results, got max(N, M) | both inputs flat on the same path (longest-list matching) | graft one input (`inputModifiers: {"B": "graft"}`) |
| `notes`: paths have different depths | inputs from sources with different histories | simplify on the input, or a Shift Paths component |
| `notes`: one item per branch, where a list operation expected lists | grafted too early | remove the graft (`set` with `inputModifiers: {"i": []}`) or move it downstream |
| Two inputs with `{0;0}..{0;n}` and `{0}` | one side grafted, the other not | graft the other side too, or flatten the grafted one if pairing is wanted |
| `emptyBranches` or `nulls` | culled items, or List Item past the end of a list | check indices (List Item `W` wrap), Cull patterns |
| `notes`: indices Simplify would remove | extra depth from upstream components | simplify the output (`outputModifiers: {"0": "simplify"}`) |
| `solved: false` on a tree | solver off or object not computed | tell the user; don't turn the solver on yourself |

**Fixing a path mismatch.** The tree action shows `{0}: 12` on a comparison's input A and `{0}: 1` on
B, so every curve is compared with one value (longest list). The user wants every curve compared with
every limit: graft B.

```json
gh_batch({"set": [{"target": "3f2a9c1e", "inputModifiers": {"B": "graft"}}]})
gh_inspect(action='tree', id='3f2a9c1e')
```

In older definitions the same fix often appears as `Maximum -> Graft Tree -> Larger Than.B`. When the
user asks to tidy that up: one batch deletes the Graft Tree, wires Maximum straight into
`Larger Than.B` and sets `{"B": "graft"}`.

## Topic `sweep`: trying control values

```
gh_document(action='sweep', id='DIVISION COUNT', values='[5,7,9]', watch='["DIAGONALS", "checker.report"]')
→ control:  "DIVISION COUNT (slider 5..9), was 8"
→ results:  ["5 → DIAGONALS 166 · checker.report 1 [\"lines 166, rule 166\"] · 0 errors, 0 warnings · 1.5 s", ...]
→ restored: "DIVISION COUNT = 8"
```

- `values`: slider numbers, value-list item names, or true/false. Leave it out for every value of a
  toggle, a value list, or a whole-number slider with at most 20 steps.
- `watch`: outputs as in `gh_inspect(action='tree')`; a component without a port watches all its
  outputs. Previews appear for text, number and true/false outputs of up to 3 items, so a temporary
  checker script that outputs one line of text can be swept too.
- A count with `(N empty)` includes N empty (null) items: they aren't real objects, so report the
  count without them (`GEOMETRY 248 (124 empty)` is 124 pieces of design geometry).
- `new:` marks errors introduced at that value. Check `success`, `stopped`, each result and `restored`.
  A deferred restore solve is still pending. Wait before checking the final state.
- It is refused while the solver is off; tell the user rather than turning it on.
- On a slow definition (a value, or the control's own value, solving in over 5 s; or a sweep running
  over 15 s; or a value failing), the control is set back and Grasshopper re-solves it after
  the answer (`restored` says so and for how long). A sweep or batch sent during that re-solve waits
  for it (up to 15 s) and then runs, so send the next one as usual. A sweep stops after about 45 s;
  sweep the rest in another call.

## Topic `scripts`: script components

### A check in one call

`check` runs a short script on outputs of the canvas and returns its `report`. Nothing is placed on the
canvas or in its undo history, so use it instead of a temporary script component.

```
gh_script(action='check',
          read='{"crvs": "ROOF CURVES", "cells": {"from": "cells.0", "access": "tree"}}',
          code='report = {"cells": cells.DataCount, "short": [i for i, c in enumerate(crvs) if c.GetLength() < 0.5]}')
# → "report": {"cells": 40, "short": [3]}, "read": {"crvs": "12", "cells": "40 in 8 branches"}
```

- `access`: `list` (default: every item in one list), `tree` (`cells.BranchCount`, `cells.Branch(i)`),
  `item` (the first one) or `ids` (the Rhino objects a parameter references).
- Python 3 unless the code starts with `// #! csharp`. Errors come with their `line`. For the Rhino model,
  `import Rhino` and use `Rhino.RhinoDoc.ActiveDoc`.
- **Only read.** The script gets copies of the data. If the reply has a `warning`, the script changed
  something: tell the user. Make changes with `gh_batch`.
- Ask everything in one check, and report counts and exceptions rather than every value.

### A checker on the canvas

Only to `sweep` or `watch` it, or when the user wants to keep it. Three calls. In `configure`, list all custom outputs to keep. Omit the built-in
`out` at index 0. Listing it creates a duplicate.

```
gh_batch(components=[{"ref": "checker", "type": "Python 3 Script"}])
gh_script(action='configure', id='checker',
          inputs='[{"name": "crvs", "type": "Curve", "access": "list"}]',
          outputs='[{"name": "report"}]',
          code='#! python 3\nreport = f"{len(crvs)} curves"')
gh_batch(wires=[["POINTS", "checker.crvs"]], options={"watch": ["checker.report"]})
```

Input types: `int`, `double`, `bool`, `string`, `Point3d`, `Curve`, `Line`, ...; `access` is `item`,
`list` or `tree`. Configure the inputs before wiring them: the ports exist only after `configure`.

- To change it, send only the change:
  `gh_script(action='edit', id='checker', edits='[{"old": "tol = 0.01", "new": "tol = 0.001"}]', solve=true)`.
  Each `old` must occur exactly once. Add a neighbouring line to make it unique. Edits apply in
  order. A failed match leaves the code unchanged. Correct it from the nearby lines in the error.
  Matching tolerates trailing spaces and tabs, but indentation matters. Use `set` for a new script
  or rewrite. Avoid reading back code you wrote.
- To add or remove an input or output, call `configure` with only `inputs` / `outputs` (no `code`),
  then `edit` the lines that use it. `configure` with `code` sends the whole script again. In C#,
  `configure` adds the port to `RunScript`'s parameters itself: edit only the body, or your `old`
  text won't match the rewritten line.
- A script you didn't write: read it once, with `gh_script(action='get')`. `info` returns the whole
  source too, so don't call both; for only its ports and wiring, use
  `gh_canvas(action='outline', id='SCRIPT', depth=1)`.
- Keep scripts short: one script per stage, wired together, rather than one script that does
  everything. Rewriting or re-reading a script of a thousand lines costs minutes per round.
- `solve=true` solves once and returns `results` (each output's count and first values, as
  `gh_inspect(action='outputs')` shows them) and `messages` (errors, warnings and remarks): one call per
  round, no separate `outputs` call. It doesn't solve while the solver is off or inside a cluster
  editor (`notSolved` says why).
- To check it across a slider, `sweep` the slider: a short text output (one line of counts) shows up in
  the sweep's preview at every value.
- New code runs at the next solve (`solve=true`, or any batch), on whatever is wired to the script
  then. To point a checker at other inputs, rewire it first (`gh_batch`), then send the new code; never
  send both at once.
- A running script can't be stopped, not even with Escape: only closing Rhino ends it. Keep a
  checker's work bounded: check the input size first (`if len(a) > 2000: report = "too many inputs"`)
  and don't compare every item with every other over thousands of items.
- Delete it when you are done.
