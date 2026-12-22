# Common Errors

## Component Errors

| Error | Cause | Fix |
|-------|-------|-----|
| "settings supports only Expression and Point On Curve" | Another object was requested | Use `gh_canvas(action='get')` for sliders, toggles, panels and value lists. Check `settings` for other results that succeeded in the same call. |
| "Cannot read the ... setting" | The component has no readable value of the expected type | Check that setting in Grasshopper. Avoid guessing the formula or position from the wiring. |
| "Component not found" | ID doesn't exist | `gh_canvas(action='outline')` (or `group='NAME'` for one group's objects and ids), `gh_canvas(action='list')` (optionally with `typeFilter`/`group`), or `gh_canvas(action='find', nickname='...')` — find matches default nicknames like 'Circle'; no need to rename components |
| "'NAME' is a Lichen Thallus. Hyperceps doesn't change Thallus membership" / "doesn't rename, recolour or delete Thalli" / "is the hidden T output of a Lichen Thallus" | The group is a Lichen Thallus (outline shows it as THALLUS), or the object is a Thallus's hidden output | Leave it as it is: Thalli are managed in Grasshopper with Lichen. Tell the user what to add or remove (they select the objects and use the Thallus's right-click menu), or put new objects in a separate group |
| "N is outside X's range" / "has no item" / "isn't true or false" (sweep) | A value the control can't take | The error lists every bad value at once and nothing changed; use values in the slider's range, the value list's item names, or true/false |
| "the solver is off, so sweep can't compute each value" | The user turned the solver off | Leave it off; ask the user before turning it on with `gh_document(action='solver', enabled=true)` |
| "X is a Panel; sweep moves a number slider, a value list or a toggle" (sweep) | `id` named something that isn't a control | Name the slider, value list or toggle. To try several panel values, use `gh_batch` `set` once per value instead |
| "no group named 'X'" / "'X' matches N groups" (outline) | The group name is misspelt, ambiguous or out of date | Use the full name or the group's ID. For an unnamed group, you can also copy the full `(unnamed group ID)` label from the current outline. Use `network N` only on a canvas without groups (largest first, or `network` for a single network). Elsewhere use `group='ungrouped'`. |
| "Unknown component type" | Name doesn't match | `gh_canvas(action='search', query='...')` or use GUID |
| "Ambiguous component name" / "'X' is ambiguous" | Multiple matches | Use `Category/Name` format or GUID. In gh_batch, a name shared by one built-in component and only plugin ones (Offset Curve in Grasshopper and Pufferfish) uses the built-in one, with a warning naming the plugin's (`'Pufferfish/Offset Curve'`) |

## Connection Errors

| Error | Cause | Fix |
|-------|-------|-----|
| "Source/Target: Parameter 'X' not found" | Bad param name | The error lists the available names; `gh_canvas(action='info', id='...')` to see params |
| "Source/Target: Parameter index N is out of range" | The port does not exist — commonly a variable-parameter component whose input count has not been raised yet | The error names the valid range. Add the port first (`gh_canvas(action='zoomable', id='...', side='input', operation='add')`), then wire. An index is never rescued as a name match, so re-sending the same number will not connect. (A free-floating param object has no ports of its own — it is the target and the spec is ignored) |
| "Type mismatch" | Incompatible types | `gh_wire(action='validate', ...)` first; add conversion component |

## Data Tree Errors

| Symptom | Cause | Fix |
|---------|-------|-----|
| N×M expected, got max(N,M) | Both inputs flat | Graft one input: `gh_canvas(action='modifier', id='...', param='B', mapping='graft')` |
| Unexpected combinations | Mismatched structures | Align with Graft/Flatten; read current state with `gh_canvas(action='info')` → `modifiers` |
| Wrong item count | Access mode mismatch | Check Item vs List mode |

See `gh://docs/data-trees` for details.

## Is It Busy, Or Is It Dead?

Every tool response carries a compact `status` block:

```json
"status": {"document": "wall-study.gh", "ui": "responsive", "solving": false}
```

When something is off it also carries `solving_since`, `modal_inferred`, `solving_document`, and a
`hint`. `document` is the `.gh` file the call acted on — tools follow whichever canvas tab the human
focused, so check it if results look like they belong to another file. `solving_document` appears
only when a *different* open definition is the one holding the solver: all open definitions share
the single Rhino UI thread, so a heavy solve in a file you are not touching still blocks you.

