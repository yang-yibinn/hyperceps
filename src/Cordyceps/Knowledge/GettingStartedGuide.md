# Grasshopper via Hyperceps

Visual dataflow graph for parametric 3D. Components on canvas connect via wires. Data flows left-to-right.

Before canvas work, call `gh_inspect(action='skill', topic='read')` once per conversation for
questions, or `topic='edit'` before changes. If you started with `read`, load `topic='batch,trees'`
before your first change. Use the running plugin's guide even if a local copy
exists. Without a topic, and at `gh://skill`, it is the whole guide.
For a connection check alone, call `gh_inspect(action='connection')` and skip the guide.

## Tools (8 total)

Use `action='help'` on the unified tools for parameters.

**Grasshopper:**
- `gh_batch` — **many edits in one call**: create, set values, insert into wires, wire, disconnect, delete, group. Use it for any change with two or more steps
- `gh_canvas` — **outline** (read the canvas in one short call), components, values, groups, bake, zoomable params, data modifiers (one change per call)
- `gh_wire` — connect, disconnect, list, clear, validate
- `gh_document` — save, clear, solver, **sweep** (try a slider at several values in one call), snapshots, capture
- `gh_script` — **check** (run a short script on outputs without placing anything), get/set script code, configure params
- `gh_inspect` — status, outputs, settings, trace, disconnected, tree (branch paths and counts), skill (the working guide)

**Rhino:**
- `rhino_scene` — objects, layers, selection, visibility
- `rhino_render` — display, camera, materials, environments, render

## Workflow

Build a block and check its watched outputs in one call. For example, a block that creates
a parameter named OUTPUT NAME can return its item count in the same response.

```
gh_canvas(action='outline')                    # read what is there: groups, what flows between them, sliders, errors
gh_canvas(action='outline', group='POINTS')     # how one group is wired inside (names to wire to)
gh_batch(components=[...], wires=[...], options={"watch": ["OUTPUT NAME"]})
gh_inspect(action='tree', id='OUTPUT NAME')    # only when branch paths matter
```

`gh_batch` checks everything first (nothing changes if anything is wrong, and every error comes back at
once), pauses the solver for you, and lays out objects you give no x/y. Entries name each other by
`ref`; refs keep working in later batches. A batch with errors changes nothing, so send the real batch; use `options={"dryRun": true}` only to try a few guessed names before writing a large block.
Use single-step tools for individual changes.

A solved batch with expected watch results and no unresolved issues needs no repeat outline.
Its runtime messages cover new objects and changed problems downstream. For whole-canvas problems,
use `gh_canvas(action='outline')`. Reserve `gh_inspect(action='status')` for per-component states
and narrow it with `category=` when possible.

## Reading the canvas

`gh_canvas(action='outline')` shows groups, item counts, controls and problems. Use a unique
nickname or short ID to refer to an object in any tool.

To check how an Expression or Point On Curve works, read the stored setting directly.
`gh_inspect(action='settings', id='["LOWER","UPPER","9ac1d04b"]')` returns each formula
as `expression` and each point's position as `parameter`. A single name or ID works too.
This reads the current settings without running the definition.

- `group='NAME'` (or a JSON list of names): one line per object, upstream first, each with what feeds
  it, its port settings and what it holds. Open a child group by name. For an unnamed group,
  copy its label into `group='(unnamed group 12ab34cd)'` or use `group='12ab34cd'`.
- Without groups, use `group='network 1'` for one network (`'network'` if there is just one).
  For all objects, including loose panels, use `group='ungrouped'` alone. Combining them repeats
  the network. Each call shows up to 250 lines. On grouped canvases, `ungrouped` means outside groups.
- `id='NAME', depth=2`: what feeds one object and what it feeds, a few wires each way. For several
  objects send a JSON list, `id='["LOFT","9ac1d04b"]'`: one view, each object listed once.
- Groups shown as `THALLUS` are Lichen Thalli: the author's description and properties explain the
  block. Hyperceps reads Thalli but never changes them.

## Values

- `gh_canvas(action='set', id='...', value='...')` — slider/panel/toggle
- `gh_canvas(action='config', id='...', min=..., max=...)` — slider range

## Checking across slider values

`gh_document(action='sweep', id='DIVISION COUNT', values='[5,7,9]', watch='["DIAGONALS", "checker.report"]')`
sets each value, solves, and returns one line per value: each watched output's item count (with how
many are empty, and a short preview of text and number outputs), the canvas's errors and warnings (naming new ones) and the
solve time. It then puts the control back. Value lists take item names and toggles true/false; leave
`values` out to try every value of a toggle, a value list or a small whole-number slider. Everything is
checked first, and the sweep is refused while the solver is off. Check `success`, any `stopped`
reason, the results and `restored`. A deferred solve is still pending. When all requested values
and the restore are complete and the results answer the question, skip a repeat outline.

## Scripts

**Checking geometry or results**: `gh_script(action='check', read='{"crvs": "ROOF CURVES"}', code='report = [c.GetLength() for c in crvs]')` runs a short script on outputs you name and returns its `report`. Nothing is placed on the canvas or in its undo history. `access` in `read` is `list` (default), `tree`, `item` or `ids`: `{"cells": {"from": "cells.0", "access": "tree"}}`. Only read: if the reply has a `warning`, the script changed something, so tell the user.

