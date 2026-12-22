# Changelog

All notable changes to Hyperceps (and, below its own entries, to the original Cordyceps) are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

## Hyperceps [1.1.5] - 2026-12-21

### Added

- `gh_document(action='rescue')` saves a separate copy of the definition even while Grasshopper is stuck in
  a solve, and names the component it is stuck on. The copy goes beside the definition as
  `NAME RESCUE date time.gh`, or to `Documents\Hyperceps Rescue`; it never replaces a file, and it is read
  back to check that every object is in it. Other open definitions with unsaved changes are copied too. The
  Rhino model is not. It is written on Hyperceps's own thread, which McNeel doesn't support: in trials while a
  Python script and a Solid Union held Grasshopper, the copy matched a normal save value for value. A call that
  finds Grasshopper busy now mentions it.
- `gh_script(action='check')` runs a short Python 3 or C# script on outputs the agent names and returns
  its report, what it printed, or its error with the line. Nothing is placed on the canvas or in its undo
  history. In one long real session almost half of an agent's calls created, wrote, wired, read and
  deleted temporary checker components, and one came back on the canvas. `read` names the data as a list,
  a tree, one item or the ids of referenced Rhino objects; the script gets copies. A script runs with the
  user's rights, so the reply warns when objects changed or outputs were recalculated. It uses Rhino 8's
  own script engine (Rhino.Runtime.Code), which McNeel hasn't documented; if a Rhino update changes it, the
  check says so. gh_script gains one optional input, `read`. Host-free parts in `Core/ScriptCheck`.
- `gh_canvas(action='outline')` takes a JSON list in `id=` (up to 50 objects): one view around all of
  them, each object listed once, the ones asked for marked `*`, at most 150 lines. In one long real
  session an agent read 95 objects one call at a time, often several neighbours in a row.
- `gh_inspect(action='outputs')` takes a JSON list too, and returns `objects` with each one's outputs.
  For both, names that don't resolve are listed in `errors` beside the rest. A single `id` gives the
  same reply as before. The list reader is `Core/IdList`, shared with `settings`.

### Changed

- The guide, the connection note and gh_script's help send agents to `check` instead of a temporary
  checker component. A component is still the way to follow a value through a sweep.
- When Grasshopper is busy, `gh_batch` says "Nothing was changed" first. It came last, where a long file
  name could push it past the length at which errors are cut.
- The README and the package text speak to every AI app instead of Claude alone, now that Codex has been
  tested with Hyperceps, and explain how to connect Codex. The benchmark was run with Claude and says so.
- The Package Manager description says what is new in the version, right after its first sentence.

## Hyperceps [1.1.4] - 2026-12-21

### Added

- `gh_inspect(action='settings')` reads Expression formulas and Point On Curve parameters
  for one object or a list of up to 50. Two agents could not recover these settings from
  a 77-object definition. One tried five calls. The new action reads all three values in
  one request without editing or solving the definition.
- `gh_inspect(action='skill', topic=...)` returns only the parts of the guide a task needs.
  `topic='read'` is the core and the outline notes (6,986 characters), for questions;
  `topic='edit'` adds the batch and data-tree topics (15,973), for changes. `sweep` and
  `scripts` can be added (`topic='edit,scripts'`), and single topics load later without the
  core (`topic='batch,trees'`). An unknown name is refused with the names that work. Without
  `topic`, or with `topic='all'`, the answer is the whole guide, as before. gh_inspect gains
  one optional input, `topic`; host-free core in `Core/SkillTopics`, unit-tested.
- The plugin's log (`gh_inspect(action='log')`) records each reply's tool, action, guide topic,
  size and time, never its text: `Tool reply: gh_inspect skill (topic read): 6986 characters,
  3 ms`. Claude Desktop keeps no transcript to measure, and the log held only tool names, so
  whether a Desktop agent read the guide was unknown. `tests/reply_log.py` reads these lines for
  any client. `tests/run_stats.py` now reports guide reads for Claude Code sessions, and the new
  `tests/codex_stats.py` measures Codex sessions. `tests/test_stats.py` checks all three.

### Changed

- The built-in guide starts with a short core, "Start here", followed by five topics (`outline`,
  `batch`, `trees`, `sweep`, `scripts`), and repeats itself less. It is 20,920 characters as
  served instead of 26,935. In read-only benchmark runs on a 77-object definition, the whole
  guide reached Claude Code as about 12,000 tokens, and Codex showed its model only the first
  1,300-1,600 characters, which ended inside the tool table. The core and its topic index now
  come first. The batch topic leaves field lists to `gh_batch`'s own input schema. The core also
  says that `modal_inferred=true` means a dialog only the user can close. A unit test keeps 86 key
  rules in the part that needs them and each part within a size budget.
  `gh_inspect(action='skill')` and `gh://skill` still return the whole guide. In seven check runs
  across Claude Code, Claude Desktop and Codex, every answer and every block built was right. The cost
  of a conversation stayed about the same.
- The connection note, gh_inspect's description, the getting-started guide and both READMEs
  ask for `gh_inspect(action='skill', topic='read')` for questions and `topic='edit'` before
  changes instead of the whole guide. A connection check alone still skips the guide. A client
  holding an older description still gets the whole guide. The note is 3,879 characters with
  Windows line endings, within the tested 3,900.
- `gh_batch`'s description asks for the guide's editing topics before the first batch:
  `topic='edit'`, or `topic='batch,trees'` after `topic='read'`. An agent that starts with a question
  has read only the question topics, and the tool it edits with now says so. The getting-started guide
  says the same.
- The plugin asks every MCP client to read its built-in guide once before canvas work in a
  conversation. A connection check alone skips it. The standalone skill remains optional.
- The guide and help explain how to avoid overlapping outline views and duplicate script
  outputs. Benchmark runs repeated 88 objects in one response and needed an extra call to
  remove a second `out` port. Two other runs repeated checks after the results were already
  available. Use the batch or sweep results when sufficient, `outline` for canvas problems
  and `status` for detailed component states.
- `gh_document(action='recompute')` says when it released Data Dams: a `dataDams` line in the reply,
  only when the definition has them, plus a sentence in the tool's description, its help and the
  common-errors guide. It always did release them, as Grasshopper's own Recompute (F5) does. In a
  benchmark run an agent recomputed halfway through a change, which left wrong cells after the dams,
  and told the user it had released none.

### Fixed

- `gh_canvas(action='outline')` now accepts the displayed `(unnamed group ID)` label in
  `group=`, alone or in a list. Two benchmark runs each needed an extra call because the
  label was refused. Existing group names, name prefixes and bare IDs keep their priority.
- A port setting (graft, flatten, simplify, reverse) changed on an existing component takes effect in
  the next solve. The component used to solve again on the data its port already held, so `watch` and
  `tree` showed the old result until something upstream changed. Found in benchmark runs: three agents
  flattened a Merge, saw no change and worked around it. The same gap is closed in
  `gh_canvas(action='modifier')` and for a stored value cleared with `"value": null`. The live
  `modifiers` and `values` checks cover all three.

### Security

- The server listens only on IPv4 loopback. It checks the peer, Host and Origin on every route
  and sends no CORS permissions. The MCP URL, script controls and network drive support remain
  as in 1.1.3. Local requests still require no credentials. See [Security](SECURITY.md).
- The listener limits simultaneous requests and network waits. HTTP logs omit raw messages.
- Packaging generates a NuGet inventory and SHA-256 checksums.

## Hyperceps [1.1.3] - 2026-11-29

### Changed

- **The Package Manager icon is just the knot** - The package's icon is now the two interlaced loops on their own, without the orange badge or the dark edges: the bands are filled orange and cream across their full width, with a thin gap where one passes under the other, and a slightly deeper cream so the knot keeps its outline on a white list. The component's 24 px icon keeps the badge. Source: `packaging/icon/hyperceps-knot.svg`; `render.ps1` makes `hyperceps-64.png` from it.

## Hyperceps [1.1.2] - 2026-11-29

### Changed

- **The plugin info says the guide is built in** - Grasshopper's plugin info and the component's description still said "Use it with the Hyperceps skill", from before 1.1.0 built the guide into the plugin. Both now say that the guide for the agent is built in, so there is nothing else to install. The plugin info also lists partial script edits.

## Hyperceps [1.1.1] - 2026-11-25

### Changed

