# Geometry Nodes

The editor uses Unity's `UnityEditor.Experimental.GraphView`. Graph assets and the
field evaluator are project code; runtime geometry does not depend on GraphView.

## Editing

- Select nodes and use **Ctrl+C / Ctrl+V**, or the canvas context menu. Settings,
  values, object references and connections within the selection are copied.
  Pasted nodes receive new IDs, are offset and selected. Paste works between graphs
  and supports Undo/Redo. Group Input and Group Output remain unique.
- Right-click a connection and choose **Insert Node...**. The search lists nodes
  whose default input and output ports can connect on both sides. Choosing a node
  replaces the connection with two links. Undo restores the original connection.
  When several ports fit, exact types and matching port names take priority.

## Node source files

Each node has its own class file under `Assets/Scripts/GeometryNodes/Nodes/`:
`Attributes`, `Inputs`, `Mesh`, `Points`, `Primitives` and `Utility`. These categories
come from the former container files. Existing type names and graph menu paths are
unchanged, so existing graph assets keep their connections.

## Colliders

All collider nodes pass the visible geometry through and attach a collider
description. The renderer's **Colliders** switch controls component creation.
Descriptions implement `IColliderData`; `ColliderData<TCollider>` handles component
creation and transforms, and `ColliderNode<TData>` handles graph input/output.

| Node under Geometry | Behaviour |
| --- | --- |
| Box Collider | Fits the bounds; Padding expands or contracts each axis. |
| Sphere Collider | Fits a sphere around the bounds, or uses Radius with Fit Bounds off. |
| Capsule Collider | Fits an enclosing capsule, or uses Radius/Height; Direction chooses X, Y or Z. |
| Mesh Collider | Builds a collision mesh from the incoming mesh; Convex selects hull cooking. |
| Convex Mesh Collider | Always cooks a convex hull; suitable for dynamic Rigidbody objects. |
| Non-convex Mesh Collider | Keeps the mesh's concavities; requires a static object or kinematic Rigidbody. |
| Terrain Collider | Uses the Terrain Data asset and Position; heightfield dimensions come from TerrainData. |
| Wheel Collider | Exposes radius, mass, suspension, both friction curves, torque, braking and steering. Place under a vehicle Rigidbody. |

Sphere and capsule nodes have Offset and Padding inputs. Their bounds fitting is
conservative. Wheel Offset is relative to the incoming geometry's bounds centre.

Mesh colliders snapshot their input at that point in the graph. Place deformation
nodes before them, or use Transform afterwards to move both the geometry and collider.
Graph and mesh instances are baked for collision; prefab instances must first be
converted using Object Info with As Instance off. Polygon triangulation follows the
existing mesh output convention, so individual polygon faces must be convex.
Unity cooks convex hulls; they fill concave gaps and remain subject to Unity's hull
limits. Generated collision meshes are released when their child objects are destroyed.

Terrain colliders require unit world scale and no world rotation. Invalid transforms
report an error rather than silently creating a mismatched heightfield. Collider
transforms otherwise use Unity TRS, with the same shear limitations as GameObjects.

Wheel friction is independent of ordinary physics materials. A wheel node creates
the collider; it does not create a vehicle controller or Rigidbody.

## Checks

`tools/geonodes-tests.sh` runs the evaluator and editor regression tests. The collider
checks cover component settings, real raycasts, convex versus concave gaps, transforms,
instance propagation, TerrainData and collision-mesh ownership. Editor checks cover
copy/paste, Undo/Redo and compatible edge insertion.