**Seeing what it does**: add `solve=true` to `gh_script(action='set')` or `action='configure'` to solve once and get the script's `results` (outputs' counts and first values) and `messages` (errors, warnings, remarks) in the same answer.

**Changing part of a script**: `gh_script(action='edit', id='...', edits='[{"old": "exact text", "new": "replacement"}]', solve=true)` replaces only those passages and writes the result as `set` does. Each `old` must occur exactly once; if any edit fails, nothing changes and the error names the closest line. Send only what changes: rewriting a long script to fix a few lines costs minutes per round.

**Updating script code**: `gh_script(action='set')` preserves connections for params whose names survive unchanged. If params are renamed or removed, the response includes `lostConnections` — an array directly usable with `gh_wire(action='connect')` to restore wiring.

**Configuring ports** — In `gh_script(action='configure')`, list every custom output to keep.
Omit the built-in `out` at index 0. Listing it adds a duplicate. Omit a side to leave it unchanged.
Pass `[]` to clear its custom ports. Matching names retain their wires. Check `lostConnections`
after renaming or removing ports.

## Groups

- `gh_canvas(action='group_create', name='...', ids='[...]', color='#FF6B6B')`
- `gh_canvas(action='group_list')` (`outline` shows the same groups with their colours, more briefly)

## Variable Parameters (ZUI)

- `gh_canvas(action='zoomable', id='...', operation='add', side='input')` — append a param (optional `index` for position)
- `gh_canvas(action='zoomable', id='...', operation='remove', side='input', index=2)` — remove a param
- `gh_canvas(action='zoomable', id='...', operation='set_count', side='input', count=4)` — set total param count

Operations: `add`, `remove`, `set_count`. Params: `side` ('input'/'output', default 'input'), `index`, `count`. Use `gh_canvas(action='info')` to list current params.

## Data Modifiers (Flatten / Graft / Simplify / Reverse)

The per-port right-click options, on any component parameter or free-floating param:

- `gh_canvas(action='modifier', id='...', side='input', param='B', mapping='graft')` — graft one input
- `gh_canvas(action='modifier', id='...', side='output', param='0', simplify=true)` — simplify an output
- `gh_canvas(action='modifier', id='...', side='input', param='B')` — READ the current state
- `gh_canvas(action='modifier', id='...', side='input', param='B', mapping='none', simplify=false, reverse=false)` — clear

`mapping`: `none` | `flatten` | `graft`. `simplify`/`reverse`: true/false. Partial update — whatever you
omit stays as it is, and passing none of the three reads instead of writing. `param` takes a name or a
0-based index and is unnecessary for a free-floating param. `gh_canvas(action='info')` reports
`modifiers` for every param, so state round-trips.

## Capture

- `gh_document(action='capture_canvas')` — GH canvas
- `gh_document(action='capture_viewport')` — Rhino 3D view

## Materials

- `rhino_render(action='material_library')` — list types
- `rhino_render(action='material_instantiate', type='Metal', name='Gold', color='#FFD700')`
- `rhino_render(action='material_apply', ids='[...]', material='...')`

## Object Types

| Role | Description |
|------|-------------|
| component | Processing node with I/O (usually what you want) |
| parameter | Data container (Params category) |
| input | Interactive control (Params/Input) |

**Ambiguous names**: "Circle" and "Line" match both a component and a parameter. Use `Category/Name` (`Curve/Line`), a GUID, or in gh_batch `"param": "Line"`.

**Naming**: never rename native components. Give a capitalised nickname to the parameters at a block's edges and to input panels and sliders (`OFFSET (m)`), and a descriptive name to script components.

## Layout

With gh_batch, leave out x/y: new blocks are placed left to right, right of what feeds them.
Otherwise: avoid backwards wires. Stack inputs vertically at x=50 (70px vertical gaps). Processing columns at x=300, 450, 600... (150px horizontal gaps).
Use `gh_canvas(action='validate')` for overlaps. See `gh://docs/canvas-layout`.

## Busy vs. dead

Every tool response carries a compact `status` block — `{document, ui, solving}` — telling you which
`.gh` file the call acted on and whether the host is healthy. If a call is slow or silent, call
`gh_inspect(action='connection')`: it reads cached state and never touches the document, so it answers
even when everything else is stuck. `ui: "blocked"` with `solving: true` means **wait**;
`modal_inferred: true` means a dialog is open in Rhino and **only a human can clear it**.

`gh_document(action='recompute')` refuses (with `solving: true`) while a solution is already
running, rather than queueing silently. See `gh://docs/common-errors`.

## Clusters

When the cluster editor is open, `gh_document(action='recompute')` and `gh_document(action='solver', enabled=true)` are safe to use — they preserve cluster input data. Grasshopper's native recompute (F5) is NOT safe inside the cluster editor — it will null out all cluster inputs.

## Resources

- `gh://skill` — the working guide (the `hyperceps` skill), from the plugin
- `gh://docs/data-trees` — essential for list/tree ops
- `gh://docs/common-errors` — error→fix reference
- `gh://docs/rendering` — bake→materials→viewport→capture
- `gh://component/{name}` — component I/O docs
- `gh://patterns/*` — linear-array, grid-array