- **A new icon** - The component and the Package Manager show Hyperceps' own icon: two interlaced loops on an orange badge. The component's 24 px icon is drawn for that size (one dark band per loop), and the package now carries a 64 px icon instead of the component's 24 px one. The source is in `packaging/icon` (two SVG files; `render.ps1` makes the 24, 64 and 512 px PNGs).
- **The package description is plain text** - Food4Rhino shows a package's description as written, so its bold marks would appear as `**`. The description no longer uses them.
- **Skill: saving is the user's** - The skill told the agent to save a definition that had no file before building and after each block, so a stuck script wouldn't lose it. Saving is now left to the user: the skill and `gh_document`'s save help say to save only when the user asks. The save action itself is unchanged.

## Hyperceps [1.1.0] - 2026-11-14

### Added

- **The plugin carries its own skill: nothing to install** - `gh_inspect(action='skill')` returns the Hyperceps guide, the text of the `hyperceps` skill (SKILL.md without its front matter, as Claude's Skill tool gives it), and the resource `gh://skill` serves the same file. It is embedded in `Hyperceps.gha` from `skills/hyperceps/SKILL.md` at build time, so it always matches the plugin's version. An app without the installed skill (a Claude Code without the skill folder, or another app connected to Hyperceps) reads it in one call, as many as loading the skill takes. The call doesn't touch the document, so it answers while Grasshopper is busy. The installable skill stays, and is now optional. gh_inspect gains one action; host-free core in `Core/SkillText`, unit-tested (the embedded copy is the repository's file).
- **`gh_script` `solve=true`: a script's results in the same call** - On `set` and `configure`, `solve=true` solves once after the code is written and adds `results` (each output's count, branches and first 10 values, in the shape of `gh_inspect(action='outputs')`), `messages` (errors, warnings and remarks, compile errors included) and `solveMs`. A checking script then takes one call per round instead of `set` plus `outputs`; in a benchmark run that was 8 rounds. It doesn't solve inside a cluster editor or while the solver is off (`solved: false` and `notSolved` say why). Without `solve`, both actions answer exactly as before. gh_script gains one optional input, `solve`.
- **`gh_batch` `options.watch`: build a block and check it in one call** - `options={"watch": ["PAIRS", "checker.report"]}` names up to 10 outputs (an object, `obj.port`, or a ref created in the same batch); after the batch's single solve the result adds `watch`, one line per output with its item count, branch count, up to three short text, number or true/false values, and `(not solved)` when it didn't solve. The lines are the ones `gh_document(action='sweep')` gives. A watched name that doesn't resolve is an error like any other, so nothing changes. Checking a block's counts, or wiring a checker script and reading its report, no longer needs a second call (`gh_inspect(action='tree')` stays the check for branch paths). Without `watch`, the result is exactly as before. Sweep and gh_batch now read outputs through the same code (`Tools/Batch/WatchedOutputs`).
- **`gh_script(action='edit')`: change part of a script without sending all of it** - `edits='[{"old": "exact text", "new": "replacement"}]'` replaces passages of the script's current source, in order, and writes the result exactly as `set` does (rebuild, verification, `lostConnections`; `solve=true` adds results and messages), plus `edited`, `editedLines` and `sourceLength`. Each `old` must occur exactly once; if any edit fails, nothing changes and every problem is listed, with the closest line when the text wasn't found or the lines where it occurs several times. Windows and Unix line endings both match, and the script keeps its own. From a session where an agent rewrote a 40,000-70,000-character C# script in full about 25 times to change a few lines each round (about 1.2 million characters typed, most of the session's cost). The skill now says to edit rather than resend, never to read your own script back, and to keep scripts to one stage each. gh_script gains one optional input, `edits`; host-free core in `Core/ScriptEdits`, unit-tested.
- **`outline` opens a whole network, or the objects outside groups, in one call** - On a canvas without groups, `group='network 1'` (`'network'` when there is only one; numbered as the overview lists them, largest first) lists every object of that network in the group view's format: one line each, upstream first, with what feeds each input, port settings, stored values, problems and remarks. `group='ungrouped'` does the same for the objects outside any group on a canvas that has groups, with what crosses in and out. Up to 250 lines per call; any rest are named so they can be opened with `id=`. A real group with one of these names wins. The overview's hint names the new views. In a benchmark run on a definition of 164 objects in one network and no groups, an agent traced it through nine `id=` views in a row; `group='network'` lists all 164 in one call. `gh_canvas` gains no inputs: these are names `group=` accepts. Host-free core in `Core/Outline/CanvasOutline.Regions`, unit-tested.
- **`gh_document(action='save')` without a path saves to the definition's own file** - `path` is now optional: left out, the definition is saved to the file it was opened from or last saved to, so an agent saving after each block doesn't repeat a long path. A definition that was never saved still needs one, and the error says to ask the user where it should go.

### Changed

