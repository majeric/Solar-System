# Growing a Forest

![Fair Weather from above: groves of pines and broadleaf trees separated by open meadows, the canal alongside](img/hero.jpg)

How to grow low-poly trees from a dozen numbers, plant them where a forest would put them, and draw ten thousand of them without the frame rate noticing. Written for Unity developers who have built a mesh by hand at least once and would rather not build fifteen thousand.

**Companion code (written for this tutorial, type-checked against the project):** [`LowPolyTree.cs`](unity/LowPolyTree.cs) · [`SpaceColonisation.cs`](unity/SpaceColonisation.cs) · [`ForestPlacement.cs`](unity/ForestPlacement.cs) · [`LowPolyTreeWind.shader`](unity/LowPolyTreeWind.shader)

**The game's own files quoted:** [`EcologyNode.cs`](../../Assets/Scripts/Game/FairWeather/Editor/Generation/EcologyNode.cs) · [`FairWeatherInstances.cs`](../../Assets/Scripts/Game/FairWeather/FairWeatherInstances.cs) · [`WildScatter.cs`](../../Assets/Scripts/Game/HumbleAbode/WildScatter.cs) · [`FairWeatherInstanced.shader`](../../Assets/Graphics/Materials/FairWeatherInstanced.shader)

> **Interactive version:** [`procedural-trees-tutorial.html`](procedural-trees-tutorial.html) is the same article with live demos: a tree grower with sliders, space colonisation growing step by step, five placement algorithms on one field, and a draw-budget calculator. GitHub shows HTML files as source, so download the folder and open it in a browser (it expects `img` next to it), or serve `docs` with GitHub Pages.

---

Fair Weather, our ring habitat, got its first forest the usual way: pick a density for each kind of land, scatter trees on a jittered grid, done. There were 20,400 of them. Majeric looked at it and said what everyone says about their first procedural forest:

> "The sheer volume of trees makes it look cluttered. This is an engineered space; it's meant to look intentional."

Halving the density didn't fix it. Scattered trees look scattered at any density. What fixed it was noticing that a forest is three separate problems wearing one coat: **what one tree looks like**, **where the trees stand**, and **how you draw all of them**. Each has a small, well-understood answer. This article gives you all three, with the code we use, a set of companion scripts you can drop into a Unity project, and (in the HTML version) live versions of every algorithm so you can push the numbers around yourself.

It leans on the literature where the literature is good: Weber and Penn's parametric trees (1995), Runions's space colonisation (2007), Bridson's Poisson-disc sampling (2007), Deussen's plant ecosystems (1998), Wesley Kerr's forest seeding, and the Crysis vegetation chapter of *GPU Gems 3*. The references are at the end. Nothing here needs a shader you haven't written before, and the tree code is plain C# with a `List<Vector3>`.

## The plan, in one picture

Everything splits into work done **once** (or once per chunk of world) and work done **every frame**. Keep them apart and the frame budget takes care of itself.

1. **One tree.** Numbers describe a species; a recursion grows a skeleton of sticks; a mesh builder wraps the sticks in five-sided tubes and hangs a blob of leaves on every twig. Two or three seeds per species is a whole forest's worth of variety.
2. **The forest.** A placement algorithm decides where trunks stand: evenly spaced, in groves, in rows, seeded outwards from a few old trees. Rules from the ground (slope, water, what people built) thin it.
3. **Drawing it.** The positions become matrices. Instancing draws the full mesh near the camera, a 60-triangle stand-in further out, and one merged mesh of little canopies per chunk beyond that. Shadows and colliders exist only where anyone can tell.

```mermaid
flowchart LR
    subgraph species["Once per species"]
        A["TreeSettings<br/>a dozen numbers"] --> B["TreeSkeleton.Grow()<br/>a list of sticks"]
        B --> C["TreeMesh.Build()<br/>tubes + blobs, ~1,300 tris"]
    end
    subgraph chunk["Once per chunk of world"]
        D["Placement<br/>grid · Poisson · groves · seeding"] --> F["Instances<br/>prototype, position, yaw, scale"]
        E["Ground rules<br/>slope, water, paths, climate"] --> F
    end
    subgraph frame["Every frame, per camera"]
        G["Instanced renderer<br/>cull chunks, sort by distance"] --> H["near mesh · stand-in · merged canopies"]
        G --> I["Shadows: near trees only"]
        G --> J["Colliders: trunks near the player"]
    end
    C -- "one mesh per prototype" --> F
    F --> G
```

## Trees, for people who build meshes

You don't need botany to make a convincing tree, but five facts from it save a lot of fiddling with sliders. They come from the plant-modelling literature (the td-grafik talk in the references is a good compact source) and every good tree generator encodes them somewhere.

- **A tree grows from buds.** The **apical** bud at the end of a stem carries it on; **lateral** buds along it start side branches. The points where side branches leave are **nodes**; the stretches between are **internodes**. In code: a stick has children hung along it at fractions of its length.
- **Two habits.** **Monopodial** trees keep a dominant trunk with weaker side branches (pines, firs: cones). **Sympodial** trees let the branches take over, so the trunk dissolves into the crown (oaks, maples: domes). The parametric generator below does monopodial by default; the space-colonisation one comes out sympodial.
- **Da Vinci's rule.** Leonardo observed that the cross-section of a branch equals the sum of its children's: `d² = d₁² + d₂²`. Eloy (2011) showed why: it makes every branch equally likely to snap in the wind. Trees are *not* fractals once thickness counts, and a generator that ignores this gives you twigs as fat as branches.
- **The golden angle.** Successive branches and leaves round a stem turn by about 137.5°, the angle that never lines up with itself, so each new one shades the ones below as little as possible. Use it for the turn between children and you get a spiral that never looks like a spoke wheel.
- **Tropism.** Growth bends towards light (up) and away from weight (down), and with a prevailing wind, sideways. One vector nudging every segment's direction does it.

> **The one rule that matters:** a tree is **one recursion**. A branch is a smaller trunk with a different set of numbers; a twig is a smaller branch. Write the code that grows one stick and hangs children on it, give each level its own numbers, and every species is a different table of values, not a different program.

## Step 1: A skeleton from numbers

Weber and Penn's 1995 paper describes a tree entirely by numbers, level by level: how long each level's stems are as a share of their parent, how many children a stem has, the angle they leave at, how much a stem curves. Blender's Sapling add-on is this model; so is Arbaro; so, with fewer parameters, is `TreeSkeleton` in the companion code. The output is not a mesh yet. It is a list of `Bone`s: a start, an end, a radius at each, and a level. Keeping the skeleton separate from the mesh is what lets you test it, draw it as lines, and skin it three different ways for three levels of detail.

