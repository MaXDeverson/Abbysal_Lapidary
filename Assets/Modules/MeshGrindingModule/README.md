# Mesh Grinding Module

Grinds one mesh with another while the game runs: wherever the two overlap, the object loses what is inside the tool and
gets the tool's shape there (object minus tool). Works with any two meshes, in any pose.

## Setting it up

1. `GrindingTool` on the tool, next to its `MeshFilter`.
2. `GrindableMesh` on the object to grind, with the tool in **Tool**.
3. **Read/Write** on in the import settings of both meshes.

Move either of them in `Update`; the object is ground in `LateUpdate`. The tool can be swapped with
`GrindableMesh.Tool`. `GrindableMesh.Ground` is raised every time the mesh gets a new shape.

**Resolution** is the number of cells along the longest side of the object. Faces and edges are exact at any value;
it sets the smallest detail that is kept. Time and memory grow with its cube.

## Resistance

The object cannot be pushed through the tool at once. It is put back to where the tool has let it get to, and goes on from
there in the next frame for as long as it is pushed. Pulling it away is free.

* **Grind Time** - seconds to grind the whole object away: the hardness of the material. The volume taken in a second is
  limited, so a wide face sinks in slower than a corner. 0 turns the resistance off.
* **Max Grind Speed** - the limit for a thin corner, where there is hardly any volume to take.

Code that moves the object should keep where it wants it to be, and not add to where it is: see `GemSwipeController`.

`GrindableMesh.Contact` tells where the last cut was, how wide and how much it took: for dust, sound and vibration. See
`GrindingDust`.

## Turning around the centre

`GrindableMesh.TryFindCentre` finds the centre of mass of the shape as it is now: grinding moves it. Code that turns the
object around a point other than its origin should also put that point in `GrindableMesh.Pivot`. An object the tool holds back
half way through a turn then still turns around it and does not creep away.

## How it works

* `GrindingSolid` keeps the object as a grid: which nodes are inside and, between two neighbours on different sides, the
  exact point and normal of the surface.
* Each step takes out the nodes inside the tool and moves the surface points to the tool's mesh where it cuts deeper. A
  fast move is split into steps of about a cell.
* `GrindingResistance` goes step by step and stops when the time of the frame is used up by what was cut.
* The mesh is rebuilt from the grid by dual contouring, which keeps edges sharp. What is left of the original surface
  keeps its normals and UVs; a cut gets its own.

All of it is Burst jobs. `TriangleBvh` answers the questions about the meshes, `ToolShape` adds a coarse distance grid
so that only the nodes close to the tool's surface are tested against its triangles.

## Limits

* Scale is read once: changing it later has no effect on the cut.
* The ground object is a single submesh, drawn with its first material.
* A tool part thinner than a cell can be missed.
* A piece that is cut off completely stays where it is, as part of the same object.
* The assembly is not in the list of Obfuz on purpose: its jobs are compiled by Burst.