- **A connection note that fits** - Claude Code shows only the first 4,096 characters of a server's connection note. The 1.0.0 note was 7,473 and was cut in the middle of its tool list, so its status block, busy guidance and key points never reached Claude Code agents. The note is now 3,830 characters: name and version, then "GUIDE FIRST" (load the installed skill, otherwise call `gh_inspect(action='skill')`; if a loaded skill names another version, use the plugin's copy and tell the user once), the working method, naming, Lichen Thalli, a few lines each on script edits, a busy Grasshopper and clusters, and the resources. The tool list (each tool's description carries its actions) and the details already in the guide and `gh://docs/getting-started` were taken out. It no longer asks the agent to tell the user to install the skill. The note is in `Core/ServerNote`; a unit test keeps it under 3,900 characters.
- **A refused `gh_script` edit shows the lines it missed** - When an edit's `old` text isn't in the script, the error now shows, after the closest line, the lines around it as they now read (numbered, up to eight), so the edit can be corrected without reading the script again. When those lines are a C# `RunScript` parameter list, it adds that `configure` keeps that list in step with the ports, so only the body should be edited. In a benchmark run on a 918-line script, one such miss made the agent read all 47,000 characters again; with `get` and `info` (which also returns the whole source) it read the script three times in one round. The skill, `gh_script`'s help and the guides now also say to read a script once, with `get`, and to use `outline` for only its ports and wiring. `info`'s and `configure`'s results are unchanged.
- **Skill: add a port to a script without resending it** - In a benchmark run, each time a change needed a new input (a panel for a new limit), the agent sent the whole script again with the `configure` that added the input, 219 lines the second time, although the skill says to edit rather than resend. In another run, an `edit` written just after `configure` added an output missed, because `configure` had already added the port to the C# `RunScript` line. The skill now says: to add or remove a port, call `configure` with only `inputs` / `outputs` (no `code`), then `edit` the lines that use it; in C#, `configure` adds the port to `RunScript` itself, so edit only the body.
- **Skill: sweep a slider only when the request needs it** - The working loop said "if the block depends on a slider, sweep it", and in a benchmark run an agent swept the radius slider it had just added, which nobody asked for. It now says to sweep when the request is about results across a slider's values, or after changing logic an existing slider drives; a value you set, or a slider you just added, needs no sweep, since the batch's `watch` already shows the result at that value.
- **Skill: what to do about slow or stuck scripts** - From a real session where a checker script got new code before it was rewired, ran on thousands of objects instead of a handful, and held Grasshopper until Rhino was closed (losing the unsaved definition): rewire a script before sending code meant for other inputs, bound a checker's work, save an unsaved definition before building and after each block, and after a call times out check with `gh_inspect(action='connection')` instead of calls that wait for Grasshopper.
- **A busy Grasshopper answers instead of hanging** - Every call that needs Grasshopper now checks first. While Grasshopper is solving, not responding, or busy with another call, the call waits up to 15 s; if it is still busy, it stops before reaching Grasshopper and says what is solving and for how long (`Grasshopper has been solving 'X' for 3 min 20 s, so this call stopped before reaching it...`). Before, it waited until the AI app gave up after about a minute with only "The operation timed out": in a real session a runaway checker script held Grasshopper for 7 minutes and six calls in a row ended that way. `gh_batch` waits for a running solve at most 15 s (or `timeoutSeconds` if shorter) for the same reason, and changes nothing. A "solving" flag older than 10 s on a host that still answers counts as free, so a missed end-of-solve event can't refuse every call. The check is `Core/HostBusyGate`, unit-tested, at the one place calls enter Grasshopper.
- **`gh_batch`: a built-in component wins over plugin namesakes** - A type name shared by exactly one built-in Grasshopper component and only plugin components (Offset Curve in Grasshopper and Pufferfish) now uses the built-in one, with a warning naming the plugin's (`'Pufferfish/Offset Curve'`). Before, the batch was refused and the agent had to resend it with `Curve/Offset Curve`. Two built-ins (Line the component and Line the parameter), two plugins, or a type of unknown origin are still refused with the candidates listed.

### Fixed

- **A `gh_script` edit whose write fails no longer says what it edited** - When the write after an edit failed, the answer still carried `edited`, `editedLines` and `sourceLength` beside `success: false`, as if something had changed. They (and `notes`) are now added only when the write succeeded. Found by an independent review.
- **A sweep decides when to restore from more than its last value** - Whether a sweep puts the control back after its answer was decided from the last value's solve only, so fast values with a slow original value (ten values of 3 s, an original of 34 s) still restored inside the call and could outlast the AI app's limit. Now the restore happens after the answer when the slowest value or the original value took over 5 s (the original's time is read from Grasshopper's own per-component times of what the control feeds, before the sweep starts), when more than 15 s has been spent, or when a value failed (the error is the answer). Faster sweeps restore inside the call as before. Found by an independent review.
- **A refused `gh_script` edit points at the passage it meant; trailing spaces are ignored** - When an edit's first line is a common one (`{`, `else`) that occurs several times, the error now shows the occurrence whose following lines are closest to the rest of the text, not the first in the script; and a line shortened in the error says so (`… [shortened; 412 characters]`). If the exact text isn't found, spaces and tabs at the ends of lines (in the script or in the text) are now ignored, like line endings already were: the edit applies if the text then occurs exactly once, indentation still has to match, an exact match is always tried first, and the answer's new `notes` names the lines (`edits[2] matched ignoring trailing spaces on lines 41-42`). Trailing spaces inside a multi-line text literal on the replaced lines would be dropped; the note names the lines. Found by an independent review; the owner chose to accept such edits rather than refuse them.
- **No false "modal dialog" at the end of a long solve; a sweep waits for a running solve** - The status that says "a modal dialog is almost certainly open" means the UI thread hasn't answered for 5 s while nothing is solving. That is also true for a moment at the end of every solve longer than 5 s, between Grasshopper clearing "solving" and the next heartbeat landing (confirmed live: under 0.1 s, caught twice in three 8 s solves). `gh_batch`, waiting through a solve, refused the first time it read it; in a live check it told the agent a dialog was open and not to retry. Now `gh_batch`, sweep and recompute report a dialog only once the reading has held for 2 s (`Core/DialogCheck`, unit-tested); a real dialog is still reported, about 2 s later. And a sweep sent while something is solving now waits for the solve (up to 15 s, as `gh_batch` does) instead of being refused at once, so the sweep after one that stopped on a slow definition no longer meets its own restore solve. Found by an independent review.
- **Remarks are no longer counted as warnings, and they come back with a script's results** - Grasshopper numbers its message levels Blank 0, Warning 10, Error 20 and Remark 255, so a remark ranks above an error by number. `outline`'s "level of warning or higher" counted a component with only remarks as a warning and showed the remark's text as one (a benchmark definition read "1 warning" that was a remark); next to a real warning, remarks were hidden everywhere; and `gh_script` `solve=true` returned only errors and warnings, so an agent asked to add a remark couldn't see it. Now `outline`'s summary and `problems`, `gh_inspect(action='tree')`'s note and the sweep's new-problem check compare by meaning (`Core/MessageLevels`, unit-tested); `solve=true`'s `messages` include remarks (`{"level": "remark", ...}`); and `outline`'s object lines show a component's remarks (`remark: ... (+1 more)`). `gh_script info` and `gh_inspect status` are unchanged.
- **A sweep on a slow definition answers before it re-solves the restored value** - The sweep's 45-second limit didn't count the solve that puts the control back. On a definition whose solve took about 34 s, a sweep stopped after one value as it should, then spent another 34 s restoring the slider, and the call (67.5 s) outlasted the AI app's limit of about a minute, so the agent got no answer (the slider was put back). Now, after a solve over 5 s, the control is set back and Grasshopper re-solves it after the answer; `restored` says so and for how long (`MIN AREA = 0.05 (Grasshopper re-solves it after this answer, about 34 s)`), and a call in the meantime gets the usual "busy" answer. Faster definitions restore before answering, as before.
- **Sweep and `watch` counts say how many items are empty** - A line such as `GEOMETRY 248 in 186 branches` counted empty (null) items as items. In a benchmark task (counting design geometry at five slider values), both Cordyceps's and Hyperceps's agents reported 248 pieces where 124 were empty slots, and Hyperceps's agent read the 248 from its sweep. The line now reads `GEOMETRY 248 (124 empty) in 186 branches`; with no empty items it is unchanged. It applies to `gh_document(action='sweep')` and `gh_batch`'s `options.watch`, which share the code. The skill says to report counts without the empty items.
- **An error during a long solve no longer waits for the solve to end** - Errors are also written to Rhino's command line, and `RhinoApp.WriteLine` from a background thread waits for Rhino's UI thread. While Grasshopper was solving, a tool's error answer, the new "busy" answer included, was held until the solve ended (found by the live check: a busy answer ready at 15 s arrived at 25 s). Log lines from background threads are now posted to the command line instead, and busy refusals are logged quietly, without a stack trace.
- **Images save to long paths** - `gh_document` `capture_viewport`, `capture_canvas` and `capture_region` failed with "A generic error occurred in GDI+" when the path was longer than 260 characters, as an AI app's scratch folders easily are (twice in one session). Images are now written through a .NET file stream (`Core/ImageFiles`), which handles long paths.
- **`options.timeoutSeconds` says what it limits** - The error for a value over 110 now adds that it limits checking and applying only, and the solve isn't counted; an agent asked for 180 s to cover a slow solve.

## Hyperceps [1.0.0] - 2026-10-14

First public release: github.com/yang-yibinn/hyperceps (release v1.0.0) and Rhino's Package Manager (`hyperceps`).

### Added

- **Plugin and skill are one product (version 1.0.0)** - Hyperceps is the Grasshopper plugin plus the Claude skill `hyperceps`, released together under one version number. The connection note now opens with `Hyperceps <version>:` and a short SKILL block: load the `hyperceps` skill if it isn't loaded, tell the user once how to install it if it's missing, and say so if the skill names a different version. The skill states the version it is for, and a unit test fails if the skill and the plugin project disagree (`Core/SkillPairing`). The README opens with "two parts, install both". Prompted by a test where an agent with the skill installed never loaded it.

- **`gh_canvas(action='outline')`: the canvas in one short call** - One line per top-level group, in data-flow order, with its colour, size, errors, child groups, what flows in (`in ←`) and what flows out with item counts and where it goes (`out: GRID LINES (28) → UPPER CURVES`); plus the sliders, toggles and value lists with their values, and the errors and warnings. A canvas without groups is described by its separate networks (inputs, named objects, ends) and its unconnected objects. `group='NAME'` (or a JSON list) shows how a group is wired inside: one line per object, upstream first, each with what feeds each input, port settings and what an unwired input holds; a child group is one line. `id='NAME'` with `depth=N` shows what feeds one object and what it feeds. Every name shown (a unique nickname, otherwise the shortest GUID prefix) works as an id in every tool. Replaces the opening `list` / `group_list` / `gh_wire list` / `info` calls: in a benchmark on a 340-component definition, reading the canvas took 4 turns and about 13k tokens, mostly GUIDs. gh_canvas gains one optional input, `depth`; nothing else changes. Host-free core in `Core/Outline`, unit-tested.
- **`gh_document(action='sweep')`: a slider at several values in one call** - Moves one number slider, value list or toggle through a list of values (or every value of a small control), solving at each, and returns one line per value: each watched output's item count and branches, a short preview of text, number and true/false outputs (so a checker script can be swept), the canvas's errors and warnings with any new ones named, and the solve time. The control is always put back and solved again, even if a solve fails. Every value and name is checked first; at most 20 values and 10 outputs per call, and it stops after about 45 s with what it has. Refused while the solver is off. In a benchmark run the agent had tested a slider by hand twice, about 6 turns plus restoring the slider in a later batch. gh_document gains three optional inputs, `id`, `values` and `watch`; nothing else changes. Host-free core in `Core/Sweep`, unit-tested.
- **Lichen Thalli in the outline** - When the canvas has [Lichen](https://github.com/yang-yibinn/Lichen) Thalli, the outline marks them `THALLUS`, shows the author's description (`authorDescription`) and properties (`authorProperties`), nests inner Thalli under outer ones, notes a T output wired to Lichen, and hides the Thallus's internal output component. Thalli are recognised by Lichen's fixed component ids and read through the field names Lichen saves, so Hyperceps doesn't depend on Lichen and works the same without it (`Core/LichenThallus`).
- **`gh_batch`: many canvas edits in one call** - One JSON spec of components, values, inserts, wires, disconnections, deletions, groups and port settings. Every entry is checked first and all errors come back at once, naming the entry and a likely fix; nothing changes unless everything is valid. The batch is then applied as one Grasshopper undo step (a single Ctrl+Z reverts it), with the solver paused, and solved once. Component names resolve by one strict rule (exact name, `Category/Name`, `Category/Subcategory/Name` or GUID; never a loose match), ports by index or exact name, and objects by ref, unique nickname, GUID or GUID prefix. Refs stay valid in later batches on the same document. A failure while applying is rolled back by undoing the batch's own record, so the file keeps its name and undo history. Results are compact (no wire echo, capped lists). Contract: `docs/gh-batch-schema.md`.
- **`gh_inspect(action='tree')`: data trees at a glance** - Branch paths and item counts of any output, read live from the canvas. Paths are grouped into runs (`{0;0}..{0;9}: 1 each`), with totals, path depth, items per branch, empty branches and nulls, plus short notes on the usual tree mistakes (mixed path depths, a grafted shape, indices Simplify would remove). Objects are named the gh_batch way — ref, unique nickname, GUID or GUID prefix, optionally `obj.port` — and a JSON list checks several outputs in one call. gh_inspect's arguments are unchanged; `id` simply accepts more for this action.
- **Agent guidance so agents batch without being told** - The connection note now opens with a seven-line working method (read once, one gh_batch per block, port settings instead of tree components, one-value-per-line panels instead of Text Split, nicknames and refs, tree checks, dry runs) and the naming conventions. gh_batch's description carries the core rules; gh_canvas and gh_wire point to gh_batch for two or more changes. After three single-step edits in a row, the result carries a one-line `nudge` toward gh_batch (`Core/SingleStepNudge`). gh_batch hints when a new Text Split could be a one-value-per-line panel, and a reused `#RRGGBB` group colour takes the matching existing group's transparency. The embedded guides (getting started, best practices, data trees) and two prompt templates now teach the batch workflow and the conventions, replacing "do not rename components while building". The skill document `skills/hyperceps/SKILL.md` holds the full method, conventions, data-tree mistakes and four worked examples.
- **Functional test script** - `tests/test_hyperceps.py` covers the spec's functional checks through the official MCP Python client, refuses to run unless the open document is the scratch file, and walks the person through the one-Ctrl+Z check. The `outline` check covers groups, nesting, a group's wiring, the view around one object and a canvas without groups; the `thallus` check runs on a separate hand-made file with Lichen Thalli, never clears it, and confirms every tool refuses to change a Thallus. The clearing checks refuse to run on a file that holds Thalli.
- **Tools can publish their own input schema** - `[McpInputSchema]` points a tool at an embedded JSON Schema that `tools/list` publishes instead of the generated one, so gh_batch's nested arguments are described to AI apps. Existing tools are unchanged.

### Fixed

- **gh_batch replaces an input's value instead of adding to it** - Setting a value on an input that already held a default (Series Start = 0, Trim Tree Depth = 1) left both: Start became `[0, 1]`, Depth `[1, 1]`. Found in a benchmark run, where it cost the agent several rounds of debugging. The input is now cleared first; one Ctrl+Z still restores the original values.
- **A ref can be reused when its object is deleted in the same batch** - Deleting `tb_trim` and creating a new `tb_trim` in one batch was refused as "already names an object"; deletes run first, so the name is now free.
- **Every bridge component on a canvas is protected** - Cordyceps hid (and protected from delete/clear) only the first Cordyceps component it found. With Cordyceps and Hyperceps installed side by side, the second one on a canvas was exposed, so `gh_document(action='clear')` could delete it. All of them, and what is wired to them, are now infrastructure.

### Changed

- **Release packaging** - `scripts/package.ps1` builds the plugin, runs the unit tests, checks that plugin and skill share one version, and writes the release files to `artifacts/`: the Yak package `hyperceps-<version>-rh8_0-any.yak` (plugin, license, README, icon and the skill in `skill/hyperceps`), `Hyperceps.gha` and `hyperceps-skill.zip` (entries `hyperceps/...`, readable by Claude's skill upload). It never publishes.
- **README rewritten for Hyperceps, with a design note** - The README now leads with what Hyperceps is, the two-part install, what it adds to Cordyceps, the benchmark (two like-for-like pairs) and the credits; `docs/design.md` describes the design and its decisions; `docs/gh-batch-schema.md` is the contract as built. The CI artifact is `Hyperceps.gha`.
- **Lichen Thalli are read-only to Hyperceps** - gh_batch refuses to `extend` a Thallus or to delete or group its hidden T output; gh_canvas refuses `group_add`, `group_remove`, `group_rename`, `group_color` and `group_delete` on a Thallus, and `delete` / `group_create` on its hidden output. Each error tells the user how to make the change with Lichen in Grasshopper. Before this, an agent could change a Thallus's membership as if it were a plain group, skipping Lichen's nesting and output-layout rules. Objects inside a Thallus can still be edited and deleted as usual.
- **Agent guidance reads the canvas with `outline`** - The connection note, gh_canvas's description, the getting-started guide, the optimize prompt, the common-errors guide and the skill document now start with `gh_canvas(action='outline')` instead of `list` / `group_list`, and say how to treat Lichen Thalli. The skill also tells agents in apps that load tools on demand to load `gh_canvas`, `gh_batch` and `gh_inspect` in one step (test runs spent a whole turn loading tools). Checking for errors after a change now also uses `outline`'s summary and problems list rather than `gh_inspect(action='status')`, which lists every component (about 37,000 characters on the test definition, and agents called it as a final check). After a benchmark run, the guidance also says to send the real batch rather than a dry run of the same block (a batch with errors changes nothing anyway; two benchmark runs both wrote their largest block twice), and not to read back a checker script with `gh_script get` before editing it (one run did so 7 times).
- **Every tool takes gh_batch's names for an object** - Wherever gh_canvas, gh_wire, gh_script and gh_inspect take an object id (`id`, `ids`, `sourceId`, `targetId`, `componentId`, move entries, group members), they now also accept an 8+ character GUID prefix, a ref from a gh_batch on the same document, or a unique nickname, by gh_batch's rules (`Tools/Batch/ObjectNames`). Group actions also take a group's name. A full GUID behaves exactly as before; argument names and outputs are unchanged. In a benchmark run, short ids from gh_batch results were refused by gh_script, gh_canvas and gh_wire four times, each costing a failed call and a look-up.
- **Hyperceps, a separate plugin that installs alongside Cordyceps** - Built from Cordyceps by Brooks Talley at commit bfef0e1 (v1.5.0 plus the parameter-spec fix below), developed under the working name Cordyceps+. New assembly (`Hyperceps.gha`), plugin, assembly and component GUIDs; the canvas component is *Params → Util → Hyperceps* (nickname `HYP`, icon with a "+" badge); default port 26930; MCP server name `hyperceps`; the skill is `skills/hyperceps`. Files saved with the Cordyceps+ component open with the Hyperceps component (same ids), so remove `CordycepsPlus.gha` before installing `Hyperceps.gha`. Rhino command-line log lines are prefixed `Hyperceps` and captures go to a `Hyperceps` temp folder, so the two plugins' output never mixes. Tool names, inputs and outputs are unchanged.

## Cordyceps [Unreleased] (as of bfef0e1)

### Fixed

- **An out-of-range parameter index no longer wires the wrong port** - `gh_wire(action='connect'/'disconnect'/'validate')` folded its range check into the same condition as the numeric parse, so an index past the end of a component's port list was indistinguishable from a spec that was never a number: it fell through to the name matchers and could connect to a parameter whose name merely *contains* that digit (`Plane 2` for `targetParam='2'`). The wire landed on a port nobody asked for and the call reported success. Grasshopper auto-numbers duplicated nicknames on exactly the variable-parameter components this hits, so digit-bearing names are ordinary there. A numeric spec now means an index and nothing else — an index outside the list is refused, naming the valid range, and no wire is created. That holds however the number is written: a spec too large for an `Int32` is refused as out of range rather than searched for as a name, which is the same defect at the far end of the range. The same rule (`Core/ParamSpecLookup`) now serves `gh_canvas(action='modifier')`, which already behaved this way, so both tools read a parameter spec identically.
- **`gh_wire` parameter errors say what was wrong** - A failed lookup previously reported only `"Source output not found: X"`; every wire-tool call site now returns the resolver's reason — the valid range for a bad index, the available names for a bad name — prefixed `Source:`/`Target:` so a bulk `connect` result says which end failed. The structured `availableOutputs`/`availableInputs` fields on `connect` failures are unchanged. One consequence: `disconnect` with an empty `sourceParam`/`targetParam` is now an error naming the missing argument, where it previously matched the first port (an empty string is a substring of every name) and disconnected a wire the caller never named.

## [1.5.0] - 2026-08-29

### Added

- **`gh_inspect(action='connection')`** - Answers "are you alive?" without touching the Rhino UI thread, so it still replies while Grasshopper is mid-solve or otherwise wedged. Reports whether the solver is running and since when, whether the UI thread is responsive, and the server's own state. Previously a busy solver and a dead bridge were indistinguishable — both produced silence until the client timed out, and the natural reaction (retry, or issue another `recompute`) actively made things worse.
- **Every tool response now carries a compact `status` block** - Each result reports Rhino, Grasshopper and Cordyceps health plus the document the call acted on, so an agent can see a busy solver or a wedged UI thread without asking. Purely additive; when a tool already returns a top-level `status` field its own data is preserved and the host block moves to `host_status`.
- **`GET /health` reports host state** - The health endpoint gains a `host` object carrying the same Rhino/Grasshopper/Cordyceps state as the `connection` action, so a non-MCP caller (a monitor, a shell script) can poll liveness over plain HTTP. Note that `activeDocument` is now the last document seen by the UI-thread heartbeat rather than a live read — the endpoint no longer touches the Grasshopper document from its HTTP worker thread, which is what lets it answer while the host is busy. It is null only while nothing is known yet.
- **`gh_canvas(action='modifier')`** - Read or set per-parameter data modifiers (`mapping='none'|'flatten'|'graft'`, `simplify`, `reverse`) — the right-click options on component ports. Omitted fields are left unchanged, and supplying only `id`/`side`/`param` returns the current state. These are idiomatic Grasshopper and central to data-tree design; previously the only ways to get a Flatten or a Graft were to insert explicit `Flatten Tree`/`Graft Tree` components or to ask a human to right-click the port.
- **`gh_document(action='snapshot_delete')`** - Delete a named snapshot to free memory or make room under the snapshot cap. A missing name is an error, never silent success.

### Changed

- **`gh_script(action='get')` reports the program that actually runs** - `source` is unchanged (the stored text), but whenever the running program can be read the response now carries `sourceDiverged` — true or false — plus `runningSource` when they differ, and `runningSourceUnavailable` with a reason when it cannot be read at all. Divergence is often legitimate — Rhino rewrites the `RunScript` signature of SDK-mode C# scripts as it builds them — so it is reported as a fact, not an error. Previously a clean `get` round-trip was read as proof that a write had taken effect, which it never was.
- **MCP `initialize` reports the informational version** - `serverInfo.version` was the four-field assembly version, so every 1.5.0 pre-release reported an identical `1.5.0.0` and a tester could not tell which build they were running. It now reports the full version string including the pre-release tag and build stamp (e.g. `1.5.0-rc.2+build20260827180257`), falling back to the assembly version when there is none.
- **The manual-install download is now the GitHub Release asset** - The README link pointed at `releases/Cordyceps.gha` committed on `main`. It now resolves to `/releases/latest/download/Cordyceps.gha`, which always serves the current release (and never a pre-release). The built `.gha` is no longer tracked in git: it is a build output, and `releases/` is gitignored.
- **`release.sh publish` builds the plugin it ships** - Publishing previously copied whatever `.gha` was sitting in the working tree into both the Yak package and the GitHub Release without building it, so the published binary's provenance rested on the file being tracked and the tree being clean. It now compiles from the release commit, which also lets a fresh clone of `main` publish.
- **CI uploads the built plugin** - `build-test` attaches `Cordyceps.gha` to every run - pushes to `develop`/`main` and every pull request - so a build of any commit can be picked up without a .NET toolchain. Artifacts expire and need a GitHub login; releases remain the distribution channel.
- **`gh_canvas(action='info')` reports data modifiers** - Every parameter now carries a `modifiers` object (`mapping`, `simplify`, `reverse`). Modifier state was previously invisible to the API, so an agent could not detect that a port was grafted — it had to be inferred from downstream branch counts, and round-tripping a document silently lost the information.
- **`gh_document(action='recompute')` is rejected while a solution is running** - Instead of expiring objects inside the running solution, it now returns a structured `{success:false, solving:true, solving_since}` result naming how long the solve has been going. Stacking recomputes into an in-progress solve is what raised the modal breakpoint dialog described below.
- **`gh_inspect(action='status')` no longer hangs during a solve** - This action needs the UI thread, so it previously blocked for the entire duration of a long solve (one measured case: ~32 minutes of silence from a read-only probe). It now returns a busy/blocked result promptly. Use the new `connection` action for a probe that never needs the UI thread at all.
- **`gh_script(action='set'/'configure')` falls back when a component has no `SetSource`** - The write path now mirrors the probe cascade the read path already used, falling back to a writable `Code` property. When a visible code input parameter blocks the write, or no writable member exists, the error names the cause and what was probed instead of surfacing an opaque host exception.
- **Guidance no longer encourages renaming components** - All agent-facing guidance (server instructions, action help, embedded guides, prompt templates) now recommends annotating with labeled groups (plus panels/scribbles) instead of nicknaming components while building — renamed components are hard to find on the canvas and it is not the Grasshopper convention. The `rename` action and `nickname` parameter remain fully functional for explicit use.
- **One Ctrl-Z now reverts a whole MCP action** - Every mutating `rhino_scene`/`rhino_render` action and `gh_canvas(action='bake')` runs inside a single named undo record (`Cordyceps <action>`). Previously each internal step was its own undo entry, so undoing a bulk operation (e.g. `set_layer` on fifty objects) reverted one object at a time.
- **The snapshot store is bounded (max 20 snapshots, oldest evicted)** - Snapshots are full document serializations that previously accumulated unbounded for the life of the Rhino session. Saving a new name beyond the cap now evicts the oldest snapshot and reports it in the response's `evicted` field; re-using a name replaces that snapshot in place. `snapshot`/`snapshots` responses now include `maxSnapshots`, and listed snapshots carry `createdAtUtc`.
- **Server teardown no longer stalls the Rhino UI** - Stopping the MCP server (deleting the component, changing its port, or closing the document) while a request was in flight previously froze Rhino for ~2 seconds waiting on handlers that could not finish until the UI thread was released. The port is still freed immediately; the wait for in-flight requests now happens in the background.
- **README install instructions** - Documented installation via the Rhino Package Manager (run `PackageManager`, search "Cordyceps", install) as the recommended method, with manual `.gha` download kept as the secondary option. Clarified that file-unblocking (Windows) / quarantine-clearing (macOS) is only needed for manual installs, and added the macOS `xattr` quarantine-clear command.

### Fixed

- **`gh_script(action='set'/'configure')` now recompiles the component** - Writing source stores text; it does not rebuild the program. Rhino compiles a script into a `Code` and keeps running *that*, so a component whose source was replaced went on executing its previous program — with `set` reporting success and `get` round-tripping the new text, because `get` was reading the stored source rather than the running program. Both write paths now ask the component to drop its cached build and rebuild (through Rhino's own `IScriptObject` hooks, which never expire or schedule a solution, so cluster editing is unaffected), then read the running program back and report it. `rebuilt` says whether the rebuild ran; when it didn't, `rebuildSkipped` (the component has no rebuild hooks and recompiles on its own) and `rebuildFailed` (a hook threw — the component is probably still running the old program) keep those opposite facts apart. `verified` says whether the running program matches what was written, with `sourceDiverged`/`runningSource` when it doesn't and `verificationSkipped` carrying the reason when the program could not be read at all — an absent answer never reads as a match. Compile errors still surface on the component rather than in the response — check `gh_inspect(action='status')` after writing code. One consequence worth knowing: the compile now happens inside the `set` call rather than at the next solve, so the first script write of a session can take noticeably longer.
- **MCP calls can no longer freeze the canvas with a "object expired during a solution" dialog** - Every tool call refreshed the Cordyceps component by expiring it immediately. When that landed while a solution was running, Grasshopper raised its modal breakpoint dialog ("The 'Cordyceps (MCP)' object expired during a solution"), which stops the canvas solving and makes every subsequent MCP call time out until a human clicks Close — fatal for unattended sessions. The refresh is now deferred to after the current solution, so the condition cannot arise from an MCP-initiated call. A burst of calls also coalesces into a single recompute instead of one per call.
- **Closing a Grasshopper document now stops the MCP server** - Previously the server only shut down when the component was deleted from the canvas; closing the `.gh` file left an orphaned server holding the port, so reopening the same file failed permanently with "port is already in use by another Cordyceps component" until Rhino restarted. The component now releases the server and port on document close/unload and restarts cleanly on reopen (including tab-switching between documents).
- **`gh_script(action='configure')` no longer wipes parameters on malformed JSON** - A syntax error in the `inputs`/`outputs` JSON was previously read as an empty list, which cleared every custom parameter and destroyed all wires while reporting `success:true`. Malformed JSON now returns `Invalid inputs/outputs JSON: ...` before anything is touched. A failed `code` update in a params+code call is also now machine-detectable (`codeSet:false` + `sourceError`, overall `success:false`) instead of being buried in a message string.
- **`gh_canvas(action='preview'/'enable')` report per-id results** - Unresolvable ids (and components that don't support preview/enable) were silently skipped with `success:true`; both actions now return per-id results like `delete`, with overall success false when any id fails.
- **`rhino_scene(action='layer_delete')` handles the current layer safely** - Deleting the current layer previously deleted/moved its objects first and then always failed (with a misleading error), leaving the document half-mutated; the destination layer could even be a child of the layer being deleted. The current layer is now reassigned and a valid non-descendant destination chosen *before* any mutation, and failures are diagnosed accurately.
- **`rhino_render(action='material_create')` actually applies PBR parameters** - `roughness`, `metallic`, `emission`, and `opacity` were set on a detached converted copy and never reached the document — every agent-created PBR material silently rendered as plain diffuse. They are now applied to the material that is added to the document; anything that can't be applied is reported in `notApplied` instead of silently dropped.
- **`rhino_scene(action='place_image', replace=true)` no longer destroys the old image on a failed add** - The previous picture was deleted before the new one was placed, so a failed placement (bad/corrupt image) lost the existing state; the new frame is now added first and old frames removed only on success. Attribute failures surface as a `warning` instead of being claimed.
- **Coordinates and slider values parse correctly on all locales** - Camera/light coordinate strings (`"10.5,0,3.2"`) and `gh_canvas(action='set')` slider values were parsed with the OS culture, corrupting values on comma-decimal locales (e.g. `10.5` → `105` on a German system). All numeric parsing is now culture-invariant.
- **Wrong-target operations now fail loudly instead of confirming** - `gh_wire(action='disconnect')` verified nothing and confirmed disconnecting wires that never existed (it now errors and lists the actual sources); `gh_canvas` group actions silently forked a new group on a typo'd `groupId`, swallowed malformed `ids` JSON, and let infrastructure-protection be bypassed via `group_rename`/`group_color`/`group_remove`/`group_add`; `gh_document(action='revert')` reported success with no canvas; `rhino_render(action='render', wait>0)` burned the full timeout then reported success on a non-Raytraced viewport; `rhino_render(action='sun')` ignored latitude/longitude/dateTime forever once manual azimuth/altitude had been used; garbage boolean strings silently mapped to true/false in `enable`/`preview`/`solver`; and `rhino_render` light actions accepted invalid input (bad location/target/color strings were silently skipped, `spotAngle` outside 0–90° passed through unchecked, and error messages named parameters that don't exist). All of these now return structured, actionable errors that validate before mutating.
- **Bulk operations report what they didn't do** - `rhino_scene` delete/hide/show/set_layer/set_name/set_color/select and `rhino_render` light_set/light_delete now return `notFound`/`notSelectable`/`failed` arrays and fail when nothing was affected, instead of `success:true` with a zero count. Bare `select` with no filter no longer silently selects the entire document (pass `type='all'` explicitly). Every `success:false` response now carries an `error` message (several view/material/env actions previously returned bare failures).
- **Nested layers work by full path** - Layer resolution now matches `Parent::Child` full paths, errors on ambiguous short names (listing candidates), and `set_layer`/`place_image` create nested hierarchies instead of failing on `::` in a layer name. `place_image` requires an absolute path (relative paths validated against the process CWD and broke later as linked textures).
- **MCP protocol robustness** - JSON-RPC response ids are echoed losslessly (large/fractional/string ids no longer destroy the response after the tool already executed, which caused clients to retry and double-apply mutations); argument binding/conversion failures return the standard `{success:false}` tool result instead of a raw `-32603` protocol error; whole-valued doubles like `300.0` are accepted for integer parameters; chunked request bodies are rejected instead of bypassing the size cap; `Accept: */*` is accepted; unfilled prompt-template placeholders render as an explicit `[argname]` marker instead of a bare word; ERROR-level log entries always reach the Rhino command line.
- **Deep data-flow hygiene** - `gh_document(action='clear')` inside a cluster editor no longer deletes the cluster's input/output hooks; bulk delete/enable/connect expire every affected component (not just the last), so cluster recomputes see all changes; `gh_inspect(action='trace')` no longer exposes Cordyceps infrastructure components and no longer NREs on phantom params; canvas/viewport capture no longer leaks bitmaps on save failure; component-registry caches no longer race or permanently cache a failed scan.

### Documentation

- **The silently-never-invoked `RunScript` trap is documented** - A script whose code only *defines* `RunScript` — with no top-level statements — compiles, syncs its output ports from the signature, and is then never called: outputs stay null with no error, warning or runtime message anywhere. On C# this is invisible to the divergence machinery (`verified:true` is correct — stored and running text are identical), so it is now called out in the common-errors guide and the script-setup prompt. Reported in #33, where it cost a reporter a full false-positive regression report.

- **Agent-facing docs corrected to match the real tool contract** - A documentation audit fixed several places where embedded guides, tool help metadata, and server instructions had drifted from the actual code:
  - Getting-started guide: bulk-wire example now uses the real connection keys (`sourceId`/`sourceParam`/`targetId`/`targetParam` instead of the nonexistent `source`/`target`), the zoomable examples use real operations (`add`/`remove`/`set_count` with `side`/`index`/`count` — the documented `operation='list'` and `param=` never existed), and the `gh_wire` summary now lists the `clear` action.
  - Canvas-layout guide: the "Using Bounds" section now documents the real response shape (`bounds{x,y,width,height}` + `pivot{x,y}` from `action='bounds'`; list/find/info return pivot only) instead of nonexistent `right`/`bottom` fields.
  - Spacing guidance unified at **150px horizontal / 70px vertical** across all surfaces (canvas-layout and getting-started guides previously said 60-80px horizontal, contradicting the server instructions and tool help).
  - `gh_canvas(action='list')` help metadata now names the real `typeFilter` parameter (was `type`, which the tool does not accept).
  - `gh_document` undo/redo are now advertised as disabled (they are permanently-stubbed with a "use snapshots" error) in the tool help, server instructions, and README.
  - Prompt templates: `setup_script_component` no longer renders literal `{{...}}` malformed JSON (the renderer never unescaped doubled braces); `plan_definition`'s pattern step now reads the `gh://patterns/*` resources instead of misusing `gh_canvas(action='search')`; `debug_data_mismatch` names the real `gh_inspect(action='outputs')` fields (`branches`/`count`).
  - Component-not-found text now suggests `gh_canvas(action='search', query='...')` instead of the nonexistent `search_components` tool; rendering guide action lists now include `rhino_scene` `script` and `rhino_render` `env_delete`.
  - README: build command shows the required `-c Release` (Debug builds are blocked, and the csproj error message no longer claims `dotnet build` defaults to Release), the optional component input is correctly named **HttpPort**, and the tool count is stated accurately ("over 100 actions").

## [1.4.12] - 2026-06-24

### Fixed

- **`gh_canvas(action='add')` now applies slider min/max/value/decimals** - Adding a Number Slider with `gh_canvas(action='add', type='slider', min=0, max=100, value=50, decimals=2)` previously ignored all four configuration params — the slider always landed at the default 0–1 range and 0.5 value, forcing a second `action='config'` call. The `add` dispatcher dropped the params before they reached the component. They are now applied on add (range first, then value, so the value isn't clamped to the old range), giving `add` parity with `config`; both share one `Core.SliderConfig` policy. Non-slider components ignore these params. (GHC-7X4B)
- **`gh_script(action='configure')` now preserves wires instead of destroying them** - `configure` previously unregistered *every* input and output parameter and re-registered them from scratch, so it silently dropped **all** wires on the component — even on parameters whose name didn't change — and returned no record of what was lost. It now reshapes parameters by name using the same LCS sync that `set` already used: parameters matching by name keep their connections, and wires on renamed/removed parameters are returned in a `lostConnections` array (with a `reconnectHint`), directly usable with `gh_wire(action='connect')` to restore them. `configure` is now also a **partial update** — omit a side (don't pass `inputs`/`outputs`) to leave it untouched, or pass `[]` to explicitly clear that side; previously, configuring only `inputs` would wipe all `outputs`. (GHS-3W9N)

## [1.4.11] - 2026-06-24

### Fixed

- **`gh_document(action='save')` can now overwrite an existing `.gh` file** - Saving over an already-existing `.gh` (binary) path previously failed every time with a bare `{"success": false, "error": "Failed to write file"}`, breaking incremental checkpoints, "save before mutating" safety nets, and any repeated save to the same path; only the first save (when the file did not yet exist) succeeded. The cause was a format-dependent overwrite flag — the `.gh` branch passed `overwrite=false` to GH_IO's `GH_Archive.WriteToFile`, while `.ghx` correctly passed `overwrite=true`. Both formats now save with `overwrite=true` (and `rememberPath=true`, matching Grasshopper's File→Save), so re-saving to the same path succeeds. Thanks to @anthonyesau for the detailed report (#14).
- **`gh_script(action='set'/'configure')` no longer silently leaves a Script component broken** - Setting a directive-less body on a bare unified **Script** component (which has no language until one is chosen) leaves it unable to compile — it fails at solve time with *"Can not determine input code language"* and emits no geometry. Previously `set`/`configure` returned `{"codeSet": true}` / a success message with no hint of the problem, so the natural retry (re-sending the same directive-less body) silently re-broke it. Both actions now return a `languageWarning` in that case, telling you to start your `code` with a directive (`#! python 3` / `// #! csharp`); doing so also recovers a component already in the broken state. The dedicated `C# Script` / `Python 3 Script` components are unaffected (they carry a concrete language and never need a directive). This narrows the remaining surface of the report by @anthonyesau (#15); the underlying language wipe is a Rhino-side behavior, but cordyceps no longer hides it.

## [1.4.10] - 2026-06-22

### Added

- **Place raster images** - New `rhino_scene(action='place_image')` action places an image file into the scene as a real Rhino PictureFrame object at a caller-specified origin (`x`/`y`/`z`), size (`width`/`height`, model units), and optional in-plane `rotation` (degrees, flat on world-XY). Auto-creates the target `layer`, sets the object `name`, and returns the new object id. Pass `replace=true` with a `name` to delete prior same-named objects on that layer first, making repeated parametric calls idempotent (returns a `replaced` count). Optional `selfIllumination` (default true), `embedBitmap`, and `asMesh` flags control appearance and storage.
- **PBR texture maps** - New `rhino_render(action='material_texture')` action to assign image-based texture maps to PBR material slots (base-color, roughness, metallic, bump, opacity, emission, displacement, ambient-occlusion, clearcoat, clearcoat-roughness). Supports UV tiling via `repeat` parameter and slot influence via `amount`. Omit `path` to remove a texture from a slot.
- **Material texture inspection** - `rhino_render(action='material_list')` now reports which PBR slots have textures assigned per material.

### Fixed

- **Server start failure now reports an actionable reason** - When the HTTP server can't bind its port (the port is held by another, non-Cordyceps application), the Cordyceps component previously showed a bare "NOT RUNNING" with no cause. It now surfaces the real reason on both the component's Status output and as a canvas error bubble — e.g. *"MCP server could not start on port 26929: … The port may be in use by another application — choose a different port (the HttpPort input) or close the process holding it."* (The existing "port owned by another Cordyceps component" message is unchanged.)
- **Clean server shutdown drains in-flight requests** - Stopping the server (removing the component, or changing its port) previously detached any request still being handled, and could null the shared document context out from under it — risking a crash in the worker thread. Shutdown now waits for outstanding request handlers to finish within a bounded budget before releasing shared state; a request that outlives the budget is detached safely and returns a structured *"server is shutting down"* result instead of faulting.
- **Concurrent commands are counted reliably** - The server's command counter and last-command label (shown on the Cordyceps component's Status output and in the `/health` response) were updated from concurrent HTTP worker threads without synchronization, so simultaneous requests could lose increments (an undercount) or read a stale last-command value. Counting now goes through a thread-safe helper (atomic increment + memory-barriered publish), so the count is exact and the last command is never torn. Snapshot storage (`gh_document` snapshot/revert/list) was likewise a plain dictionary written on the UI thread but listed off-thread; it is now a concurrent collection, so listing snapshots while one is being saved can no longer throw or read corrupt state. No change to any tool's behavior or output shape.
- **Server no longer hangs forever on a wedged operation** - Document access is serialized on Rhino's single UI thread; previously, if one operation never returned (e.g. an infinite-loop script component, or a modal dialog), the lock was held indefinitely and *every* subsequent MCP request blocked forever with no response, recoverable only by restarting Rhino. The lock acquire is now bounded: waiting requests fail fast with a structured `{"success": false, "error": "Document is busy…"}` result instead of hanging, so the server stays responsive. A re-entrancy guard also runs UI-thread-originated calls inline to avoid a self-deadlock. (RhinoCommon's `InvokeAndWait` cannot itself be cancelled, so a genuinely wedged operation still requires a Rhino restart to clear its holder — but it no longer takes the whole server down with it.)
- **MCP error contract honored at the server boundary** - Tool results carrying `{"success": false, ...}` are now reported to MCP clients with the transport `isError` flag set to `true` (previously hardcoded `false`, so failures looked like successes). Additionally, an exception thrown inside any tool method is now returned as a normal tool result (`isError: true`, body `{"success": false, "error": "<message>"}`) instead of escaping as a JSON-RPC `-32603` protocol error — making error reporting uniform across all seven tools. Genuine protocol errors (unknown tool, missing required parameter) still surface as JSON-RPC errors.
- **Script language preserved on `gh_script(set/configure)`** - Setting a script body without the Rhino 8 language directive (`#! python 3`, `// #! csharp`) no longer strips the component's language. Previously this caused "Can not determine input code language" at solve time and the component emitted no geometry — which bit anyone following the plain-body examples in the docs. The component's existing directive is now preserved automatically; a directive included in the new code is respected as-is.
- **`gh_inspect(action='docs')` flags failed introspection** - When a component's proxy can't be instantiated, the response now sets `paramsUnavailable: true` with an explanatory `note` instead of returning `success: true` with silently-empty `inputs`/`outputs`. Callers can now distinguish "component has no parameters" from "introspection failed" (the failure is also logged, retrievable via `gh_inspect(action='log')`). The field is absent when introspection succeeds, so the success-path response is unchanged.

## [1.4.9] - 2026-03-26

### Fixed

- **Type marshaling** - MCP clients that send string-encoded numbers (e.g., `"300"` instead of `300`) no longer cause errors. `ConvertJsonValue` now performs cross-type coercion for all primitive types. Fixes #13.

### Changed

- **Accurate MCP schema types** - Numeric tool parameters (`lens`, `wait`, `timeout`, `azimuth`, `sunAltitude`, `intensity`, `latitude`, `longitude`, `groundAltitude`, `shadowIntensity`, `spotAngle`, `xMin`/`yMin`/`xMax`/`yMax`, `limit`, `padding`, `width`, `height`) are now declared with their proper numeric types instead of `string`. The MCP schema now reports `"type": "number"` or `"type": "integer"` for these parameters.
- **JSON Schema integer distinction** - `GetJsonType` now maps `int`/`long` to `"integer"` (was `"number"`) per JSON Schema specification.

## [1.4.8] - 2026-02-10

### Changed

- **Developer documentation** - Added mandatory documentation audit checklist to CLAUDE.md. Every code change must now verify that tool help metadata, server instructions, knowledge base guides, resource registry, prompt templates, and CHANGELOG are updated as needed. Also documented the full user-facing documentation system (Knowledge/, ResourceRegistry, PromptRegistry, server instructions) in the Architecture section.

## [1.4.7] - 2026-02-05

### Fixed

- **Cluster-safe solution expiration** - Replaced all `ExpireSolution(true)` and `NewSolution(true)` calls with `ExpireSolution(false)` across all tools. When the cluster editor is open, the active document is the cluster's internal document; triggering a solution on it causes the parent to recreate the cluster, orphaning the editor and severing all `GH_ClusterInputHook` connections. Using `ExpireSolution(false)` marks the component as needing recompute without triggering a destructive solution cycle. Affects: `gh_canvas` (set, config, enable, add, delete, constant, zoomable), `gh_wire` (connect, disconnect, clear), `gh_script` (set, configure).

- **Surgical script parameter sync** - `gh_script(action='set')` no longer calls `SetParametersFromScript()`, which rebuilds all parameters from scratch and destroys cluster input hooks. Instead, uses LCS-based (longest common subsequence) diffing to identify unchanged parameters and only adds/removes what actually changed via `IGH_VariableParameterComponent`. Parameters whose names haven't changed retain all their connections.

## [1.4.6] - 2026-02-05

### Fixed

- **Cluster document corruption** - Fixed critical bug where modifying components inside clusters (scripts, values, wires, etc.) would corrupt cluster inputs, turning them all to null. Two issues fixed: (1) Operations now use the component's owning document via `OnPingDocument()` rather than assuming the active canvas document. (2) Changed `NewSolution(false)` to `NewSolution(true)` for incremental recomputation - the `false` parameter clears ALL volatile data including cluster input proxies. Affects: `gh_script`, `gh_canvas` (set, config, enable, delete, zoomable), `gh_wire` (connect, disconnect, clear).

## [1.4.5] - 2026-02-05

### Changed

- **README reorganization** - Improved structure and aesthetics:
  - Added Features section highlighting key capabilities
  - Added brief MCP explanation with link to modelcontextprotocol.io
  - Separated Installation from Usage with cleaner flow
  - Added Scripting section with Python example (MCP as protocol, not just for AI)
  - Collapsible sections for client-specific configuration
  - Simplified tool tables
  - Consolidated footer with Changelog link
  - Removed verbose resource URI listings

- **Knowledge base optimization** - 49% token reduction (1648 → 835 lines):
  - Converted verbose prose to tables throughout
  - Removed redundant tool parameter listings (use `action='help'`)
  - Eliminated basic Grasshopper knowledge LLMs already have
  - Consolidated duplicate workflow instructions
  - Optimized for LLM consumption, not human reading

## [1.4.4] - 2026-01-31

### Added

- **Object display color** - New `rhino_scene(action='set_color', ids='[...]', color='#FF0000')` action to set per-object display colors
- **Bounding box calculation** - New `rhino_scene(action='bbox', ids='[...]')` action returns combined bounding box with min, max, center, and size
- **Standard view presets** - New `preset` parameter on `rhino_render(action='camera')` for quick standard views: top, bottom, front, back, left, right, perspective, iso_nw, iso_ne, iso_sw, iso_se
- **Named views** - Save and restore camera positions:
  - `rhino_render(action='view_save', name='MyView')` - save current view
  - `rhino_render(action='view_load', name='MyView')` - restore saved view
  - `rhino_render(action='view_list')` - list all named views
  - `rhino_render(action='view_delete', name='MyView')` - delete a named view
- **Scene lighting** - Full control over scene lights:
  - `rhino_render(action='light_add', type='point', location='10,10,20')` - create point, spot, or directional lights
  - `rhino_render(action='light_list')` - list all lights
  - `rhino_render(action='light_set', ids='[...]', intensity='2.0')` - modify light properties
  - `rhino_render(action='light_delete', ids='[...]')` - delete lights

### Changed

- **Partial class refactoring** - Large tool files split into partial classes for maintainability:
  - `GhCanvasTool` → Groups.cs, Values.cs, Zoomable.cs
  - `RhinoRenderTool` → Lights.cs, Materials.cs, Settings.cs, Views.cs
  - `RhinoSceneTool` → Layers.cs
  - `GhDocumentTool` → Capture.cs

### Fixed

- **Script component type hints** - `gh_script(action='configure')` now correctly applies type hints to component parameters. Previously all parameters remained as "Generic Data" regardless of the types specified. Supports common types: int, double, bool, string, Point3d, Vector3d, Curve, Mesh, Brep, and more. (Closes #7)
- **Null reference in group operations** - Fixed potential null reference when matching groups by name/nickname in `gh_canvas` group actions
- **Null document in render wait** - Fixed potential null reference in `rhino_render(action='render')` wait loop when no document is active
- **Null light geometry** - Fixed potential null reference when modifying lights via `rhino_render(action='light_set')`
- **Consistent layer response fields** - Standardized layer visibility/locked field names across all layer actions

## [1.4.2] - 2026-01-31

### Added

- **Zoomable parameter management** - New `gh_canvas(action='zoomable')` action for managing variable-count parameters (ZUI components like Merge, Addition, etc.). Supports adding, removing, and listing zoomable inputs/outputs.

### Fixed

- **Phantom objects in find/list actions** - Fixed bug where orphaned objects from undo history could appear in component queries. Added `IsActiveDocumentObject()` and `GetActiveObjects()` helpers to filter objects by verifying their document reference matches the current document.

## [1.4.1] - 2026-01-31

### Added

- **Common Errors Guide** (`gh://docs/common-errors`) - New resource with comprehensive error→solution reference

### Fixed

- **Deadlock prevention in RefreshComponent** - UI thread invocation now uses fire-and-forget pattern to avoid deadlock when UI thread is waiting on the component lock
- **Document mutex for concurrent requests** - Added SemaphoreSlim to GrasshopperContext to prevent race conditions when multiple HTTP requests try to modify the document simultaneously
- **Thread-safe DebugLevel property** - Added volatile modifier to prevent stale reads across HTTP worker and UI threads

### Changed

- **Prompt tool names updated** - All prompts now use unified tool names (gh_canvas, gh_wire, etc.) instead of deprecated individual tool names
- **Server instructions clarified** - Added "VERIFY PERIODICALLY" guidance to help LLMs catch collateral errors in components they didn't directly modify
- **Documentation cross-references** - Added links to common-errors guide from GettingStartedGuide and BestPracticesGuide
- **Fixed tool count** - GettingStartedGuide now correctly says "7 tools" instead of "8 tools"

## [1.4.0] - 2026-01-30

### Added

**DebugLevel Input Parameter**
- CordycepsComponent now includes a DebugLevel input (Info, Warn, Error, Debug)
- Each HTTP request logs level, method, and endpoint
- Debug mode provides detailed timing and parameter information

### Changed

- **Consolidated to 7 unified tools** with action-based dispatch:
  - `gh_canvas` - Component operations (add, delete, move, find, search, list, info, bounds, validate, constant, bake, zoom, view, get, set, config, preview, enable, group_*)
  - `gh_wire` - Connection operations (connect, disconnect, validate)
  - `gh_document` - Document operations (info, save, clear, solver, recompute, undo, redo, snapshot, revert, snapshots, capture_*)
  - `gh_script` - Script component operations (get, set, configure, info)
  - `gh_inspect` - Inspection operations (status, outputs, warnings, trace, debug, log)
  - `rhino_scene` - Scene operations (objects, select, deselect, set_layer, set_name, layers, layer_*, hide, show, delete, script)
  - `rhino_render` - Render operations (display, camera, zoom, modes, render, settings, ground, sun, skylight, material_*, env_*)

### Deprecated

- Individual tools (gh_add, gh_connect, gh_info, etc.) replaced by unified action-based tools

## [1.3.0] - 2026-01-29

### Added

- Rhino scene and render tools for object management and viewport control

## [1.2.0] - 2026-01-28

### Added

- Script component support (C# and Python)
- Capture tools for canvas and viewport screenshots

## [1.1.0] - 2026-01-27

### Added

- Group management tools
- Undo/redo support with snapshots

## [1.0.0] - 2026-01-26

### Added

- Initial release
- Core Grasshopper component operations
- MCP server implementation