```csharp
// unity/LowPolyTree.cs
public struct Bone
{
	public Vector3 Start, End;
	public float RadiusStart, RadiusEnd;
	public int Level;      // 0 trunk, 1 branches, 2 twigs
	public int Parent;
	public bool Tip;       // a twig's last piece: a canopy blob hangs here
}

// One stick of one level, as a run of straight segments, with its children hung along it.
private static void GrowStick(List<Bone> bones, TreeSettings s, System.Random rng, int level, int parent,
	Vector3 start, Vector3 direction, float length, float radius, float parentLength)
{
	var lastLevel = level == s.levels - 1;
	var segmentLength = length / s.segments;
	var bendPerSegment = Get(s.curve, level) / s.segments;
	var childCount = lastLevel ? 0 : Get(s.branches, level + 1);
	var childRatio = Get(s.lengthRatio, level + 1);
	var childRadius = radius * Mathf.Pow(childRatio, s.ratioPower);   // step 2
	var bare = level == 0 ? s.baseSize : 0.1f;                         // no branches on the lowest part
	var rotation = (float)rng.NextDouble() * 360;
	var side = Vector3.Cross(direction, Mathf.Abs(direction.y) < 0.9f ? Vector3.up : Vector3.right).normalized;

	for (var k = 0; k < s.segments; k++)
	{
		// Bend: a little each segment, round a random sideways axis, then a pull along the tropism
		var bendAxis = Quaternion.AngleAxis((float)rng.NextDouble() * 360, direction) * side;
		direction = Quaternion.AngleAxis(bendPerSegment, bendAxis) * direction;
		direction = (direction + s.tropism).normalized;

		var end = start + direction * segmentLength;
		bones.Add(new Bone { Start = start, End = end, Level = level, Parent = parent, /* radii... */ });
		var index = bones.Count - 1;

		// Children: the stick's share of them, spread along this segment above the bare part
		for (var c = 0; c < childCount; c++)
		{
			var along = bare + (1 - bare) * (c + 0.5f) / childCount;
			if (along < t0 || along >= t1) continue;
			var at = Vector3.Lerp(start, end, Mathf.InverseLerp(t0, t1, along));
			rotation += s.rotate;                                       // 137.5°, the golden angle
			var down = Get(s.downAngle, level + 1) + ((float)rng.NextDouble() - 0.5f) * 2 * s.downAngleVariation;
			var around = Quaternion.AngleAxis(rotation, direction) * side;
			var childDirection = Quaternion.AngleAxis(down, Vector3.Cross(direction, around)) * direction;
			// Children near the tip are shorter, so the level's silhouette tapers
			var childLength = length * childRatio * Mathf.Lerp(1, 0.5f, Mathf.InverseLerp(bare, 1, along));
			GrowStick(bones, s, rng, level + 1, index, at, childDirection, childLength, childRadius, length);
		}

		start = end;
		parent = index;
	}
}
```

Three lines carry most of the look. `rotation += s.rotate` with the golden angle spreads children round the stem so no two shade each other. `childLength` shrinking towards the tip is what turns a bottle brush into a cone or a dome; Weber and Penn call this the *shape* and give it a table of curves, but one `Lerp` gets you most of the way. And the tropism vector added to `direction` every segment is the difference between a tree and a coat stand: `(0, 0.15, 0)` lifts the branch tips towards the light, `(0, -0.3, 0)` makes a willow.

The random numbers all come from one `System.Random` seeded from `settings.seed`. Same seed, same tree, on any machine, forever. That matters later, when the forest expects prototype 3 to still be prototype 3 after you rebuild.

![A tree skeleton drawn as coloured sticks: a thick trunk, six branches, and twigs in a spiral round each](img/step1_skeleton.png)
*After step 1: the skeleton alone. Three levels, six branches on the trunk, four twigs on each branch, the golden angle between them. It already reads as a tree, which is the point of doing the skeleton first.*

## Step 2: Thickness, and five-sided tubes

The radius of each child is its parent's radius times `(child length / parent length)` to the power `ratioPower`. That is Weber and Penn's *RatioPower*, and it is da Vinci's rule in disguise: with children of equal length and power 1, the cross-sections add up; higher powers thin the twigs faster. We use 1.2. A tree with power 2 looks like it was drawn by a child, all trunk; power 0.8 looks like coral.

Then the mesh. Every bone becomes a tapered tube with `sides` faces, and every face gets its *own four vertices*. Sharing vertices between faces would make Unity average the normals and shade the tube smooth, which is the look you are trying not to have. Five sides read as round under flat shading; twigs get three, because at their size nobody can count.

```csharp
// unity/LowPolyTree.cs
/// A tapered tube round a bone: sides quads, each with its own four vertices and a flat normal
private static void Tube(Bone bone, int sides, Color colour)
{
	var axis = bone.Direction;
	var side = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
	var other = Vector3.Cross(axis, side);
	for (var k = 0; k < sides; k++)
	{
		var a0 = 2 * Mathf.PI * k / sides;
		var a1 = 2 * Mathf.PI * (k + 1) / sides;
		var d0 = side * Mathf.Cos(a0) + other * Mathf.Sin(a0);
		var d1 = side * Mathf.Cos(a1) + other * Mathf.Sin(a1);
		Quad(bone.Start + d0 * bone.RadiusStart, bone.Start + d1 * bone.RadiusStart,
			bone.End + d1 * bone.RadiusEnd, bone.End + d0 * bone.RadiusEnd, (d0 + d1).normalized, colour);
	}
}
```

Colour goes in the vertex colour, not a texture. One material, no UV unwrapping, and a species recolour is a number. Fair Weather's far stand-ins and merged canopies use exactly this (the instanced shader multiplies by vertex colour when `_UseVertexColour` is on).

The budget, per tree, with the default settings:

| Part | Count | Sides | Triangles |
|---|---|---|---:|
| Trunk | 4 segments | 5 | 40 |
| Branches | 6 × 4 segments | 5 | 240 |
| Twigs | 24 × 4 segments | 3 | 576 |
| Canopy blobs (step 3) | 24 icosahedra | 20 faces | 480 |
| **One tree** | | | **1,336** |
| Far stand-in (step 7) | hexagonal trunk + canopy | 6 | ~60 |
| Merged canopy (step 7) | one 6-vertex diamond | | 8 |

Quaternius's CC0 trees, which Fair Weather actually uses, are 400 to 1,500 triangles each, so a generated tree at 1,300 is in the same class. Where the budget goes is the twigs: three quarters of it. If you need to cut, cut twig segments first (two instead of four halves them and nobody will see), then merge twig blobs into one bigger blob per branch.

![The same tree skinned as flat-shaded tubes, brown, without leaves](img/step2_tubes.png)
*After step 2: the bare tree. Flat shading and five sides are what make it read as low-poly rather than as a cheap smooth tree.*

## Step 3: Leaves as blobs, and the pillow normals

Leaves are the part where realism and low-poly part ways. A real crown is a hundred thousand surfaces. The td-grafik talk makes the observation that unlocks everything: past a few metres, foliage is not seen as countable leaves but as a *pattern with a coverage and a light distribution*. Keep the coverage and the shading and you can throw away the leaves. So the low-poly canopy is a handful of blobs: an icosahedron on the end of every twig, squashed and turned at random.

The blobs alone look like a bag of polygons, each facet lit on its own. The fix is a trick every foliage artist knows: point the normals not along each face but *away from the crown's centre*, as if the crown were one soft ball. The lighting then rolls across the whole canopy, bright on the sun side and dark underneath, while the polygons keep their crisp edges. Blender artists do this by transferring normals from a sphere; we compute it. `canopySoftness` blends between the two.

```csharp
// unity/LowPolyTree.cs
/// A canopy blob: an icosahedron squashed and turned at random, its faces flat. softness blends each face's
/// own normal towards the direction out from the crown's centre (the "pillow" normals foliage is usually
/// given), so the crown lights as one rounded mass instead of a bag of separately lit facets.
private static void Blob(Vector3 centre, float radius, Vector3 crown, float softness, Color colour, System.Random rng)
{
	var turn = Quaternion.Euler((float)rng.NextDouble() * 360, (float)rng.NextDouble() * 360, (float)rng.NextDouble() * 360);
	var squash = new Vector3(1 + (float)rng.NextDouble() * 0.3f, 0.75f + (float)rng.NextDouble() * 0.3f, 1 + (float)rng.NextDouble() * 0.3f);
	var points = new Vector3[12];
	for (var k = 0; k < 12; k++) points[k] = centre + turn * Vector3.Scale(Ico[k], squash) * radius;
	for (var f = 0; f < IcoFaces.Length; f += 3)
	{
		var p0 = points[IcoFaces[f]];
		var p1 = points[IcoFaces[f + 1]];
		var p2 = points[IcoFaces[f + 2]];
		var faceNormal = Vector3.Cross(p1 - p0, p2 - p0).normalized;
		var outward = ((p0 + p1 + p2) / 3 - crown).normalized;
		var normal = Vector3.Slerp(faceNormal, outward, softness);
		// Faces turned down are in the crown's own shade: a touch darker, which is what sells the volume
		var shade = Color.Lerp(colour * 0.8f, colour, Mathf.InverseLerp(-1, 1, faceNormal.y));
		shade.a = 1;
		Triangle(p0, p1, p2, normal, shade);
	}
}
```

