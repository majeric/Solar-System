using System.Collections.Generic;

namespace GeometryNodes.Editor
{
	public static partial class NodeReference
	{
		/// One-liners for node classes with no /// comment of their own. A comment above the class wins over these, so
		/// when a node gains one its line here can go.
		private static readonly Dictionary<string, string> Descriptions = new()
		{
			["Attribute/Remove Named Attribute"] = "Removes the attribute with this name from every domain of the geometry (mesh, points, curves, instances).",
			["Curve/Curve Line"] = "A straight curve from Start to End, with Resolution evenly spaced points.",
			["Curve/Curve Spiral"] = "A spiral rising up Y: Rotations turns from Start Radius to End Radius over Height; Reverse turns it the other way.",
			["Curve/Curve to Points"] = "Points along each curve (Count per spline, one every Length, or the curve's own points), with each point's tangent, normal and rotation as outputs.",
			["Curve/Resample Curve"] = "Rebuilds each spline with Count evenly spaced points (or one every Length), blending the point attributes between the old points.",
			["Curve/Set Curve Radius"] = "Sets the `radius` attribute of the selected curve points (Curve to Mesh scales its profile by it).",
			["Geometry/Bounding Box"] = "The geometry's axis-aligned bounds, as a box mesh and as its Min and Max corners.",
			["Geometry/Box Collider"] = "Adds a box collider fitted to the geometry's bounds (grown by Padding on each side); the visible geometry passes through unchanged.",
			["Geometry/Capsule Collider"] = "Adds a capsule collider along X, Y or Z, fitted to the bounds or sized by Radius and Height; the visible geometry passes through unchanged.",
			["Geometry/Convex Mesh Collider"] = "Adds a convex mesh collider made from the geometry; the visible geometry passes through unchanged.",
			["Geometry/Join Geometry"] = "Joins up to eight geometries into one (a ninth link connects nothing: chain two Joins).",
			["Geometry/Merge by Distance"] = "Welds selected mesh or cloud points closer than Distance into one.",
			["Geometry/Mesh Collider"] = "Adds a mesh collider made from the geometry, convex or not; the visible geometry passes through unchanged.",
			["Geometry/Non-convex Mesh Collider"] = "Adds a non-convex mesh collider made from the geometry; the visible geometry passes through unchanged.",
			["Geometry/Separate Geometry"] = "Splits the geometry by a selection on the chosen domain: what is selected, and the rest (Inverted).",
			["Geometry/Sphere Collider"] = "Adds a sphere collider fitted round the bounds or of a set Radius, plus Padding; the visible geometry passes through unchanged.",
			["Geometry/Terrain Collider"] = "Adds a terrain collider for a TerrainData asset at Position; the visible geometry passes through unchanged.",
			["Geometry/Transform"] = "Moves, rotates (Euler degrees) and scales the whole geometry.",
			["Group/Group Output"] = "The graph's result: what is linked into Geometry is what the graph makes, and the graph's other outputs (side panel) become inputs here.",
			["Input/Boolean"] = "A constant true or false.",
			["Input/Color"] = "A constant colour.",
			["Input/Domain Size"] = "How many points, faces, splines and instances the geometry has.",
			["Input/Index"] = "Each element's index on the domain it is read on (a field).",
			["Input/Integer"] = "A constant whole number.",
			["Input/Named Attribute"] = "Reads an attribute by name as a field of the chosen type, and whether it exists on the domain read.",
			["Input/Noise Texture"] = "Fractal noise as a field: Fac (0 to 1) and a colour, sampled at the elements' positions unless Vector is linked.",
			["Input/Normal"] = "Each element's normal (a field).",
			["Input/Position"] = "Each element's position (a field).",
			["Input/String"] = "A constant piece of text.",
			["Input/Value"] = "A constant number.",
			["Input/Vector"] = "A constant vector. Linking one into Instance on Points' Rotation stops it using the points' own rotations.",
			["Mesh/Cone"] = "A cone or truncated cone standing on Y, Depth tall and centred, with selections of its top, side and bottom faces.",
			["Mesh/Cube"] = "A box of the given Size, centred on the origin.",
			["Mesh/Cylinder"] = "A cylinder standing on Y, Depth tall and centred, with selections of its top, side and bottom faces.",
			["Mesh/Flip Faces"] = "Reverses the winding of the selected faces, so they face the other way.",
			["Mesh/Ico Sphere"] = "A sphere of triangles, refined Subdivisions times (0 to 6).",
			["Mesh/Inset Faces"] = "Insets each selected face by Thickness (and moves it out by Depth), ringing it with new faces; Top selects the inset faces.",
			["Mesh/Mesh to Points"] = "A point cloud at the mesh's vertices or face centres, carrying their attributes, normals and rotations.",
			["Mesh/Set Material"] = "Sets the material index (face attribute `material`) of the selected faces; the renderer's materials list maps indices to materials.",
			["Mesh/Subdivide Mesh"] = "Splits every face into smaller ones, Level times (0 to 6), without smoothing.",
			["Mesh/Triangulate"] = "Splits every polygon into triangles.",
			["Mesh/UV Sphere"] = "A sphere of Segments around and Rings from pole to pole.",
			["Point/Distribute Points on Faces"] = "Scatters points over the selected faces: Random (Density per square metre) or Poisson Disk (Density Max candidates thinned to Distance Min apart). Points carry their face's attributes, normal and rotation.",
			["Utility/Boolean Math"] = "Logic on two true/false fields: And, Or, Not, Not And, Nor, Xor.",
			["Utility/Clamp"] = "Keeps a value between Min and Max.",
			["Utility/Combine XYZ"] = "Makes a vector from three numbers.",
			["Utility/Compare"] = "Compares A with B (less, greater, equal within Epsilon...) as a true/false field.",
			["Utility/Float to Integer"] = "Turns a number into a whole number by rounding, floor, ceiling or truncation.",
			["Utility/Map Range"] = "Maps a value from one range to another, clamped to the new range when Clamp is on.",
			["Utility/Math"] = "Arithmetic and functions on numbers (add, multiply, power, minimum, modulo, sine...), per element when the inputs are fields.",
			["Utility/Separate XYZ"] = "Splits a vector into its X, Y and Z.",
			["Utility/Vector Math"] = "Arithmetic on vectors (add, cross and dot products, length, normalise, distance...): vector results in Vector, numbers in Value.",
			["Utility/Vector Rotate"] = "Rotates a vector about an axis through Center by Angle degrees.",
		};
	}
}
