# Optimizing Grasshopper Canvas Performance

## Step 1: Read the canvas
```
gh_canvas(action='outline')
```
Count the total components and identify complex areas.

## Step 2: Identify Expensive Operations

Common performance bottlenecks:
- Boolean operations (Solid Union, Difference)
- Mesh operations on dense meshes
- Many geometry intersections
- Large data trees with mismatched structures

Look for:
- Components with large output counts
- Deep nesting of transformations
- Repeated expensive operations

## Step 3: Analyze Data Flow
For suspected slow components:
```
gh_inspect(action='trace', id=[component_id], direction='upstream')
gh_inspect(action='outputs', id=[component_id])
```

Check if data structures are unnecessarily complex.

## Step 4: Optimization Strategies

### Reduce Data Before Expensive Operations
- Cull unnecessary items early in the pipeline
- Simplify curves before boolean operations
- Reduce mesh density when precision isn't needed

### Batch related changes
Use `gh_batch` with `options.watch` for key outputs. It pauses the solver and solves once if
the solver was enabled. Leave a disabled solver off.

### Consider Data Caching
Add Data Dam components after expensive operations to cache results.

### Simplify Tree Structures
- Flatten data when branch structure isn't needed
- Use Simplify to remove redundant path levels

## Step 5: Verify Improvements
Compare solve times under the same conditions and check the expected outputs. Review warnings
and runtime messages. A successful, solved batch that answers the question needs no extra solve
or outline. If you need a whole-canvas problem summary, use `gh_canvas(action='outline')`.