The `shade` line bakes a little ambient occlusion into the vertex colour: faces that point down are darker. It costs nothing at runtime and does more for the read of the tree than any real-time trick. Fair Weather's far canopies go further and use only six vertices per tree with normals from the canopy's centre:

```csharp
// Assets/Scripts/Game/FairWeather/FairWeatherInstances.cs
/// A tree far away: a canopy of six points (a top, a ring of four, a bottom) in its leaves' colour
private static void Canopy(List<Vector3> vertices, List<Vector3> normals, List<Color> colours, List<int> triangles,
	Matrix4x4 m, float height, float radius, float ringAt, float bottomAt, Color colour)
{
	var k = vertices.Count;
	var centre = m.MultiplyPoint3x4(new Vector3(0, height * (ringAt + 1) / 2, 0));
	void Add(Vector3 local)
	{
		var p = m.MultiplyPoint3x4(local);
		vertices.Add(p);
		normals.Add((p - centre).normalized);   // the pillow normal, at its simplest
		colours.Add(colour);
	}

	Add(new Vector3(0, height, 0));
	for (var i = 0; i < 4; i++)
	{
		var angle = i * Mathf.PI / 2 + 0.4f;
		Add(new Vector3(Mathf.Cos(angle) * radius, height * ringAt, Mathf.Sin(angle) * radius));
	}

	Add(new Vector3(0, height * bottomAt, 0));
	// ...eight triangles between the top, the ring and the bottom
}
```

