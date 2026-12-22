# Setting Up a {language} Script Component

## Step 1: Add Script Component
Use the exact type `Python 3 Script` for Python or `C# Script` for C#. This example uses Python.

```
gh_batch(components=[{"ref":"script", "type":"Python 3 Script"}])
```

## Step 2: Configure Inputs and Outputs

List all custom outputs to keep. Omit the built-in `out` at index 0 to avoid a duplicate.
This example configures the ports before wiring. If you already have the code for a new
script, include it in `configure`, watch `script.circles` in the wiring batch and skip the second write.

```
gh_script(
    action='configure',
    id='script',
    inputs='[
        {"name": "points", "type": "Point3d", "access": "list"},
        {"name": "radius", "type": "double", "access": "item"}
    ]',
    outputs='[
        {"name": "circles", "type": "Circle"}
    ]'
)
```

### Common Type Names:
- Primitives: `int`, `double`, `bool`, `string`
- Geometry: `Point3d`, `Vector3d`, `Plane`, `Line`, `Circle`, `Curve`, `Surface`, `Brep`, `Mesh`

### Access Modes:
- `item`: Single value per iteration
- `list`: Entire list per iteration
- `tree`: Full data tree

## Step 3: Write the Script

### C# Template:
```csharp
// Inputs are available as variables matching input names
// Set outputs by assigning to output variable names

var result = new List<Circle>();
foreach(var pt in points)
{
    var plane = new Plane(pt, Vector3d.ZAxis);
    result.Add(new Circle(plane, radius));
}
circles = result;
```

### Python Template:
```python
import Rhino.Geometry as rg

circles = []
for pt in points:
    plane = rg.Plane(pt, rg.Vector3d.ZAxis)
    circles.append(rg.Circle(plane, radius))
```

## Step 4: Connect the inputs
Wire the point list and radius before running code that uses them. Substitute the actual object
names and ports in this example.
```
gh_batch(wires=[["POINTS.0", "script.points"], ["RADIUS.0", "script.radius"]])
```

## Step 5: Set the code and check the result
```
gh_script(action='set', id='script', code='[your code]', solve=true)
```

> The script's language directive (`#! python 3`, `// #! csharp`) is preserved automatically, so `code` can be a plain body. To force a language, make the directive the first line of `code`.

> Check `results` and `messages` for output counts and compile errors. If the component did not solve,
> check `notSolved`. A C# SDK-mode script can report `verified:false` with `runningSource` when Rhino
> rewrites its signature. The rebuild flags by themselves do not confirm the computed result.

> **Write the body as top-level statements** (`a = ...;`), not as a bare `RunScript` function definition. A script that only *defines* `RunScript` compiles cleanly and syncs its output ports from the signature, but the function is never invoked — outputs stay null with no error anywhere, and on C# even `verified:true` cannot flag it, because the stored and running text match.

## Debugging Tips:
- Check `gh_inspect(action='reports')` for script output
- Read the existing `out` for diagnostic text. Keep it out of the `outputs` list.
- Verify types with `gh_canvas(action='info', id='script')`