A call that finds Grasshopper solving, not responding, or busy with another call waits up to 15
seconds; if it is still busy, the call stops before reaching Grasshopper and says what is solving
and for how long ("Grasshopper has been solving 'X' for 3 min 20 s, so this call stopped before
reaching it"). Nothing was done, so the call can simply be sent again later.

If a call is slow, times out, or returns nothing at all, call `gh_inspect(action='connection')`.
It answers from cached state and never touches the Grasshopper document, so it replies even when
every other call is stuck. The AI app itself may give up on a call after about a minute ("The
operation timed out") while Grasshopper keeps working, for example a `gh_batch` whose own solve is
that slow.

A script that never finishes (a loop over every pair of thousands of items) can't be stopped from
here, and Escape doesn't stop it either: only closing Rhino ends it. First save a copy with
`gh_document(action='rescue')`, which works while Grasshopper is stuck and names the component it is
stuck on. Then tell the user where the copy is, that the Rhino model isn't in it, and to turn the solver
off (Solution menu, Disable Solver) before opening it.

| What you see | What it means | What to do |
|---|---|---|
| `ui: "responsive"` | The host is fine | Treat any error as a real tool error, not a host problem |
| `ui: "blocked"`, `solving: true` | Grasshopper is mid-solve and holding the UI thread | **Wait.** Heavy solves take minutes. Re-probe with `connection`; do not retry in a tight loop |
| `modal_inferred: true` | The UI thread is stuck with nothing solving — a modal dialog is open in Rhino. (For a moment at the end of a long solve the same reading appears and clears; `gh_batch`, sweep and recompute only report a dialog once it has held for 2 s) | **Only a human can clear it.** Stop retrying and tell the user to check Rhino for a dialog |
| `ui: "unknown"` | No heartbeat recorded yet (the component was just placed) | Retry in a second |

`gh_document(action='recompute')` refuses while a solution is running — or while a modal dialog holds the UI thread — rather than queueing or
blocking, and returns `success: false` with `solving: true` and `solving_since`. That is not a
failure to fix — it means "already working, come back". `gh_inspect(action='status')` answers the
same way instead of hanging when the UI thread is not responding.

`gh_document(action='recompute')` also releases every Data Dam, as Grasshopper's own Recompute (F5)
does: everything after them takes the current data, even when a change is only half done. Its reply says
so in `dataDams`. A `gh_batch` solves by itself, so don't recompute after one, and never tell the user the
dams are still closed after a recompute.

The `GET /health` endpoint carries the same three-layer picture under `host`, for a caller outside
the MCP protocol.

## Solver Errors

| Error | Cause | Fix |
|-------|-------|-----|
| Not responding / loop | Cyclic dependency | `gh_document(action='solver', enabled=false)`, fix cycle |
| "Solver is disabled" | Not re-enabled | `gh_document(action='solver', enabled=true)` |

## Cluster Editor Errors

| Error | Cause | Fix |
|-------|-------|-----|
| All cluster inputs null after recompute | Native F5/recompute destroys input hooks | Use `gh_document(action='recompute')` instead — it is cluster-safe |
| Cluster inputs lost after re-enabling solver | `NewSolution(true)` expires input hooks | Use `gh_document(action='solver', enabled=true)` — it is cluster-safe |

**CRITICAL:** When working inside a cluster editor, NEVER use Grasshopper's native F5/recompute button — it will destroy all cluster input data (all inputs become null). This is a Grasshopper architectural limitation. Always use `gh_document(action='recompute')` which is cluster-safe. If inputs are lost, close and reopen the cluster editor to recover.

## Script Errors

| Error | Cause | Fix |
|-------|-------|-----|
| "Compilation failed" | Syntax error | `gh_inspect(action='reports')` for details |
| "Type not found" | Missing import | C#: `using Rhino.Geometry;` / Python: `import Rhino.Geometry as rg` |
| "edits[N]: the text to replace isn't in the script" / "occurs N times" (`gh_script edit`) | The `old` text differs from the script (spacing, indentation, an earlier edit in the same call) or isn't unique | Nothing changed. Correct the edit from the lines the error shows as they now read (no need to read the script again), or add a neighbouring line to make it unique (trailing spaces are already ignored; indentation must match); edits apply in order. Next to a C# `RunScript` parameter list, the error says `configure` already keeps it in step with the ports: edit only the body |
| Connections lost after `gh_script set` | Param renamed or removed | Check `lostConnections` in response, re-wire with `gh_wire(action='connect')` |
| "Can not determine input code language" | Directive-less body set on a bare unified **Script** component, which has no language until one is given | `gh_script(set)` preserves an existing directive automatically; for a bare Script component with no language yet it now returns a `languageWarning` in the response. Start your `code` with `#! python 3` (or `// #! csharp`) as line 1 and call `set` again — this also recovers a component already in this state. (The dedicated `C# Script` / `Python 3 Script` components carry a concrete language and don't need a directive.) |
| "Cannot set source on 'X': the component's code input parameter is visible" | The component exposes its code as a wired input parameter, so its source is driven by that wire and cannot be assigned directly | Disconnect and remove the component's code input parameter, then retry `gh_script(action='set')` — or feed the code through that parameter with `gh_wire` instead. Nothing was written; the component is unchanged. |
| "Cannot set source on 'X': no writable source member was found" | The component has neither a `SetSource(string)` method nor a writable `Code` property — it is probably not a script component, or its script API is one Cordyceps cannot write to | Confirm the target with `gh_script(action='info')`; the response's `componentType` names what was actually resolved. Reading source may still work even when writing does not. |
| `configure` returns `success:false` with `codeSet:false` and a `sourceError` | The parameter changes were applied but the source write failed | The component's params reflect the new configuration and its code is unchanged — a detectable partial apply. Fix the cause named in `sourceError`, then call `gh_script(action='set')` with just the code. |
| Code was set, no error anywhere, and the component keeps producing its old results | Storing source is not the same as recompiling. Rhino builds a program from the script and keeps running that one, so a component whose source was replaced goes on executing the previous build until something invalidates it | `set`/`configure` now ask for the rebuild themselves and report it: `rebuilt:true` means the new program is what the next solve runs. `rebuilt:false` comes two ways, and they are opposite facts: `rebuildSkipped` means the component has no rebuild hooks and recompiles from its own source member — expire it (change an input, or `gh_document(action='recompute')`) and re-check. `rebuildFailed` means a hook threw and the component is probably *still running the old program* — the reason names the exception, and `gh_inspect(action='log')` carries the probe trace. |
| A script has two outputs named `out` | `configure` included the built-in port | Omit the built-in `out` at index 0. Before changing existing ports, inspect the wires and retain all intended custom outputs. |
| `check` answers "Rhino's script engine can't run a check here" | Rhino's script engine isn't there or changed in an update; the script never ran | Use a temporary script component instead (`gh_inspect(action='skill', topic='scripts')`) |
| `set` succeeded but an output is empty | A successful write alone does not confirm a solve | Use `solve=true` when writing code and check `results`, `messages` and any `notSolved` reason. For an existing script, use `gh_canvas(action='outline', id='SCRIPT')` for its problems and `gh_inspect(action='reports')` for printed output. |
| `verified` (on `set`) or `sourceDiverged` (on `get`) is missing entirely | The running program could not be read at all — most often because the component has never built | Not a silent match: `verificationSkipped` (on `set`) or `runningSourceUnavailable` (on `get`) carries the reason, and the probe trace is in `gh_inspect(action='log')`. Never read an absent `verified`/`sourceDiverged` as agreement. |
| `get` reports `sourceDiverged:true` | The stored source and the running program are not identical | Usually expected, not a fault: Rhino rewrites the `RunScript` signature of SDK-mode C# scripts while building them. `runningSource` in the response is what actually executes — compare against that, not against `source`. |
| Outputs stay null with `verified:true` and no error, warning or runtime message anywhere | The code *defines* a `RunScript` function but never calls it, and has no top-level statements. The write and rebuild were sound — it compiles, and the component even syncs its output ports from the signature — but nothing in the program ever executes | Write the body as top-level statements (`a = ...;`), which is what a script component runs. `verified:true` is truthful here and *cannot* catch this: the stored and running text are identical, so there is no divergence to see. Python 3 does surface it — Rhino rewrites the signature to `def RunScript(self, x, y)`, so `get` reports `sourceDiverged:true` — but a C# script gives no signal at all. |

## Type Marshaling

Numeric parameters (e.g., `x`, `y`, `lens`, `wait`, `timeout`, `azimuth`) accept both JSON numbers (`300`) and string-encoded numbers (`"300"`). The server coerces automatically. If you see "Cannot convert String to int/double", the value is not a valid number.

## Other Errors

| Error | Cause | Fix |
|-------|-------|-----|
| "Protected: required for MCP" | Modifying Cordyceps component | Cannot modify; work with other components |
| "No active document" | GH/Rhino not ready | Ensure document open, `gh_document(action='info')` |
| "No bakeable outputs" | Non-geometry component | Only geometry types can bake |
| "Render timed out" | Slow render | Increase timeout or reduce complexity |
| "This definition has never been saved, so give a full path ending in .gh" | `gh_document(action='save')` without a path on a definition with no file yet | Ask the user where it should go and pass `path`; later saves can leave it out |
| "Document is busy: another operation held the ... document lock for more than N seconds" | A prior request is running a long operation, or the Rhino UI thread is wedged (e.g. an infinite-loop script component) | Wait and retry; if it persists, a script component is likely stuck — fix or remove it, and restart Rhino if needed. Operations are serialized on the single Rhino UI thread, so only one runs at a time. |
| "MCP server is shutting down; the request was not processed" | The Cordyceps component was removed (or its port changed) while this request was in flight | Transient — the server stopped. Re-place the component (or restore its port) and reconnect, then retry. |