| ![The tree with leaf blobs whose faces are each lit separately, a patchwork of light and dark facets](img/step3_canopy_hard.png) | ![The same tree with normals pointing out from the crown's centre: one rounded mass, bright above and shaded below](img/step3_canopy_soft.png) |
|---|---|
| *Softness 0: every facet lit on its own. Busy, and the crown has no shape.* | *Softness 1: the same polygons, normals from the crown's centre. One tree.* |

## Step 4: The other way: let the crown grow into a shape

The parametric tree is fast and predictable, and its weakness is that you describe the *branches* and hope for a crown. Sometimes you want it the other way round: this dome, this cone, this lopsided thing leaning out over the water. Runions, Lane and Prusinkiewicz's **space colonisation** (2007) does that. You fill the envelope you want with a few hundred points of "light". Each step, every point pulls on the nearest branch tip within its *influence* radius; every tip that was pulled grows one *step* towards the average of its pulls; any point with a tip inside its *kill* distance is used up. When no point can reach a tip, it stops. The tree has grown to fill the shape, and it forks wherever the points disagree, which is exactly where a real tree forks.

```csharp
// unity/SpaceColonisation.cs
for (var step = 0; step < c.maxSteps && points.Count > 0; step++)
{
	// Each point votes for its nearest tip
	foreach (var p in points)
	{
		var best = -1;
		var bestSq = influenceSq;
		for (var n = 0; n < nodes.Count; n++)
		{
			var d = (p - nodes[n].Position).sqrMagnitude;
			if (d >= bestSq) continue;
			bestSq = d;
			best = n;
		}

		if (best < 0) continue;
		var node = nodes[best];
		node.Pull += (p - node.Position).normalized;
		node.Votes++;
		nodes[best] = node;
	}

	// Every tip with votes grows one step towards the average pull
	var count = nodes.Count;
	for (var n = 0; n < count; n++)
	{
		if (nodes[n].Votes == 0) continue;
		var direction = (nodes[n].Pull / nodes[n].Votes + noise).normalized;
		nodes.Add(new Node { Position = nodes[n].Position + direction * c.step, Parent = n });
	}

	// Points a new tip has reached are used up
	points.RemoveAll(p => NearANewNode(p, count));
}
```

Thickness here can't come top-down, because there is no "parent length": the tree has no levels. Instead it comes bottom-up by the **pipe model**, which is da Vinci's rule run in reverse: every twig starts at `twigRadius`, and a parent's radius to the power `n` is the sum of its children's. Nodes are appended after their parents, so a single pass backwards through the list does it. With `n = 2` you get Leonardo exactly; we use 2.2 for a slightly sturdier trunk, which is inside the range field measurements find (Minamino and Tateno, 2014).

```csharp
// unity/SpaceColonisation.cs
var childPower = new float[nodes.Count];
for (var n = nodes.Count - 1; n >= 0; n--)
{
	var node = nodes[n];
	node.Radius = childPower[n] > 0 ? Mathf.Pow(childPower[n], 1 / c.pipeExponent) : c.twigRadius;
	nodes[n] = node;
	if (node.Parent >= 0) childPower[node.Parent] += Mathf.Pow(node.Radius, c.pipeExponent);
}
```

Which should you use? For low-poly games, **the parametric one for most trees**: it is cheaper by an order of magnitude, its parameters mean something to an artist ("six branches, leaving at 55°"), and conifers, poplars and palms are all monopodial anyway. **Space colonisation for the hero broadleaf**, the oak in the square and the willow on the shore, where the crown's shape is the whole point. Both produce the same `List<Bone>`, so the mesh builder, the instancing and the levels of detail are shared.

![A broad-crowned tree grown by space colonisation, its branches forking upward and outward into a dome of leaf blobs](img/step4_colonise.png)
*After step 4: the same mesh builder, a different grower. Sympodial for free: the trunk splits early and the crown is a dome because the envelope was one.*

## Step 5: Variety without more meshes

A forest of ten thousand trees does not need ten thousand meshes. The td-grafik talk gives the number from film work: one to four representatives per species, with variation of size and rotation, and nobody notices. Games have confirmed it for twenty years. Humble Abode's wild scatter caps it at `variantsPerPlant` prototypes per plant, and each placed tree gets a height from the species' range and a random yaw. That is the whole recipe:

```csharp
// Assets/Scripts/Game/HumbleAbode/WildScatter.cs
var height = Mathf.Lerp(plant.height.x, plant.height.y, pickHeight);   // e.g. 8 to 12 m
// ...
var index = variants[Mathf.Min(variants.Length - 1, (int)(pickVariant * variants.Length))];
var proto = _protos[index];
var scale = height / proto.height;
var up = plant.followGround ? normal : radial;
var rotation = Quaternion.AngleAxis(yaw, up) * Quaternion.FromToRotation(Vector3.up, up);
// Sunk a little, more on a slope so the downhill side of the base doesn't show daylight
var sink = plant.sink + Mathf.Tan(Mathf.Min(slope, 60) * Mathf.Deg2Rad) * Mathf.Min(0.6f, height * 0.05f);
var position = point - radial * sink;
var matrix = Matrix4x4.TRS(position, rotation, Vector3.one * scale) * prototypes.prototypes[index].model;
```

Two details there are worth stealing. Trees stand **upright along the planet's radial**, not along the ground normal; only rocks and logs `followGround`. And every tree is **sunk** a little, more on slopes, because the collider the trees are placed on is coarser than the drawn ground and a floating root is the first thing a player sees.

Colour is the other free variable. Fair Weather's generator makes a "Blossom" species out of the same Quaternius mesh by tinting its leaf material, and it lifts every CC0 colour a little on import, for a reason we'll come back to in the bugs:

```csharp
// Assets/Scripts/Game/FairWeather/Editor/Generation/EcologyNode.cs
/// The CC0 colours are linear values read as display colours (several shades too dark); converted back and
/// lifted a little, as for the first gardens
private static Color Lift(Color c)
{
	c = c.gamma;
	Color.RGBToHSV(c, out var h, out var s, out var v);
	return Color.HSVToRGB(h, Mathf.Clamp01(s * 1.1f), Mathf.Clamp01(v * 1.3f));
}
```

## Step 6: Where the trees go

This is the step that decides whether the forest looks like a forest. Four algorithms, cheapest first; the HTML version runs all of them on the same 200 by 100 metre field.

### A jittered grid

One candidate per grid cell, moved a random share of the cell from its centre. Coverage is even, no two trunks touch, and, the property we care most about, **every cell has its own random stream**, so any patch of the world can be regenerated alone without reshuffling its neighbours. Both our worlds use it: Fair Weather's `treeCell` and Humble Abode's `treeJitter`.

```csharp
// unity/ForestPlacement.cs
for (var j = 0; j * cell < depth; j++)
{
	for (var i = 0; i * cell < width; i++)
	{
		// Each cell's own random stream: the same cell gives the same tree whichever run asks
		var rng = new System.Random(seed ^ (i * 73856093) ^ (j * 19349663));
		var x = (i + 0.5f + ((float)rng.NextDouble() - 0.5f) * jitter) * cell;
		var y = (j + 0.5f + ((float)rng.NextDouble() - 0.5f) * jitter) * cell;
		points.Add(new Vector2(x, y));
	}
}
```

Its flaw: with jitter near 1 two neighbours can still land close together, and with jitter near 0 the grid shows. Fair Weather uses 0.7 and lives with it.

### Poisson-disc sampling

Points at least `r` apart and as many as will fit: the "blue noise" that looks like where trees stand in an old wood, because old trees have killed everything within a crown of them. Bridson's 2007 algorithm makes it fast. A grid with cells of side `r / √2` can hold at most one point per cell, so the "is anything within r?" test looks at a 5 by 5 block of cells instead of every point. New points are tried in the ring between `r` and `2r` round an active point, `k = 30` times; a point that fails all 30 is retired.

```csharp
// unity/ForestPlacement.cs
Accept(new Vector2((float)rng.NextDouble() * width, (float)rng.NextDouble() * depth));
while (active.Count > 0)
{
	var slot = rng.Next(active.Count);
	var from = points[active[slot]];
	var placed = false;
	for (var tries = 0; tries < k; tries++)
	{
		var angle = (float)rng.NextDouble() * Mathf.PI * 2;
		var distance = r * (1 + (float)rng.NextDouble());
		var candidate = from + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
		if (!Fits(candidate)) continue;   // inside the field, and nothing within r in the 5×5 cells round it
		Accept(candidate);
		placed = true;
		break;
	}

	if (!placed)
	{
		active[slot] = active[^1];
		active.RemoveAt(active.Count - 1);
	}
}
```

Poisson disc's flaw is the opposite of the grid's: it is *too* even. A real wood has stands and gaps. Which brings us to the two algorithms that make patches.

### Groves round seeds

This is what Fair Weather does now, after Majeric's two observations: "When foliage seeds itself, it comes up together in patches. When humans plant foliage, it follows geometry. Rarely should we be using random scatter on foliage." Grove seeds sit on a loose grid; each has a radius, a dominant species and a density; the jittered-grid candidates are then kept with a chance that is 1 in a grove's core, falls off smoothly to its ragged edge, and gives a few seedlings just beyond. The meadows between are left open by a low-frequency noise.

```csharp
// Assets/Scripts/Game/FairWeather/Editor/Generation/EcologyNode.cs
/// The grove whose core a spot is most in, and how strongly (1 in a core, falling to a ragged edge, a
/// little beyond it for the seedlings), and where in the grove it is (0 centre, 1 edge)
(Grove? grove, float weight, float along) GroveOver(float s, float a)
{
	var gi = Mathf.FloorToInt(s / groveSpacing);
	var gj = Mathf.FloorToInt(a / groveSpacing);
	Grove? best = null;
	float bestWeight = 0, bestAlong = 2;
	for (var di = -2; di <= 2; di++)
	{
		for (var dj = -2; dj <= 2; dj++)
		{
			var g = GroveAt(gi + di, gj + dj);
			if (g == null) continue;
			var d = RingSpace.Distance(s, a, g.Value.s, g.Value.a) / g.Value.radius;
			var w = d < 1 ? 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.55f, 1, d)) : d < 1.35f ? settings.seedlings : 0;
			if (w > bestWeight) { bestWeight = w; best = g; bestAlong = d; }
		}
	}

	return (best, bestWeight, bestAlong);
}

// ...for each jittered-grid candidate:
var (grove, weight, _) = GroveOver(s, a);
if (grove == null) continue;
var density = weight * grove.Value.density;
density *= 1 - LakeMargin(s, a) * 0.9f;                // trees draw back from the water
if (rng.Next() > density) continue;
var species = rng.Next() < settings.groveDominance ? grove.Value.species : PickSpecies(...);
```

Bushes go round the groves' *edges* (`along` between 0.75 and 1.15), which is where a real wood's shrub layer is, because that is where the light reaches the ground. Deussen's 1998 ecosystem paper simulates that competition properly, plants as growing circles where the smaller dies when they overlap unless its species is shade-tolerant, and gets succession out of it: fast, light-hungry pioneers first, slow shade-tolerant trees taking over. We fake the outcome with the edge band.

### Seeding: growing a forest from a few trees

Wesley Kerr's algorithm, from a 2004 swarm-surveillance simulator and written up in 2014, is the one in the project's Reference folder, and it is the most *forest-like* of the four. A grid of cells; a few trees to start; then rounds. Each round the seed lying on every cell decays by `ds`; empty cells sprout with a probability equal to the seed lying there; then every tree drops `Ss` seed on the cells within `Rs` of it. Where canopies overlap the seed piles up, so stands fill in from their edges and close over; where a stand is isolated it stays a stand. Stop at the cover you want.

```csharp
// unity/ForestPlacement.cs
/// One round of growth. Returns false once the cover is reached.
public bool Step(float seedRadius, float seedStrength, float decay, float targetCover)
{
	if (Cover >= targetCover) return false;

	// Decay, then sprouting: the chance is the seed lying in the cell, capped at one
	for (var j = 0; j < Rows; j++)
	for (var i = 0; i < Cols; i++)
	{
		Seeds[i, j] *= decay;
		if (!Trees[i, j] && _rng.NextDouble() < Seeds[i, j]) Plant(i, j);
	}

	// Seeding: every tree drops seed on the cells under its canopy, less towards the edge
	var reach = Mathf.CeilToInt(seedRadius);
	for (var j = 0; j < Rows; j++)
	for (var i = 0; i < Cols; i++)
	{
		if (!Trees[i, j]) continue;
		for (var dj = -reach; dj <= reach; dj++)
		for (var di = -reach; di <= reach; di++)
		{
			var d = Mathf.Sqrt(di * di + dj * dj) / seedRadius;
			if (d <= 1 && InBounds(i + di, j + dj)) Seeds[i + di, j + dj] += seedStrength * (1 - d);
		}
	}

	return true;
}
```

Kerr's own intuitions for the parameters hold up: the initial count `nf` sets how many *stands* you get; a small `Rs` gives tight clumps and a large one a looser wood with light through it; a high `Ss` fills every seeded cell and gives you perfect round blobs; a high decay gives many small patches. Ecologists call the falloff a *dispersal kernel* and measure fat tails on real ones (Clark et al., 1999); the linear `(1 - d)` here is the cheapest kernel that works. The result is a grid, so finish with a jitter within each cell, or use the tree cells as the density for a Poisson pass.

### Planted by people

The last kind is not an algorithm but a rule: trees people planted follow geometry. Rows along streets, set out from the edge; rings round a pavilion; willows on the lake side of a shore path only; a tree in each garden's back corners; orchards in grids, and only orchards. Fair Weather's ecology has a dozen of these, all variations on one `Line()` that walks a route and plants at a fixed spacing on both sides. It is the cheapest step in this article and it changed the look more than any other.

![Farmland beside the canal on Fair Weather: crop strips in rows, a farmyard, an orchard in a grid and hedgerow trees along the field blocks](img/planted.jpg)
*People's planting on Fair Weather: an orchard in a grid, hedgerow trees at even spacing along the field blocks, a farmyard's own trees. None of it scattered.*

| ![Tree crowns scattered uniformly at random: clumps and bare patches with no structure](img/step6_random.png) | ![Tree crowns spaced evenly with no two touching, blue-noise pattern](img/step6_poisson.png) |
|---|---|
| *Uniform random. Clumps where trees overlap, bald patches beside them. This is what "cluttered" looks like from above.* | *Poisson disc. Nothing touches. Even, and a little too even.* |
| ![Tree crowns in round groves of one species each, with open meadow between and bushes at the groves' edges](img/step6_groves.png) | ![A forest grown by seeding: irregular stands that have filled in and joined, with clear ground between](img/step6_kerr.png) |
| *Groves. Stands of one species, a shrub ring at each edge, meadow between. Fair Weather's method.* | *Seeding. Kerr's algorithm after it reaches 40% cover. Stands that grew, joined and left gaps.* |

### Ground rules

Whatever puts the candidates down, the ground has the last word, and the cheapest test goes first. Humble Abode's scatter tests a candidate in this order: the climate band at that latitude and height; a wood-or-clearing noise; the land-use region's pull; room to grow against the trees already placed; and only then, because it costs a raycast, the ground itself, for height, slope and the sea. Every test that rejects the candidate before the raycast is a raycast saved.

```csharp
// Assets/Scripts/Game/HumbleAbode/WildScatter.cs
// Draw every random number up front, so a candidate turned down doesn't shift the ones after it
var u = rng.Next();
var v = rng.Next();
var pickBand = rng.Next();
var keep = rng.Next();
var pickPlant = rng.Next();
var pickVariant = rng.Next();
var pickHeight = rng.Next();
var yaw = rng.Next() * 360;
var iceRoll = rng.Next();
// ...
var cover = ClimateNoise.Fbm(dir * (_sea / Mathf.Max(1, settings.woodScale)), settings.seed + 21, 3) + 0.5f;
var threshold = 1 - Mathf.Clamp01(band.woodland + (here.wetness - 0.5f) * 0.4f);
var wood = SmoothStep(threshold - 0.06f, threshold + 0.06f, cover);
wood = Mathf.Lerp(wood, land.wood, land.pull);         // the land-use map pulls towards its own character
var density = kind switch
{
	WildKind.Tree => Mathf.Lerp(band.openTrees, band.trees, wood),   // 4 per hectare in the open, 60 in the woods
	WildKind.Bush => band.bushes * (1 - 0.6f * wood) * land.bushes,
	WildKind.Rock => band.rocks * land.rocks,
	_ => band.ground * (0.4f + 0.6f * wood) * land.ground,
};
if (keep * most >= density) return;

// Room to grow, before the ground is looked up (the cheap test first)
if (!Clear(dir, reach, isTree)) return;

// On the ground: not under the sea, not too steep, not where something else has the land
if (!Ground(dir, toWorld, toLocal, out var point, out var normal)) return;
if (_hasSea && point.magnitude - _sea < plant.minAboveSea) return;
var slope = Vector3.Angle(normal, radial);
if (slope > plant.maxSlope) return;
```

The first comment is a lesson that cost us an afternoon. If you draw random numbers *as you need them*, a candidate rejected early consumes fewer than one accepted, and every later candidate in the cell shifts. Change one rule and the whole cell reshuffles. Drawing them all up front makes each candidate's fate independent of its neighbours', and a tweak to the slope limit changes only the trees on slopes.

## Step 7: Drawing ten thousand of them

Fair Weather has 14,800 trees and the far side of its ring is overhead, three kilometres away and always in view, so nothing can simply be culled for distance. The budget is 1,500 draw calls. The busiest spot, the ship's pad in Linford with the whole solar system behind it, averages about 1,480 at 8 ms a frame. Here is how.

### Instancing, not GameObjects

Fifteen thousand GameObjects with MeshRenderers would cost more in transforms and culling than in pixels. Instead the positions live in arrays of matrices and are drawn with `Graphics.RenderMeshInstanced`: one call per mesh per 1,023 instances (511 unless the shader says `assumeuniformscaling`; ours have uniform scale, so that is a free doubling we should take). There are no GameObjects, so there are no colliders either; we make those separately.

```csharp
// Assets/Scripts/Game/FairWeather/FairWeatherInstances.cs
private const int Batch = 1023;

private void Submit(Camera cam, Bounds worldBounds, List<InstancePrototypes.Part> parts, IList<Matrix4x4> matrices, bool shadows)
{
	foreach (var part in parts)
	{
		var rp = new RenderParams(part.material)
		{
			worldBounds = worldBounds,
			matProps = _block,
			shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off,
			receiveShadows = true,
			layer = gameObject.layer,
			camera = cam,
		};
		for (var start = 0; start < matrices.Count; start += Batch)
		{
			var count = Mathf.Min(Batch, matrices.Count - start);
			Graphics.RenderMeshInstanced(rp, part.mesh, part.submesh, (List<Matrix4x4>)matrices, count, start);
		}
	}
}
```

### Matrices in the world's own frame

Fair Weather spins, orbits, and gets moved by the floating origin. Rewriting fifteen thousand matrices every frame would cost more than drawing them. So the matrices stay in the habitat's frame forever, and the shader carries each vertex into the world with one extra matrix, set once per frame:

```hlsl
// Assets/Graphics/Materials/FairWeatherInstanced.shader
float4x4 _HabitatToWorld;

void vert(inout appdata_full v)
{
	// The instance matrix places the vertex in the habitat's frame; take it on into the world, then back into
	// "object" space, so the standard object-to-clip transform lands it in the right place
	float4 habitat = mul(unity_ObjectToWorld, v.vertex);
	float4 world = mul(_HabitatToWorld, habitat);
	v.vertex = mul(unity_WorldToObject, world);
	float3 habitatNormal = mul((float3x3)unity_ObjectToWorld, v.normal);
	float3 worldNormal = mul((float3x3)_HabitatToWorld, habitatNormal);
	v.normal = normalize(mul((float3x3)unity_WorldToObject, worldNormal));
}
```

The same trick serves a turning planet: Humble Abode's wild passes the planet's transform in the same property, and the planet's rotation costs nothing.

### Three tiers, decided per camera

Just before each camera renders (`Camera.onPreCull`), the renderer walks the chunks. A chunk beyond `farDistance` is skipped; one outside the frustum is skipped; a chunk beyond `nearDistance` (320 m) is drawn as *one* merged mesh of six-vertex canopies, built once at load, one draw call; a near chunk is sorted tree by tree into three lists: casts a shadow (within 160 m), full mesh, or 60-triangle stand-in.

```csharp
// Assets/Scripts/Game/FairWeather/FairWeatherInstances.cs
for (var c = 0; c < RingSpace.Chunks; c++)
{
	var bounds = _chunkBounds[c];
	var distance = Mathf.Sqrt(bounds.SqrDistance(camLocal));
	if (distance > farDistance) continue;
	var worldBounds = TransformBounds(toWorld, bounds);
	if (!GeometryUtility.TestPlanesAABB(planes, worldBounds)) continue;
	var nearChunk = distance < nearDistance;
	var shadows = distance < shadowDistance;

	// Far away: the chunk's merged canopies, in one call (the small things only within their reach)
	if (!nearChunk && _hlodMaterial)
	{
		if (_hlodTrees[c]) Graphics.RenderMeshInstanced(rp, _hlodTrees[c], 0, Identity, 1);
		if (_hlodSmall[c] && distance < smallFarDistance) Graphics.RenderMeshInstanced(rp, _hlodSmall[c], 0, Identity, 1);
		continue;
	}

	for (var p = 0; p < _buckets[c].Length; p++)
	{
		// A chunk within reach: near or far, tree by tree
		// (shadows tree by tree too: every cascade draws its casters again)
		var small = prototype.height * 1.5f < smallHeight;
		var nearSq = small ? smallNearDistance * smallNearDistance : nearDistance * nearDistance;
		var shadowSq = shadows && prototype.castShadows && !small ? shadowDistance * shadowDistance : -1;
		foreach (var m in bucket.matrices)
		{
			var d = (camLocal - (Vector3)m.GetColumn(3)).sqrMagnitude;
			(d < shadowSq ? _shadowList : d < nearSq ? _nearList : _farList).Add(m);
		}

		if (_shadowList.Count > 0) Submit(cam, worldBounds, prototype.near, _shadowList, true);
		if (_nearList.Count > 0) Submit(cam, worldBounds, prototype.near, _nearList, false);
		if (_farList.Count > 0 && !small) Submit(cam, worldBounds, prototype.far, _farList, false);
	}
}
```

The comment about cascades is the reason shadows are their own list. A shadow caster is drawn once per cascade *plus* once for the camera, so a tree that casts costs up to five draws. Bushes and rocks never cast; trees only within 160 m. Small things also stop being drawn at all past 110 m in near chunks and 700 m otherwise: a bush at 200 m is two pixels, and two pixels of green are already in the ground texture.

Notice what is *not* here: Unity's `LODGroup`. It works per GameObject, and there are none. The tiers are the same idea done by hand, with one big advantage: the far tier of a whole chunk is **one mesh**, which is what the industry calls HLOD (hierarchical level of detail). Thousands of far trees become one draw call, and the six-vertex canopy at 500 m is indistinguishable from the real mesh.

![Top-down: a field of tree dots coloured by tier inside a camera's view cone, with rings for the near and far distances and bars for triangles per tier](img/step7_budget.png)
*Step 7 in numbers, from the HTML version's budget demo: most of the trees in view are beyond the far ring and cost eight triangles and one call per chunk. The near ring holds a few hundred at full cost. This is the shape of every good vegetation budget.*

### Colliders only where the player is

With no GameObjects there are no colliders, and you don't want fifteen thousand. Every quarter second the renderer finds the chunks within 110 m of the player or the ship and gives each tree there a capsule the height of half its trunk. Chunks that fall out of reach lose theirs. A player never finds out.

```csharp
// Assets/Scripts/Game/FairWeather/FairWeatherInstances.cs
var capsule = trunk.AddComponent<CapsuleCollider>();
capsule.radius = Mathf.Max(0.2f, prototype.trunkRadius * height);
capsule.height = height * 0.5f;
capsule.center = Vector3.up * height * 0.25f;
```

## Levels of detail: where the savings are

Step 7 used three tiers because that is what Fair Weather has today. The subject deserves its own section, because for vegetation the level-of-detail plan *is* the performance plan: a forest is the one thing in a scene where ninety-five percent of what you draw is more than a hundred metres away. Here is the whole menu, from the measure that decides everything to the tricks we have not built yet.

### Measure in pixels, not metres

Every LOD threshold in this article is quoted in metres because that is how the code stores it, but the quantity that matters is how tall the tree is *on screen*. A 10 m tree at 300 m is 31 pixels high at 1080p with a 60° vertical field of view; at 4K it is 62, and through a 20° telescope lens it is about 100. The formula is one line:

```csharp
// Height of a thing on screen, in pixels, for a camera with a vertical field of view
float PixelHeight(float height, float distance, float fovDegrees, int screenHeight) =>
	height * screenHeight / (2 * distance * Mathf.Tan(fovDegrees * Mathf.Deg2Rad / 2));
```

Unity's `LODGroup` works this way (its thresholds are a share of screen height), and a hand-rolled renderer should too: turn each tier's distance into a pixel size at design time, then derive the distance from the actual camera each frame. Our rule of thumb for a low-poly tree (the HTML version has a calculator for it):

| On screen | Draw | Triangles | 10 m tree, 1080p, 60° |
|---|---|---:|---|
| over 60 px | full mesh, shadows if close | 1,336 | under 155 m |
| 60 to 25 px | coarser mesh from the same skeleton | ~330 | 155 to 375 m |
| 25 to 8 px | stand-in or impostor | ~60 / 2 | 375 m to 1.2 km |
| 8 to 2 px | merged canopies, one mesh per chunk | 8 | 1.2 to 4.7 km |
| under 2 px | nothing: the forest's colour is painted into the ground | 0 | beyond 4.7 km |

Fair Weather's 320 m switch from full mesh to stand-in is at 29 pixels, which is on the safe side; its far tier at 3.4 km is under 3 pixels, which is where a 6-vertex canopy is exactly as good as anything.

### A coarser mesh from the same skeleton

The first saving is the biggest and the cheapest to build, and it is the payoff for keeping the skeleton and the mesh apart in step 1. A coarser tree is not a new model: it is the same grower with other numbers. Drop the twig level, put one bigger blob on the end of each branch instead of four small ones, and use a segment fewer per stick. The silhouette, height and colour stay the same, which is what stops the switch from showing; three quarters of the triangles go, because three quarters of them were twigs.

```csharp
// unity/LowPolyTree.cs
/// The same species one level of detail coarser: no twigs, one bigger blob on each branch's end, a segment
/// fewer per stick. About a quarter of the triangles, the same silhouette and colour, and past 150 m nobody
/// can tell. Because the skeleton and the mesh are separate, a level of detail is just other numbers.
public TreeSettings Coarser()
{
	var c = (TreeSettings)MemberwiseClone();
	c.levels = Mathf.Max(1, levels - 1);
	c.segments = Mathf.Max(2, segments - 1);
	c.canopyRadius = canopyRadius * 1.9f;
	c.canopyVariation = canopyVariation * 0.5f;
	return c;
}
```

Same seed, so the branches are the same branches; the blob on each is where its twigs were. The same idea goes one further: `levels = 1` with one blob the size of the whole crown is a 60-triangle tree that is a better stand-in than the generic one, because it keeps this species' proportions.

| ![The full tree: trunk, branches, twigs and 24 leaf blobs](img/lod_full.png) | ![The same tree from the same seed with no twigs and six larger blobs](img/lod_coarse.png) |
|---|---|
| *Full detail: 1,336 triangles.* | *Coarser: the same seed, about 330 triangles. From 150 m the two are the same tree.* |

### Fewer leaves, bigger leaves

The td-grafik talk's rule for foliage applies to every tier: what the eye keeps from a distant crown is its *coverage* and its light, not its leaf count. So when you remove leaves (or blobs) for a lower tier, scale the survivors up so the crown covers the same silhouette. Two cautions from that work: scaling to conserve area exactly comes out too sparse, so overshoot a little; and the order of removal matters, spread it evenly through the crown with no periodicity, or the crown thins on one side. `Coarser()` gets both for free because it removes whole twig groups and re-grows one blob where they were.

### Impostors: a photograph of the tree

Below about 25 pixels the cheapest mesh is no mesh. An **impostor** is a picture of the tree on a quad: two triangles. The old form is the crossed pair of billboards; the modern one is Ryan Brucks's **octahedral impostor** (2018), where you render the tree from a lattice of directions over a hemisphere into one atlas, and at runtime the shader picks the three nearest views and blends them, with the depth of each view stored so they parallax correctly. Unity's SpeedTree and Terrain trees switch to a billboard this way; Amplify Impostors bakes octahedral ones for any mesh. The costs to know about: baking per prototype, alpha-tested pixels that shadow and light like a card, and a lighting model that has to match your mesh tier or the switch flashes. For a low-poly forest with flat colours, the bake is easy and the lighting is only a normal per texel, so impostors suit this style unusually well.

Impostors are the answer to the flyover. Our stand-ins were built for eye level, where the far tier is mostly hidden behind the near one. From the air every tree is visible at once, most of them between 25 and 8 pixels, exactly the impostor's range. Item 27 on the to-do list is to bake them from the Quaternius prototypes.

### Merged canopies, and the painted tier

Step 7's HLOD tier, one mesh of little canopies per chunk, is the third saving, and its real value is in *draw calls* rather than triangles: thousands of instances become one call. Two refinements are open. First, the merged mesh can be built per tier too: eight triangles per tree from 8 pixels down, a single quad per tree below that. Second, the last tier of all is not geometry: below two or three pixels, paint the forest's colour and roughness into the ground's own shading (a canopy mask sampled by the terrain shader), so woods still read from orbit and the transition to the merged mesh is a change of texture, not the arrival of ten thousand things. Humble Abode's pale-mint bug is this tier done by accident: the stand-ins are there, but their colour does not match what the ground behind them says a forest looks like.

### Making the switch invisible

- **Hysteresis.** Switch up at one distance and down at a slightly shorter one, or a tree on the boundary flickers between tiers every frame as the camera breathes.
- **Cross-fade.** A pop is visible; a dithered fade is not. Draw both tiers for a few metres of overlap and discard pixels by a screen-door pattern weighted by the fade, the way `LODGroup`'s cross-fade does. With instancing the fade is one float per instance in a buffer.
- **Match the colour.** A tier switch that changes the average colour by a few percent is visible across a whole forest at once. Bake each tier's colour from the tier above it (the merged canopy's leaf colour comes from the stand-in's top vertex in `BuildHlod()` for this reason).
- **Per camera, not per frame.** A mirror, a map view and a telescope each need their own tiers. `Camera.onPreCull` gives every camera its own sort.
- **Time-slice the sort.** Sorting fifteen thousand trees into tiers each frame is cheap but not free. A chunk's tier only changes when the camera has moved a few metres; sort a few chunks per frame and keep the rest.

### Shadows and colliders have tiers too

A shadow map does not need twigs. Cast shadows from the coarser mesh, and only within the distance where a tree's shadow covers more than a few texels of the cascade; beyond that the ground's ambient occlusion does the same job for nothing. Colliders are the same story one step further: a capsule for the trunk, only near the player, and none for the canopy. Nobody has ever missed a collision with a leaf.

### The Unity toolbox

- **`LODGroup`**: per GameObject, thresholds as a share of screen height, optional cross-fade. Right for hero trees you place by hand; wrong for a forest, because the GameObjects are the cost.
- **`Graphics.RenderMeshInstanced`** with your own tiers, as here. Full control, no GameObjects, a few hundred lines.
- **GPU Resident Drawer** (Unity 6, URP and HDRP): a `BatchRendererGroup` under the renderers you already have, with GPU culling and LOD selection, no 1,023 ceiling, and optional GPU occlusion culling. The right next step if the project moves to a scriptable pipeline; it will not help a built-in-pipeline project.
- **Terrain trees and SpeedTree**: Unity's terrain system draws its own tree prototypes with mesh tiers and a billboard, and handles the switch. It expects a heightmap terrain, which neither a ring nor a sphere is.

### Our opportunities, in order

1. Cast shadows from the stand-in mesh instead of the full one: the shadow list is a fifth of the near tier's draws and most of its triangles.
2. Add the coarser tier between full mesh and stand-in on both worlds; the numbers above say it can start at 155 m.
3. Bake octahedral impostors from the prototypes for the flyover, and cross-fade into them.
4. Paint a canopy layer into Humble Abode's terrain shading, which also fixes the pale mint.
5. Fill the instancing batches (`assumeuniformscaling`) and, on a scriptable pipeline, try the GPU Resident Drawer.

## Step 8: Wind, the cheap way

Jason Weber's 2008 paper simulates trees as chains of rods on angular springs with a semi-implicit solver, collisions included, at about two microseconds per segment. It is beautiful work and it is for one hero tree, not ten thousand. For a forest, the Crysis chapter of *GPU Gems 3* (Sousa, 2007) is still the recipe every engine uses: bend the whole tree in the vertex shader by a curve of its height, so the root is stiff and the crown loose, and add a small high-frequency shiver on the leaves, out of phase per tree so the forest doesn't march. Crysis stores the weights in vertex colours; our mesh builder writes them to the UVs (`uv.x` is 1 on leaves, `uv.y` is height up the tree), so the shader needs nothing else.

```hlsl
// unity/LowPolyTreeWind.shader
void vert(inout appdata_full v)
{
	// Every tree gets its own phase from where it stands, so a forest doesn't sway in step
	float3 origin = mul(unity_ObjectToWorld, float4(0, 0, 0, 1)).xyz;
	float phase = dot(origin.xz, float2(0.37, 0.61));
	float height = saturate(v.texcoord.y);
	float leaf = v.texcoord.x;

	// Main bending: a slow gust, squared height so the trunk hardly moves and the crown does
	float gust = 0.5 + 0.5 * sin(_Time.y * 1.3 + phase);
	float bend = _Wind.w * gust * height * height * _Sway;
	v.vertex.xz += normalize(_Wind.xz + 1e-4) * bend;

	// Detail bending: the leaves shiver, each blob a little out of step with its neighbours
	float shiver = sin(_Time.y * 6 + v.vertex.x * 3 + v.vertex.z * 2 + phase);
	v.vertex.xyz += v.normal * (leaf * _Flutter * _Wind.w * shiver);
}
```

Two cautions. Bending in `xz` stretches the tree slightly; Crysis renormalises the vertex to its original distance from the root, which you should add if the sway is large. And the shadow pass must run the same vertex function (`addshadow` does that for a surface shader), or the shadow stands still while the tree moves. Neither of our worlds has wind switched on yet: Fair Weather is inside a habitat with no weather, and the wild on Humble Abode is still being reviewed. The shader is here for the next step.

## Step 9: Streaming a planet's worth

Fair Weather's trees are baked to a file by the generator, because the ring is 9.4 km round and finite. Humble Abode is a planet, and nothing can be baked. Its wild grows *at runtime*, round the camera, in cells of about 100 m; each cell is filled from its own seed, so it grows the same plants every time you come back, and nothing is stored beyond the cells in reach. The filling is budgeted: so many milliseconds per frame, nearest cells first.

```csharp
// Assets/Scripts/Game/HumbleAbode/WildScatter.cs
var moved = (camLocal - _lastFillFrom).sqrMagnitude > settings.cellSize * settings.cellSize / 16;
if (moved || Time.time >= _nextFill)
{
	_nextFill = Time.time + 1;
	_lastFillFrom = camLocal;
	FindWanted(camLocal);     // a flood fill outwards from the cell under the camera; drops cells out of reach
}

// Fill the nearest missing cells, as many as the frame's budget allows
_clock.Restart();
while (_queue.Count > 0 && _clock.Elapsed.TotalMilliseconds < settings.buildBudgetMs)
{
	var next = _queue[^1];
	_queue.RemoveAt(_queue.Count - 1);
	if (_cells.ContainsKey(next.cell) || !_wanted.Contains(next.cell)) continue;
	_cells[next.cell] = Fill(next.cell);
}
```

Heights come from raycasts against the planet's own collider, not from the terrain's compute shader: the collider is what the player walks on, a raycast is answered at once with no GPU read-back stall, it gives the slope for free, and a hole cut in the collider (a town's own ground) simply grows nothing. A cell whose centre and four corners are all under the sea grows nothing either, which skips most of the planet.

On a sphere, distance culling has a second, better test: the horizon. A cell whose tallest tree is below the curve of the sea from where the camera stands cannot be seen, however close it is:

```csharp
// Assets/Scripts/Game/HumbleAbode/WildScatter.cs
// The sea's curve hides whatever is past the horizon (land above the sea only hides more)
var camHorizon = Mathf.Acos(Mathf.Clamp(_sea / Mathf.Max(camRadius, _sea), -1, 1));
// ...per cell: the tallest thing in the cell against the sea's curve
var top = cell.bounds.max.magnitude;
var topHorizon = Mathf.Acos(Mathf.Clamp(_sea / Mathf.Max(top, _sea), -1, 1));
var apart = Mathf.Acos(Mathf.Clamp(Vector3.Dot(cell.centre.normalized, camDir), -1, 1)) - cell.angularRadius;
if (apart > camHorizon + topHorizon) continue;
```

## Three bugs worth learning from

**The forest that looked like noise.** The first Fair Weather forest was correct by every measure in step 6 except the one that mattered: it had no *pattern*. 20,400 trees on a jittered grid, thinned by land use, and it read as clutter. Halving it to a sparser jittered grid read as sparser clutter. The cause was not density but the absence of the two structures a viewer's eye looks for: stands (nature) and lines (people). Groves and planted rows fixed it at 14,800 trees, more than the halved version had. The lesson: a forest generator's most important parameter is not density but *what the density is a function of*. If it is a function of nothing but noise, no value of it will look right.

**Trees through the walkways.** Fair Weather's ways clear the ground beneath them before the ecology runs, and the trees respected the clearing. Then Majeric found trees growing up through the decks of the raised skywalks. Two causes, both in the clearing, not the planting: raised ways more than 6 m up (station ramps, footbridges) did not clear the ground under them at all, on the reasoning that nothing walks there; and no way cleared beyond its own width, so a tree beside a path had its canopy over the path. Every raised way now clears the ground under it plus 3 m either side for canopies. The lesson: exclusion zones need the size of the thing being excluded, not the thing doing the excluding. A 12 m tree needs a 12 m-aware clearing.

**Colours several shades too dark.** The CC0 trees imported with leaf colours that looked muddy, and no light fixed it, which by our own rules meant the light was not the problem. The material colours in the FBX were linear values, and Unity read them as sRGB display colours, which is the same mistake as forgetting `.linear` in the galaxy tutorial run backwards. `Lift()` converts them back with `.gamma` and raises value and saturation a little to taste. The lesson is the same one every time colour crosses a file boundary: know which space the numbers are in. Green is the colour most sensitive to it, because it is the one your eye is best at.

One more, still open: from a few hundred metres Humble Abode's wild reads pale mint instead of green. The stand-in material was tuned for the hazy inside of the ring, and the planet has a much stronger atmosphere in front of it. It is on the list, with a bigger question behind it, the flyover: our tiers were designed for eye level, and from the air the stand-ins are visibly stand-ins. The answers there are octahedral impostors (Brucks, 2018), a cross-fade between tiers instead of a pop, and painting the forest's colour into the planet's own shading so woods still read from orbit.

## Recap

1. A tree is one recursion. Describe each level with numbers (length ratio, count, angles, curve), and every species is a table.
2. Thickness follows da Vinci: top-down by `ratioPower`, or bottom-up by the pipe model when there are no levels.
3. Skin the skeleton in flat-shaded five-sided tubes with vertex colours. About 1,300 triangles; three quarters of it twigs.
4. Leaves are blobs with pillow normals: an icosahedron per twig, normals pointing away from the crown's centre, a little baked shade underneath.
5. Space colonisation grows a crown to fill a shape you draw. Use it for hero trees; the parametric grower for the forest.
6. One to four meshes per species, plus scale, yaw and tint, is all the variety a forest needs.
7. Placement decides everything. Jittered grid for cheap and regenerable, Poisson disc for even, groves or seeding for patches, geometry for anything people planted. Never uniform random.
8. Draw with instancing from matrices in the world's own frame. Three tiers per camera: full mesh, stand-in, one merged canopy mesh per chunk. Shadows and colliders only near.
9. Wind is two sine terms in the vertex shader, weighted by height and a leaf mask, phased per tree.
10. On a planet, grow cells at runtime from their own seeds, on a budget, and cull by the horizon.

Next projects: take the free doubling of the instancing batch (`assumeuniformscaling`); try Unity 6's GPU Resident Drawer, which does the batching and culling on the GPU with no 1,023 ceiling; and build the flyover tier, impostors or a painted canopy layer, which is item 27 on the to-do list.

## References

- J. Weber and J. Penn, [Creation and Rendering of Realistic Trees](https://dl.acm.org/doi/10.1145/218380.218427), SIGGRAPH 1995. The parametric model; Blender's Sapling and Arbaro implement it.
- A. Runions, B. Lane and P. Prusinkiewicz, [Modeling Trees with a Space Colonization Algorithm](https://algorithmicbotany.org/papers/colonization.egwnp2007.large.pdf), Eurographics Workshop on Natural Phenomena 2007.
- R. Bridson, [Fast Poisson Disk Sampling in Arbitrary Dimensions](https://www.cs.ubc.ca/~rbridson/docs/bridson-siggraph07-poissondisk.pdf), SIGGRAPH 2007 sketches. Mike Bostock's [Visualizing Algorithms](https://bost.ocks.org/mike/algorithms/) animates it.
- O. Deussen, P. Hanrahan, B. Lintermann, R. Měch, M. Pharr and P. Prusinkiewicz, [Realistic Modeling and Rendering of Plant Ecosystems](https://algorithmicbotany.org/papers/ecosys.sig98.pdf), SIGGRAPH 1998. Also B. Lane and P. Prusinkiewicz, [Generating Spatial Distributions for Multilevel Models of Plant Communities](https://algorithmicbotany.org/papers/eco.gi2002.html), Graphics Interface 2002.
- W. Kerr, *Procedural Forest Generation*, 2014 (the seeding algorithm; in the project's Reference folder). Its relatives in the literature: the Bak, Chen and Tang forest-fire model (1990) and seed dispersal kernels (Clark et al., *Seed dispersal near and far*, Ecology 1999).
- P. Prusinkiewicz and A. Lindenmayer, [The Algorithmic Beauty of Plants](http://algorithmicbotany.org/papers/#abop), Springer 1990, free online. L-systems, which this article skips: Charlie Hewitt's 2017 Cambridge dissertation (in the Reference folder) built both an L-system and a Weber and Penn generator and found the parametric one faster to design for and better rated, which is why we use it.
- C. Eloy, [Leonardo's Rule, Self-Similarity and Wind-Induced Stresses in Trees](https://arxiv.org/abs/1105.2591), Physical Review Letters 2011; Y. Minamino and M. Tateno, [Tree Branching: Leonardo da Vinci's Rule versus Biomechanical Models](https://journals.plos.org/plosone/article?id=10.1371/journal.pone.0093535), PLoS ONE 2014.
- T. Sousa, [Vegetation Procedural Animation and Shading in Crysis](https://developer.nvidia.com/gpugems/gpugems3/part-iii-rendering/chapter-16-vegetation-procedural-animation-and-shading-crysis), GPU Gems 3 chapter 16, 2007. J. P. Weber, *Fast Simulation of Realistic Trees*, IEEE CG&A 2008 (in the Reference folder): the springs-and-solver approach for a hero tree.
- R. Brucks, [Octahedral Impostors](https://shaderbits.com/blog/octahedral-impostors), 2018; [Amplify Impostors](https://amplify.pt/unity/amplify-impostors/) for Unity.
- Unity: [Graphics.RenderMeshInstanced](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Graphics.RenderMeshInstanced.html), [GPU instancing](https://docs.unity3d.com/6000.0/Documentation/Manual/GPUInstancing.html), [GPU Resident Drawer](https://docs.unity3d.com/6000.0/Documentation/Manual/urp/gpu-resident-drawer.html), [BatchRendererGroup](https://docs.unity3d.com/6000.0/Documentation/Manual/batch-renderer-group.html).
- Art: [Quaternius](https://quaternius.com) (check the licence per pack: newer packs use the Quaternius Asset License rather than CC0) and [Kenney's Nature Kit](https://kenney.nl/assets/nature-kit) (CC0), for the look the generated trees are matched to. F. Okura, [3D modeling and reconstruction of plants and trees: a cross-cutting review](https://pmc.ncbi.nlm.nih.gov/articles/PMC8987840/), Breeding Science 2022, surveys the field.

---

*Written by Majeric with Claude. Built on [Sebastian Lague's Solar System](https://github.com/SebLague/Solar-System). The tree grower, space colonisation and placement code in `unity/` are the tutorial's companions, written for it and type-checked against the project; the excerpts from `Assets/` are the game's own. The step images were captured from the HTML version's demos; the hero and the farmland photograph are renders from the game.*
