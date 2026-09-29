"""Four-station ship, step 1: Lague's hull plus three tail variants with the iris door (Blender build script).

Run inside Blender (5.2). Appends the parts of Sebastian Lague's Spaceship.blend (never modified or saved over),
inventories them, adds a new tail (transom / dorsal housing / cone) with the iris door, the stowed gangplank housing,
hardpoint empties and placeholder modules, in three variants, renders them and saves the working file as
ShipStations.blend in this folder.

Lague's axes: -Y is the nose, +Y the tail, +Z up, X across; metres. The ship origin is between the skids at ground
level. The iris and everything new is built in that frame.
"""
import bpy, bmesh, math, os, json
from mathutils import Vector, Matrix

SRC = r"D:\Github\Majeric-Solar-System\Assets\Graphics\Models\Spaceship.blend"
HERE = r"D:\Github\Majeric-Solar-System\Assets\Graphics\Models\Ship\Editor~"
WORK = os.path.join(HERE, "ShipStations.blend")
RENDER_DIR = r"C:\Users\JEREMY~1\AppData\Local\Temp\claude\D--Github-Majeric-Solar-System\f1ee83f0-0c80-4615-9286-2887413057fd\scratchpad\ship"

# ---------------------------------------------------------------- iris door
# Step 1b: sized for the astronaut capsule (2 m tall, 0.5 m radius, cannot crouch). A 1.6 m door could not pass it.
FLOOR_Z = 3.83          # top of Lague's cabin floor
APERTURE = 1.3          # radius: 2.6 m clear opening, its bottom at floor level
PIVOT_R = 1.45          # blade pivots sit on this ring
BLADE_W_IN = 0.12       # blade plate width inside the pivot circle (open state: inner edge at PIVOT_R - this >= APERTURE)
BLADE_W_OUT = 0.45      # and outside it (open state: outer edge at PIVOT_R + this < RING_R)
RING_R = 1.96           # housing outer radius: the smallest check_iris() passes for this aperture (12 blades)
BLADES = 12
BLADE_T = 0.02          # plate thickness; blades stack along the door normal
BLADE_STEP = 0.03
OPEN_ANGLE = math.pi / 3   # rotation about the pivot from closed to fully open (derived: the blade's arc circle
                           # has radius PIVOT_R and passes through pivot and centre; 60 degrees swings it onto the ring)
IRIS_Z = FLOOR_Z + APERTURE   # door centre: the aperture's lowest point is at floor level
THRESH_Z = FLOOR_Z + 0.15     # flat threshold chord across the bottom of the circle: 1.23 m wide, a 0.15 m step,
                              # 2.45 m clear above it
RING_DEPTH = 0.04 + BLADES * BLADE_STEP + 0.06

# ---------------------------------------------------------------- gangplank
PLANK_W = 1.2
PLANK_SECTIONS = 4      # telescoping, each stacked 8 cm under the one before
PLANK_SECTION_L = 2.9
PLANK_OVERLAP = 0.3     # extended length = 2.9 + 3 * 2.6 = 10.7 m; stowed they nest in the pod under the threshold
PLANK_MAX_DEG = 30.0

# Tail outline of Lague's hull skin at y = 6.34 (from the Hull mesh), (x, z), counter-clockwise seen from behind
TAIL_OUTLINE = [(0, 3.61), (2.35, 3.61), (2.85, 4.19), (3.41, 6.81), (2.39, 8.57), (0, 9.4),
                (-2.39, 8.57), (-3.41, 6.81), (-2.85, 4.19), (-2.35, 3.61)]
TAIL_Y = 6.36           # where the hull skin ends

# Lague's material names (appended with the model); new hardware reuses them
M_HULL, M_DARK, M_BLACK, M_THRUSTER, M_SUPPORT, M_TANKS, M_STRAPS = "Hull", "Dark", "Black", "Thruster", "Hull Support", "Tanks", "Straps"

VARIANTS = {
    # name: (tail style, iris open fraction for the render, one-line description)
    "A": ("transom", 0.0, "flat transom kept; iris low centre; tanks stand either side above it; one engine bell top centre"),
    "B": ("dorsal", 0.5, "flat transom; iris low centre; tanks lie inside a raised dorsal housing; two engine bells flank the door"),
    "C": ("cone", 0.0, "tapered tail cone (+1.9 m); iris in the cone's end face; tanks lie along the cone's flanks; one bell above the door"),
    # step 1c, Majeric's picks: B's dorsal housing and tanks, the 2.6 m iris in the flat transom, no bells, and the
    # gangplank stowed under the belly (slides aft, lifts on rails to the threshold, hinges down)
    "D": ("dorsal_belly", 0.0, "flat transom with the 2.6 m iris; tanks inside the dorsal housing; plank stowed under the belly"),
}


# ---------------------------------------------------------------- load and inventory
def fresh_scene():
    bpy.ops.wm.read_homefile(use_empty=True)
    sc = bpy.context.scene
    sc.unit_settings.system = 'METRIC'
    sc.unit_settings.scale_length = 1.0
    return sc


def append_lague():
    """Append every object of Spaceship.blend into a 'Lague' collection (a copy; the source file is untouched)."""
    with bpy.data.libraries.load(SRC, link=False) as (src, dst):
        dst.objects = list(src.objects)
    col = bpy.data.collections.new("Lague")
    bpy.context.scene.collection.children.link(col)
    for ob in dst.objects:
        if ob is not None:
            col.objects.link(ob)
    # reference cylinder and collider mesh: not part of the ship
    for n in ("Player Height", "Collider Lander"):
        ob = bpy.data.objects.get(n)
        if ob:
            ob.hide_render = ob.hide_viewport = True
    return col


def inventory(col):
    """Object-level inventory: name, type, parent, world bounds, faces, materials, modifiers."""
    bpy.context.view_layer.update()
    rows = []
    for ob in sorted(col.objects, key=lambda o: o.name):
        r = {"name": ob.name, "type": ob.type, "parent": ob.parent.name if ob.parent else None,
             "loc": [round(v, 3) for v in ob.matrix_world.translation]}
        if ob.type == 'MESH':
            pts = [ob.matrix_world @ Vector(c) for c in ob.bound_box]
            r.update({"min": [round(min(p[i] for p in pts), 2) for i in range(3)],
                      "max": [round(max(p[i] for p in pts), 2) for i in range(3)],
                      "faces": len(ob.data.polygons), "verts": len(ob.data.vertices),
                      "mats": [m.name for m in ob.data.materials if m], "mods": [m.type for m in ob.modifiers],
                      "mesh": ob.data.name})
        rows.append(r)
    return rows


# ---------------------------------------------------------------- mesh helpers
def mat(name):
    m = bpy.data.materials.get(name)
    if m is None:
        m = bpy.data.materials.new(name)
    return m


class Builder:
    def __init__(self, name, mats):
        self.name, self.bm = name, bmesh.new()
        self.mats = list(mats)

    def mi(self, m):
        return self.mats.index(m)

    def face(self, verts, m):
        f = self.bm.faces.new(verts)
        f.material_index = self.mi(m)
        return f

    def box(self, c, size, m, axes=None):
        axes = axes or (Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1)))
        hx, hy, hz = (s / 2 for s in size)
        vs = []
        for sz in (-1, 1):
            for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                vs.append(self.bm.verts.new(Vector(c) + axes[0] * (sx * hx) + axes[1] * (sy * hy) + axes[2] * (sz * hz)))
        for q in ((0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)):
            self.face([vs[i] for i in q], m)

    def cone(self, base, axis, r0, r1, h, sides, m, cap0=True, cap1=True, m_cap=None):
        axis = Vector(axis).normalized()
        t = axis.orthogonal().normalized()
        b = axis.cross(t)
        ring0, ring1 = [], []
        for k in range(sides):
            a = 2 * math.pi * k / sides
            d = t * math.cos(a) + b * math.sin(a)
            ring0.append(self.bm.verts.new(Vector(base) + d * r0))
            ring1.append(self.bm.verts.new(Vector(base) + axis * h + d * r1))
        for k in range(sides):
            self.face((ring0[k], ring0[(k + 1) % sides], ring1[(k + 1) % sides], ring1[k]), m)
        if cap1:
            self.face(ring1, m_cap or m)
        if cap0:
            self.face(list(reversed(ring0)), m_cap or m)

    def capsule(self, c, axis, r, length, sides, m):
        """Cylinder with low-poly domed ends (a tank)."""
        axis = Vector(axis).normalized()
        c = Vector(c)
        body = length - 2 * r * 0.6
        self.cone(c - axis * body / 2, axis, r, r, body, sides, m, cap0=False, cap1=False)
        for sgn in (1, -1):
            base = c + axis * sgn * body / 2
            self.cone(base, axis * sgn, r, r * 0.6, r * 0.45, sides, m, cap0=False, cap1=False)
            self.cone(base + axis * sgn * r * 0.45, axis * sgn, r * 0.6, 0.001, r * 0.15, sides, m, cap0=False, cap1=True)

    def loft_rings(self, ring_a, ring_b, m, closed=True):
        """Quads between two vert rings of equal length."""
        n = len(ring_a)
        for i in range(n if closed else n - 1):
            self.face((ring_a[i], ring_a[(i + 1) % n], ring_b[(i + 1) % n], ring_b[i]), m)

    def finish(self, collection, parent=None, smooth=False):
        bmesh.ops.remove_doubles(self.bm, verts=self.bm.verts[:], dist=1e-5)
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces[:])
        for f in self.bm.faces:
            f.smooth = smooth
        me = bpy.data.meshes.new(self.name)
        self.bm.to_mesh(me)
        self.bm.free()
        for m in self.mats:
            me.materials.append(mat(m))
        ob = bpy.data.objects.new(self.name, me)
        collection.objects.link(ob)
        if parent:
            ob.parent = parent
        return ob


def ray_poly(origin, ang, poly):
    """Distance along the ray from origin at angle ang to the (star-shaped) polygon's boundary."""
    ox, oy = origin
    dx, dy = math.cos(ang), math.sin(ang)
    best = None
    n = len(poly)
    for i in range(n):
        (ax, ay), (bx, by) = poly[i], poly[(i + 1) % n]
        ex, ey = bx - ax, by - ay
        den = dx * ey - dy * ex
        if abs(den) < 1e-9:
            continue
        t = ((ax - ox) * ey - (ay - oy) * ex) / den
        u = ((ax - ox) * dy - (ay - oy) * dx) / den
        if t > 0 and -1e-9 <= u <= 1 + 1e-9:
            best = t if best is None else min(best, t)
    return best


def outline_angles(centre, polys, n_uniform=28):
    angs = {round(2 * math.pi * k / n_uniform, 6) for k in range(n_uniform)}
    for poly in polys:
        for x, z in poly:
            angs.add(round(math.atan2(z - centre[1], x - centre[0]) % (2 * math.pi), 6))
    return sorted(angs)


def plate_with_hole(b, poly, y0, y1, hole_c, hole_r, angs, m_out, m_in, m_rim):
    """A plate in the plane of x/z between y0 and y1, outline poly, with a circular hole. Returns the outer vert rings
    at y0 and y1 for lofting."""
    def ring(y, rad_fn):
        return [b.bm.verts.new(Vector((hole_c[0] + rad_fn(a) * math.cos(a), y, hole_c[1] + rad_fn(a) * math.sin(a)))) for a in angs]
    outer0, outer1 = ring(y0, lambda a: ray_poly(hole_c, a, poly)), ring(y1, lambda a: ray_poly(hole_c, a, poly))
    inner0, inner1 = ring(y0, lambda a: hole_r), ring(y1, lambda a: hole_r)
    b.loft_rings(outer1, inner1, m_out)      # back face (tail side)
    b.loft_rings(inner0, outer0, m_in)       # cabin face
    b.loft_rings(outer0, outer1, m_rim)      # rim
    b.loft_rings(inner1, inner0, m_rim)      # hole wall
    return outer0, outer1


# ---------------------------------------------------------------- iris
def blade_poly_closed(k, overshoot=math.radians(25), behind=math.radians(8), steps=8, lip=0.0):
    """Blade k's plate outline in the closed state, in door-plane 2D coordinates (u, v) about the door centre.
    The plate is a band from PIVOT_R - BLADE_W_IN to PIVOT_R + BLADE_W_OUT along a circle of radius PIVOT_R through
    the pivot and the door centre. Outer arc first, then the inner (leading) arc reversed; lip moves the inner arc."""
    phi = 2 * math.pi * k / BLADES
    C = (PIVOT_R * math.cos(phi - math.pi / 3), PIVOT_R * math.sin(phi - math.pi / 3))
    a0, a1 = phi + math.pi / 3 - behind, phi + 2 * math.pi / 3 + overshoot
    pts = []
    for r in (PIVOT_R + BLADE_W_OUT, PIVOT_R - BLADE_W_IN + lip):
        rng = [a0 + (a1 - a0) * i / steps for i in range(steps + 1)]
        if r < PIVOT_R:
            rng.reverse()
        pts += [(C[0] + r * math.cos(a), C[1] + r * math.sin(a)) for a in rng]
    return pts


def blade_pivot(k):
    phi = 2 * math.pi * k / BLADES
    return (PIVOT_R * math.cos(phi), PIVOT_R * math.sin(phi))


def rot2(p, c, ang):
    x, y = p[0] - c[0], p[1] - c[1]
    ca, sa = math.cos(ang), math.sin(ang)
    return (c[0] + x * ca - y * sa, c[1] + x * sa + y * ca)


def point_in_poly(p, poly):
    x, y = p
    inside = False
    n = len(poly)
    for i in range(n):
        (x0, y0), (x1, y1) = poly[i], poly[(i + 1) % n]
        if (y0 > y) != (y1 > y):
            xi = x0 + (y - y0) * (x1 - x0) / (y1 - y0)
            if xi > x:
                inside = not inside
    return inside


def check_iris():
    """Numerical check: closed blades cover the aperture; open blades clear it and stay inside the ring."""
    polys = [blade_poly_closed(k) for k in range(BLADES)]
    pivots = [blade_pivot(k) for k in range(BLADES)]
    uncovered, inside_open, outside_ring = 0, 0, 0
    n = 0
    for i in range(-40, 41):
        for j in range(-40, 41):
            p = (i / 40 * APERTURE, j / 40 * APERTURE)
            if math.hypot(*p) > APERTURE * 0.99:
                continue
            n += 1
            if not any(point_in_poly(p, poly) for poly in polys):
                uncovered += 1
    for poly, pv in zip(polys, pivots):
        for q in poly:
            r = math.hypot(*rot2(q, pv, -OPEN_ANGLE))
            inside_open += r < APERTURE
            outside_ring += r > RING_R
    return {"samples": n, "uncovered_closed": uncovered, "open_verts_in_aperture": inside_open, "open_verts_outside_ring": outside_ring}


def build_iris(col, parent, door_y, centre, open_fraction, tag):
    """Iris ring housing plus BLADES blade meshes on pivot empties, door plane y = door_y facing +y (out of the tail).
    Returns the list of pivot empties. The door-plane 2D (u, v) maps to world (x, z): rotating a pivot empty by
    rotation_euler.y = +ang is a CW turn of ang in (u, v), so open = rotation_euler.y = +OPEN_ANGLE * fraction."""
    cx, cz = centre
    # housing: a closed annular drum (back annulus, rim wall, front annulus); the blades live inside it. Its lower
    # part hangs below the hull's bottom edge and doubles as the chin the gangplank pod runs through.
    ring = Builder(f"IrisRing_{tag}", [M_HULL, M_BLACK, M_DARK])
    y_rim0, y_rim1 = door_y + 0.005, door_y + RING_DEPTH
    segs = 36
    def ring_v(y, r):
        return [ring.bm.verts.new(Vector((cx + r * math.cos(2 * math.pi * i / segs), y, cz + r * math.sin(2 * math.pi * i / segs)))) for i in range(segs)]
    o0, o1 = ring_v(y_rim0, RING_R), ring_v(y_rim1, RING_R)
    i1, i0 = ring_v(y_rim1, APERTURE), ring_v(y_rim1 - 0.06, APERTURE)
    o1b = ring_v(y_rim1 - 0.06, RING_R)
    ib0 = ring_v(y_rim0, APERTURE)
    ring.loft_rings(o1, o0, M_HULL)          # rim wall outside
    ring.loft_rings(i1, o1, M_HULL)          # front annulus
    ring.loft_rings(i0, i1, M_BLACK)         # aperture lip
    ring.loft_rings(o1b, i0, M_DARK)         # inner face of the front annulus (seen through the door when open)
    ring.loft_rings(o0, ib0, M_DARK)         # back annulus (against the tail plate; closes the chin)
    ring_ob = ring.finish(col, parent)
    # pivot pins on the outer face, so the mechanism reads
    pins = Builder(f"IrisPins_{tag}", [M_DARK])
    for k in range(BLADES):
        pu, pv = blade_pivot(k)
        pins.cone((cx + pu, y_rim1, cz + pv), (0, 1, 0), 0.05, 0.05, 0.03, 8, M_DARK)
    pins.finish(col, parent)
    pivots = []
    for k in range(BLADES):
        pu, pv = blade_pivot(k)
        emp = bpy.data.objects.new(f"IrisPivot_{tag}_{k}", None)
        emp.empty_display_type = 'PLAIN_AXES'
        emp.empty_display_size = 0.15
        col.objects.link(emp)
        emp.parent = parent
        y = door_y + 0.02 + k * BLADE_STEP
        emp.location = (cx + pu, y, cz + pv)
        b = Builder(f"IrisBlade_{tag}_{k}", [M_DARK, M_BLACK])
        poly = blade_poly_closed(k)
        n = len(poly) // 2                   # outer arc first, then the inner (leading) arc reversed
        outer, inner = poly[:n], poly[n:]
        lip = blade_poly_closed(k, lip=0.07)[n:]   # a line 7 cm inside the leading edge
        front_o = [b.bm.verts.new(Vector((u - pu, BLADE_T, v - pv))) for u, v in outer]
        front_l = [b.bm.verts.new(Vector((u - pu, BLADE_T, v - pv))) for u, v in lip]
        front_i = [b.bm.verts.new(Vector((u - pu, BLADE_T, v - pv))) for u, v in inner]
        back = [b.bm.verts.new(Vector((u - pu, 0.0, v - pv))) for u, v in poly]
        b.face(front_o + front_l, M_DARK)
        b.face(list(reversed(front_l)) + front_i, M_BLACK)   # the leading-edge lip: the spiral you see when closed
        b.face(list(reversed(back)), M_DARK)
        b.loft_rings(back, front_o + front_i, M_BLACK)
        blade = b.finish(col, emp)
        blade.location = (0, 0, 0)
        emp.rotation_euler = (0, OPEN_ANGLE * open_fraction, 0)
        pivots.append(emp)
    return pivots


# ---------------------------------------------------------------- tails
def transom_plate(col, parent, tag, y0=TAIL_Y, y1=TAIL_Y + 0.3):
    b = Builder(f"Transom_{tag}", [M_HULL, "Inner Hull", M_DARK])
    angs = outline_angles((0, IRIS_Z), [TAIL_OUTLINE])
    plate_with_hole(b, TAIL_OUTLINE, y0, y1, (0, IRIS_Z), APERTURE, angs, M_HULL, "Inner Hull", M_DARK)
    return b.finish(col, parent), y1


def cone_tail(col, parent, tag, length=1.9, sx=0.75, sz=0.85):
    """Tapered collar from the hull's end outline to a smaller end face carrying the iris."""
    end = [(x * sx, TAIL_OUTLINE[0][1] + (z - TAIL_OUTLINE[0][1]) * sz) for x, z in TAIL_OUTLINE]
    y_end = TAIL_Y + length
    b = Builder(f"Cone_{tag}", [M_HULL, "Inner Hull", M_DARK])
    angs = outline_angles((0, IRIS_Z), [TAIL_OUTLINE, end])
    # end face plate with the hole, 0.25 thick
    outer0, outer1 = plate_with_hole(b, end, y_end - 0.25, y_end, (0, IRIS_Z), APERTURE, angs, M_HULL, "Inner Hull", M_DARK)
    # the collar skin from the hull end to the end plate's cabin-side ring, double-sided (outer + inner skin)
    base = [b.bm.verts.new(Vector((ray_poly((0, IRIS_Z), a, TAIL_OUTLINE) * math.cos(a), TAIL_Y, IRIS_Z + ray_poly((0, IRIS_Z), a, TAIL_OUTLINE) * math.sin(a)))) for a in angs]
    b.loft_rings(base, outer0, M_HULL)
    inner_base = [b.bm.verts.new(Vector((v.co.x * 0.94, TAIL_Y, IRIS_Z + (v.co.z - IRIS_Z) * 0.94))) for v in base]
    inner_end = [b.bm.verts.new(Vector((v.co.x * 0.94, v.co.y, IRIS_Z + (v.co.z - IRIS_Z) * 0.94))) for v in outer0]
    b.loft_rings(inner_end, inner_base, "Inner Hull")
    b.loft_rings(inner_base, base, M_DARK)   # front rim, hidden against the hull
    return b.finish(col, parent), y_end, end


def dorsal_housing(col, parent, tag):
    """Hexagonal-section shroud on the tail roof, open at the back, for the tanks lying inside."""
    sec = [(-2.0, 8.2), (2.0, 8.2), (2.5, 9.3), (1.5, 10.4), (-1.5, 10.4), (-2.5, 9.3)]
    y0, y1 = 3.6, 7.9
    b = Builder(f"Dorsal_{tag}", [M_HULL, M_DARK, M_BLACK])
    def ring(y, s=1.0, dz=0.0):
        return [b.bm.verts.new(Vector((x * s, y, 9.3 + (z - 9.3) * s + dz))) for x, z in sec]
    front, r0, r1 = ring(y0, 0.55, -0.35), ring(y0 + 1.2), ring(y1)
    b.loft_rings(r0, front, M_HULL)
    b.face(list(reversed(front)), M_HULL)
    b.loft_rings(r1, r0, M_HULL)
    inner1 = ring(y1, 0.88)
    inner0 = ring(y0 + 1.2, 0.88)
    b.loft_rings(r1, inner1, M_DARK)        # back rim
    b.loft_rings(inner1, inner0, M_BLACK)   # inside walls
    b.face(inner0, M_BLACK)                 # inner front wall
    return b.finish(col, parent)


def gangplank(col, parent, tag, door_y):
    """Threshold pod inside the door (the flat sill), a porch outside the ring, and the telescoping plank hinged at
    the porch's rear edge. The pod stops short of the blade plane and the porch starts beyond it, so the blades sweep
    the whole disc; with the door open there is a 0.5 m slot at floor level between them (too narrow to matter to
    the capsule). Returns the plank pivot empty and the section objects."""
    porch_y0 = door_y + RING_DEPTH + 0.01
    porch_y1 = porch_y0 + 0.5
    b = Builder(f"PlankPod_{tag}", [M_DARK, M_SUPPORT, M_HULL])
    # pod: under the threshold, from the cabin floor's end through the cone to just inside the door plane
    b.box((0, (door_y - 3.0 + door_y - 0.01) / 2, (3.5 + THRESH_Z) / 2), (1.5, 3.0 - 0.01, THRESH_Z - 3.5), M_DARK)
    b.box((0, (door_y - 3.0 + door_y - 0.01) / 2, THRESH_Z + 0.005), (1.3, 3.0 - 0.01, 0.01), M_SUPPORT)   # tread
    # porch outside the ring, same top height, with the plank's hinge bracket at its rear edge
    b.box((0, (porch_y0 + porch_y1) / 2, (3.5 + THRESH_Z) / 2), (1.5, porch_y1 - porch_y0, THRESH_Z - 3.5), M_DARK)
    b.box((0, (porch_y0 + porch_y1) / 2, THRESH_Z + 0.005), (1.3, porch_y1 - porch_y0, 0.01), M_SUPPORT)
    for sgn in (1, -1):
        b.cone((sgn * 0.7, porch_y1, THRESH_Z - 0.12), (1, 0, 0), 0.1, 0.1, 0.06 * sgn, 10, M_SUPPORT)
    b.finish(col, parent)
    pivot = bpy.data.objects.new(f"PlankPivot_{tag}", None)
    pivot.empty_display_type = 'ARROWS'
    pivot.empty_display_size = 0.5
    col.objects.link(pivot)
    pivot.parent = parent
    pivot.location = (0, porch_y1, THRESH_Z - 0.12)   # hinge axis along X; the root section's top is 4 cm under the sill
    return pivot, plank_sections(col, pivot, tag)


def plank_sections(col, pivot, tag):
    sections = []
    for k in range(PLANK_SECTIONS):
        s = Builder(f"Plank_{tag}_{k}", [M_SUPPORT, M_DARK, M_HULL])
        z_top = 0.08 - 0.08 * k
        s.box((0, PLANK_SECTION_L / 2, z_top - 0.04), (PLANK_W, PLANK_SECTION_L, 0.08), M_SUPPORT)
        for sgn in (1, -1):   # kick rails along both edges
            s.box((sgn * (PLANK_W / 2 - 0.04), PLANK_SECTION_L / 2, z_top + 0.06), (0.08, PLANK_SECTION_L, 0.12), M_DARK)
        if k == PLANK_SECTIONS - 1:   # hinged toe piece at the foot
            s.box((0, PLANK_SECTION_L + 0.2, z_top - 0.03), (PLANK_W, 0.4, 0.06), M_HULL)
        sections.append(s.finish(col, pivot))
    return sections


def gangplank_belly(col, parent, tag, door_y):
    """Step 1c: the plank stows under the belly, forward of the door, in an open-bottomed recess between two cheeks
    (tread 0.56 m below the hull so the stack passes under the ring's chin). To deploy it slides aft clear of the
    ship, a cradle lifts its root 0.89 m on two rails at the chin's back to the threshold, and it hinges down and
    telescopes. Threshold plate only inside the door: nothing intrudes into the cabin."""
    recess_y0, recess_y1 = door_y - 3.3, door_y
    zb, zt = 2.68, 3.61
    b = Builder(f"PlankRecess_{tag}", [M_DARK, M_SUPPORT, M_HULL])
    for sgn in (1, -1):   # cheeks
        b.box((sgn * 0.82, (recess_y0 + recess_y1) / 2, (zb + zt) / 2), (0.12, recess_y1 - recess_y0, zt - zb), M_DARK)
    b.box((0, recess_y0 + 0.06, (zb + zt) / 2), (1.76, 0.12, zt - zb), M_DARK)   # front cap
    # threshold plate inside the door (fills the circle segment under the chord) and a thin porch lip outside the ring
    b.box((0, door_y - 0.15, (FLOOR_Z + THRESH_Z) / 2), (1.3, 0.28, THRESH_Z - FLOOR_Z), M_DARK)
    b.box((0, door_y - 0.15, THRESH_Z + 0.005), (1.24, 0.28, 0.01), M_SUPPORT)
    porch_y0 = door_y + RING_DEPTH + 0.01
    b.box((0, porch_y0 + 0.08, THRESH_Z - 0.1), (1.5, 0.16, 0.2), M_DARK)
    b.box((0, porch_y0 + 0.08, THRESH_Z + 0.005), (1.3, 0.16, 0.01), M_SUPPORT)
    # lift rails on the chin's back, and a crossbar
    rail_y = door_y + 0.9
    for sgn in (1, -1):
        b.box((sgn * 0.78, rail_y, (2.9 + 4.05) / 2), (0.1, 0.1, 4.05 - 2.9), M_SUPPORT)
    b.box((0, rail_y, 4.05), (1.66, 0.1, 0.1), M_SUPPORT)
    b.finish(col, parent)
    pivot = bpy.data.objects.new(f"PlankPivot_{tag}", None)
    pivot.empty_display_type = 'ARROWS'
    pivot.empty_display_size = 0.5
    col.objects.link(pivot)
    pivot.parent = parent
    pivot["dep"] = [0.0, rail_y, THRESH_Z - 0.12]        # deployed: hinge at the rails, tread 4 cm under the sill
    pivot["stow"] = [0.0, door_y - 0.05, zb + 0.29]      # stowed: root just inside the transom line, tread at 3.05
    pivot.location = pivot["dep"]
    c = Builder(f"PlankCradle_{tag}", [M_DARK])
    c.box((0, 0, -0.01), (1.5, 0.3, 0.14), M_DARK)
    cradle = c.finish(col, parent)
    cradle.location = pivot["dep"]
    return pivot, plank_sections(col, pivot, tag)


def set_plank(name, extension, angle_deg, stowed=False):
    """extension: metres beyond the hinge (2.9 .. 10.7); angle: down from the ship's floor plane. A pivot with a
    'stow' location (the belly version) keeps its sections visible when stowed, nested forward of the pivot."""
    pivot = bpy.data.objects[f"PlankPivot_{name}"]
    belly = "stow" in pivot.keys()
    pivot.rotation_euler = (-math.radians(angle_deg), 0, 0)
    per = (extension - PLANK_SECTION_L) / (PLANK_SECTIONS - 1) if PLANK_SECTIONS > 1 else 0
    per = max(0.0, min(per, PLANK_SECTION_L - PLANK_OVERLAP))
    for k in range(PLANK_SECTIONS):
        ob = bpy.data.objects[f"Plank_{name}_{k}"]
        ob.location = (0, -PLANK_SECTION_L if (stowed and belly) else per * k, 0)
        ob.hide_render = ob.hide_viewport = stowed and not belly
    if stowed:
        pivot.rotation_euler = (0, 0, 0)
    if belly:
        pivot.location = pivot["stow"] if stowed else pivot["dep"]
        cradle = bpy.data.objects[f"PlankCradle_{name}"]
        cradle.location = pivot.location


def engine_bell(b, c, r=0.45):
    b.cone((c[0], c[1], c[2]), (0, 1, 0), r * 0.55, r * 0.75, 0.25, 12, M_THRUSTER, cap1=False)
    b.cone((c[0], c[1] + 0.25, c[2]), (0, 1, 0), r * 0.75, r, 0.5, 12, M_THRUSTER, cap0=False, cap1=True, m_cap=M_BLACK)


def pod(b, c, r=0.55, length=3.6):
    """Placeholder cruise-drive pod along Y."""
    b.cone((c[0], c[1] - length / 2, c[2]), (0, 1, 0), r * 0.5, r, 0.8, 10, M_HULL, cap1=False)
    b.cone((c[0], c[1] - length / 2 + 0.8, c[2]), (0, 1, 0), r, r, length - 1.3, 10, M_HULL, cap0=False, cap1=False)
    b.cone((c[0], c[1] + length / 2 - 0.5, c[2]), (0, 1, 0), r, r * 0.8, 0.5, 10, M_DARK, cap0=False, cap1=True, m_cap=M_BLACK)


def telescope(b, c):
    b.cone(c, (0, 0, 1), 0.55, 0.5, 0.35, 12, M_DARK)
    tilt = Vector((0, -0.5, 1)).normalized()
    b.cone((c[0], c[1], c[2] + 0.35), tilt, 0.28, 0.28, 1.3, 10, M_HULL)
    b.cone(Vector((c[0], c[1], c[2] + 0.35)) + tilt * 1.3, tilt, 0.28, 0.24, 0.1, 10, M_BLACK)


def hardpoint(col, parent, name, loc):
    e = bpy.data.objects.new(name, None)
    e.empty_display_type = 'ARROWS'
    e.empty_display_size = 0.4
    col.objects.link(e)
    e.parent = parent
    e.location = loc
    return e


def tank_copy(col, parent, name, c, axis, scale):
    """A copy of Lague's tank (with its straps) as a single standalone mesh, unit-centred, then placed."""
    src_tank, src_straps = bpy.data.objects["Cylinder"], bpy.data.objects["Cylinder.001"]
    pts = [src_tank.matrix_world @ v.co for v in src_tank.data.vertices]
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    centre = (lo + hi) / 2
    b = Builder(name, [M_TANKS, M_STRAPS])
    for src, m in ((src_tank, M_TANKS), (src_straps, M_STRAPS)):
        bm = bmesh.new()
        bm.from_mesh(src.data)
        vmap = {}
        for v in bm.verts:
            vmap[v] = b.bm.verts.new((src.matrix_world @ v.co - centre) * scale)
        for f in bm.faces:
            try:
                b.face([vmap[v] for v in f.verts], m)
            except ValueError:
                pass
        bm.free()
    ob = b.finish(col, parent, smooth=True)
    ob.matrix_world = Matrix.Translation(Vector(c)) @ Vector((0, 0, 1)).rotation_difference(Vector(axis).normalized()).to_matrix().to_4x4()
    return ob


# ---------------------------------------------------------------- variants
def build_variant(name, style, open_fraction):
    ship = bpy.data.objects["Ship"]
    col = bpy.data.collections.new(f"Variant_{name}")
    bpy.context.scene.collection.children.link(col)
    root = bpy.data.objects.new(f"Tail_{name}", None)
    col.objects.link(root)
    root.parent = ship
    hw = Builder(f"Hardware_{name}", [M_HULL, M_DARK, M_BLACK, M_THRUSTER])
    if style == "cone":
        _, door_y, end = cone_tail(col, root, name)
    else:
        _, door_y = transom_plate(col, root, name)
    root["door_y"] = door_y
    build_iris(col, root, door_y, (0, IRIS_Z), open_fraction, name)
    if style == "dorsal_belly":
        gangplank_belly(col, root, name, door_y)
    else:
        gangplank(col, root, name, door_y)
    set_plank(name, PLANK_SECTION_L, 0, stowed=True)
    # tanks and the tail engine
    if style == "transom":
        for sgn in (1, -1):
            tank_copy(col, root, f"Tank_{name}_{'R' if sgn > 0 else 'L'}", (sgn * 2.55, door_y + 0.5, 7.7), (0, 0, 1), 0.58)
        engine_bell(hw, (0, door_y, 8.5), 0.45)
        hardpoint(col, root, "HP_Tail", (0, door_y, 8.5))
    elif style in ("dorsal", "dorsal_belly"):
        dorsal_housing(col, root, name)
        for sgn in (1, -1):
            tank_copy(col, root, f"Tank_{name}_{'R' if sgn > 0 else 'L'}", (sgn * 0.95, 5.9, 9.35), (0, 1, 0), 0.7)
        if style == "dorsal":   # the bells crowd the 3.9 m ring under the housing; D leaves HP_Tail empty
            for sgn in (1, -1):
                engine_bell(hw, (sgn * 2.4, door_y, 7.6), 0.4)
        hardpoint(col, root, "HP_Tail", (0, door_y, 7.6))
    else:
        # tanks lie along the cone's flanks, emerging from the hull's end face as the cone tapers away from them
        for sgn in (1, -1):
            tank_copy(col, root, f"Tank_{name}_{'R' if sgn > 0 else 'L'}", (sgn * 2.85, 7.0, 6.5), (0, 1, 0), 0.6)
        engine_bell(hw, (0, door_y - 0.3, 8.0), 0.4)
        hardpoint(col, root, "HP_Tail", (0, door_y, 8.0))
    # flank pods, the same place in every variant
    for sgn in (1, -1):
        pod(hw, (sgn * 3.9, 5.4, 5.0))
        hardpoint(col, root, f"HP_Pod_{'R' if sgn > 0 else 'L'}", (sgn * 3.9, 5.4, 5.0))
    # dorsal telescope turret, forward of the dish
    telescope(hw, (0, -3.2, 9.35))
    hardpoint(col, root, "HP_Telescope", (0, -3.2, 9.35))
    hardpoint(col, root, "HP_Dish", (0, 1.2 if style.startswith("dorsal") else 3.5, 9.5))
    hw.finish(col, root)
    return col


def set_variant(name):
    """Show one variant: its collection, hide the others; hide Lague's parts the variant replaces."""
    for n in VARIANTS:
        c = bpy.data.collections[f"Variant_{n}"]
        for ob in c.objects:
            ob.hide_render = ob.hide_viewport = (n != name)
    style = VARIANTS[name][0]
    for n in ("Hull.001", "Hull.005", "Cylinder", "Cylinder.001"):
        ob = bpy.data.objects[n]
        ob.hide_render = ob.hide_viewport = True
    # the dish moves forward under the dorsal housing
    dish = bpy.data.objects["Circle"]
    dish.location.y = 3.5 - 2.3 if style.startswith("dorsal") else 3.5


# ---------------------------------------------------------------- renders
def render_rig():
    sc = bpy.context.scene
    col = bpy.data.collections.new("RenderRig")
    sc.collection.children.link(col)
    def cam(name, pos, target, lens=45):
        cd = bpy.data.cameras.new(name)
        cd.lens = lens
        ob = bpy.data.objects.new(name, cd)
        col.objects.link(ob)
        ob.location = pos
        ob.rotation_euler = (Vector(target) - Vector(pos)).to_track_quat('-Z', 'Y').to_euler()
        return ob
    cams = {"rear": cam("Cam_rear", (0, 30, 6.5), (0, 3, 5.5), 50),
            "quarter": cam("Cam_quarter", (16, 24, 11), (0, 1.5, 5.3), 45),
            "side": cam("Cam_side", (32, 0.5, 6), (0, 0, 5.5), 45),
            "plank_quarter": cam("Cam_plank_quarter", (20, 28, 12), (0, 6, 3.5), 40),
            "plank_side": cam("Cam_plank_side", (38, 6, 5), (0, 6, 3.0), 40),
            "door": cam("Cam_door", (0, 17.5, 6.0), (0, 8.5, 5.0), 60),
            "below": cam("Cam_below", (14, 21, -5.5), (0, 4.0, 3.0), 40)}
    # ground: a flat pad, and a pad whose ground drops away at 10 degrees behind the rear skids (the ship stays level)
    for gname, tilt in (("Ground_flat", 0.0), ("Ground_slope", 10.0)):
        gb = Builder(gname, ["Ground"])
        gb.box((0, 8.25 - 40, -0.03), (80, 80, 0.02), "Ground")   # flat under the ship, up to the rear skid line
        d = Vector((0, math.cos(math.radians(tilt)), -math.sin(math.radians(tilt))))
        gb.box(Vector((0, 8.25, -0.03)) + d * 40, (80, 80, 0.02), "Ground", (Vector((1, 0, 0)), d, Vector((1, 0, 0)).cross(d)))
        gob = gb.finish(col)
        gob.hide_render = gob.hide_viewport = True
    gm = mat("Ground")
    gm.use_nodes = True
    gm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.30, 0.31, 0.30, 1)
    gm.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.9
    # scale figure: the astronaut capsule, 2 m tall, 0.5 m radius
    fb = Builder("Figure", ["Figure"])
    fb.cone((0, 0, 0.5), (0, 0, 1), 0.5, 0.5, 1.0, 16, "Figure", cap0=False, cap1=False)
    for sgn, z in ((1, 1.5), (-1, 0.5)):
        fb.cone((0, 0, z), (0, 0, sgn), 0.5, 0.3, 0.3, 16, "Figure", cap0=False, cap1=False)
        fb.cone((0, 0, z + sgn * 0.3), (0, 0, sgn), 0.3, 0.001, 0.2, 16, "Figure", cap0=False)
    fig = fb.finish(col, smooth=True)
    fig.hide_render = fig.hide_viewport = True
    fm = mat("Figure")
    fm.use_nodes = True
    fm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.9, 0.45, 0.1, 1)
    ld = bpy.data.lights.new("Sun", 'SUN')
    ld.energy = 4.0
    ld.angle = math.radians(1.5)
    for attr, val in (("shadow_filter_radius", 0.2), ("shadow_maximum_resolution", 0.0005), ("shadow_softness_factor", 0.2)):
        if hasattr(ld, attr):
            setattr(ld, attr, val)
    sc.eevee.taa_render_samples = 96
    for attr, val in (("shadow_ray_count", 4), ("shadow_step_count", 8), ("shadow_resolution_scale", 1.0)):
        if hasattr(sc.eevee, attr):
            setattr(sc.eevee, attr, val)
    sun = bpy.data.objects.new("Sun", ld)
    col.objects.link(sun)
    sun.rotation_euler = (math.radians(48), 0, math.radians(215))
    w = bpy.data.worlds.get("World") or bpy.data.worlds.new("World")
    w.use_nodes = True
    bg = w.node_tree.nodes["Background"]
    bg.inputs[0].default_value = (0.36, 0.37, 0.39, 1)
    bg.inputs[1].default_value = 1.0
    sc.world = w
    sc.render.resolution_x, sc.render.resolution_y = 1600, 900
    sc.render.resolution_percentage = 100
    sc.render.engine = 'BLENDER_EEVEE'
    sc.render.film_transparent = False
    return cams


def set_iris(name, fraction):
    for ob in bpy.data.collections[f"Variant_{name}"].objects:
        if ob.name.startswith(f"IrisPivot_{name}_"):
            ob.rotation_euler = (0, OPEN_ANGLE * fraction, 0)


def show(name, on):
    ob = bpy.data.objects.get(name)
    if ob:
        ob.hide_render = ob.hide_viewport = not on


def plank_fit(name, ground_tilt_deg, max_deg=PLANK_MAX_DEG):
    """Shortest extension whose foot rests on the ground (lip <= 0.6 m) at <= max_deg; else the longest plank at the
    angle that reaches. Ground: z = -tan(tilt) * (y - 8.25) behind the rear skids. Returns (extension, angle, lip)."""
    piv = bpy.data.objects[f"PlankPivot_{name}"]
    bpy.context.view_layer.update()
    if "dep" in piv.keys():   # the belly version: measure from the deployed hinge, whatever state it is in
        w = piv.parent.matrix_world @ Vector(piv["dep"]) if piv.parent else Vector(piv["dep"])
    else:
        w = piv.matrix_world.translation
    hinge_y, hinge_z = w.y, w.z + 0.08
    t = math.tan(math.radians(ground_tilt_deg))
    def ground(y):
        return -0.02 - t * (y - 8.25)
    L_max = PLANK_SECTION_L + (PLANK_SECTIONS - 1) * (PLANK_SECTION_L - PLANK_OVERLAP)
    def foot(L, a):
        fy, fz = hinge_y + L * math.cos(math.radians(a)), hinge_z - L * math.sin(math.radians(a))
        return fz - ground(fy)
    # preferred: the foot on the ground (lip within 0.12 m) at the shortest extension that keeps the angle in limit
    for L100 in range(int(PLANK_SECTION_L * 100), int(L_max * 100) + 1, 5):
        L = L100 / 100
        for a10 in range(50, int(max_deg * 10) + 1):
            a = a10 / 10
            lip = foot(L, a)
            if 0 <= lip <= 0.12:
                return L, a, round(lip, 2)
    # otherwise the longest plank, steepening (up to the controller's 50 degree slope limit) until the foot is down;
    # failing that, the shallowest angle whose foot is within the step height of the ground
    for target in (0.12, 0.6):
        for a10 in range(50, 501):
            a = a10 / 10
            lip = foot(L_max, a)
            if 0 <= lip <= target:
                return L_max, a, round(lip, 2)
    return None


def render(cams, name, views, suffix="", iris=None, plank=None, ground=None, figure=False):
    """plank = (extension, angle) or None for stowed; ground = 'flat' | 'slope' | None."""
    sc = bpy.context.scene
    set_variant(name)
    if iris is not None:
        set_iris(name, iris)
    if plank:
        set_plank(name, plank[0], plank[1])
    else:
        set_plank(name, PLANK_SECTION_L, 0, stowed=True)   # set_variant un-hides everything in the collection
    show("Ground_flat", ground == "flat")
    show("Ground_slope", ground == "slope")
    show("Figure", figure)
    if figure:
        piv = bpy.data.objects[f"PlankPivot_{name}"]
        bpy.context.view_layer.update()
        bpy.data.objects["Figure"].location = (0, piv.matrix_world.translation.y - 0.9, THRESH_Z + 0.01)
    out = []
    for v in views:
        sc.camera = cams[v]
        path = os.path.join(RENDER_DIR, f"variant_{name}_{v}{suffix}.png")
        sc.render.filepath = path
        bpy.ops.render.render(write_still=True)
        out.append(path)
    if iris is not None:
        set_iris(name, VARIANTS[name][1])
    if plank:
        set_plank(name, PLANK_SECTION_L, 0, stowed=True)
    show("Ground_flat", False)
    show("Ground_slope", False)
    show("Figure", False)
    return out


def main(favourite="C", do_render=True, all_variants=False):
    os.makedirs(RENDER_DIR, exist_ok=True)
    fresh_scene()
    lague = append_lague()
    inv = inventory(lague)
    with open(os.path.join(RENDER_DIR, "inventory.json"), "w") as f:
        json.dump(inv, f, indent=1)
    checks = check_iris()
    for name, (style, frac, _) in VARIANTS.items():
        build_variant(name, style, frac)
    cams = render_rig()
    paths = []
    fits = {}
    if do_render:
        for name in (VARIANTS if all_variants else [favourite]):
            views = ["rear", "quarter"] + (["side"] if name == favourite else [])
            paths += render(cams, name, views)
        paths += render(cams, favourite, ["rear"], "_open", iris=1.0)
        # step 1b: the door open and the plank out, on a flat pad and on a 10 degree drop behind the ship
        set_variant(favourite)
        fits["flat"] = plank_fit(favourite, 0.0)
        fits["slope10"] = plank_fit(favourite, 10.0)
        paths += render(cams, favourite, ["plank_quarter", "plank_side"], "_flat", iris=1.0, plank=fits["flat"][:2], ground="flat")
        paths += render(cams, favourite, ["plank_side"], "_slope", iris=1.0, plank=fits["slope10"][:2], ground="slope")
        paths += render(cams, favourite, ["door"], "_figure", iris=1.0, plank=fits["flat"][:2], ground="flat", figure=True)
        paths += render(cams, favourite, ["rear"], "_stowed", iris=0.0, ground="flat")
        if "stow" in bpy.data.objects[f"PlankPivot_{favourite}"].keys():
            paths += render(cams, favourite, ["side", "below"], "_stowed", iris=0.0)
    set_variant(favourite)
    bpy.ops.wm.save_as_mainfile(filepath=WORK)
    return {"inventory_objects": len(inv), "iris": checks, "plank": fits, "renders": paths}



# ================================================================ step 2: the interior (2026-09-29)
# Four stations in one cramped deck, built on variant D. Lague's frame throughout: nose -Y, floor top at 3.83.
# Everything walkable is checked against the astronaut's capsule (2 m tall, 0.5 m radius, 0.6 m step): consoles and
# seat pans are steps or walls, the aisle between the seat backs is 1.28 m, and every seat has 1.2 m of clear floor
# behind it in the direction it faces away from (where the astronaut stands up).
FBX = os.path.join(os.path.dirname(HERE), "Ship.fbx")   # Assets/Graphics/Models/Ship/Ship.fbx
M_FLOOR, M_SEAT, M_TERM, M_WHITE, M_SCREEN, M_NET, M_COL = "Floor", "Seat", "Terminal", "White", "Screen", "Netting", "Collider"
# the hull's inner skin at +x (x, z): the flat bottom, the sloping lower wall, the tall upper wall, the roof
INNER = [(2.24, 3.85), (2.64, 4.30), (3.12, 6.77), (2.23, 8.37), (0.0, 9.15)]
SEAT_EYE = 1.17                            # the seated camera's height over the floor (the pilot's seat point today)

STATIONS = {
    # name: (side, y centre, console length): the seat faces the console, which stands against the side wall.
    # Spaced about 3 m apart down the cabin (pilot about -6.4, then -3.4, -0.3, 3.3): packed at the front, the
    # telescope's zone overlapped the pilot's seat and the comms station's, and aiming at one picked up another
    "Telescope": (-1, -3.4, 2.0),
    "Comms": (+1, -0.3, 2.0),
    "Engineering": (+1, 3.3, 2.0),
}


def bx(b, lo, hi, m):
    lo, hi = Vector(lo), Vector(hi)
    b.box((lo + hi) / 2, tuple(hi - lo), m)


def empty(col, parent, name, loc, rot=(0, 0, 0), size=0.3, kind='PLAIN_AXES'):
    e = bpy.data.objects.new(name, None)
    e.empty_display_type = kind
    e.empty_display_size = size
    col.objects.link(e)
    e.parent = parent
    e.location = loc
    e.rotation_euler = rot
    return e


def collider(col, parent, name, boxes=None, cyl=None):
    """A COL_ mesh: Unity turns it into a convex mesh collider and drops the renderer. One convex shape each."""
    b = Builder("COL_" + name, [M_COL])
    for lo, hi in (boxes or []):
        bx(b, lo, hi, M_COL)
    if cyl:
        c, axis, r, h, sides = cyl
        b.cone(c, axis, r, r, h, sides, M_COL)
    ob = b.finish(col, parent)
    ob.display_type = 'WIRE'
    ob.hide_render = True
    return ob


def wall_x(z):
    """x of the hull's inner skin at height z (the cabin's half width there)."""
    for (x0, z0), (x1, z1) in zip(INNER, INNER[1:]):
        if z0 <= z <= z1:
            return x0 + (x1 - x0) * (z - z0) / (z1 - z0)
    return INNER[0][0] if z < INNER[0][1] else 0.0


def span(a, b_):
    return (min(a, b_), max(a, b_))


def station(col, parent, name, side, yc, length):
    """A console against the side wall, a seat facing it, the seat empty (camera position and facing) and colliders.
    Returns (seat empty, seat centre x)."""
    s = side
    y0, y1 = yc - length / 2, yc + length / 2
    xw = 2.3                                   # the console meets the wall (inner skin 2.24 at the floor)
    xi = xw - 0.86                             # console depth
    top = FLOOR_Z + 0.97
    b = Builder(f"Console_{name}", [M_TERM, M_DARK, M_BLACK, M_SCREEN, M_HULL, M_SUPPORT, M_WHITE])
    dx = span(s * xw, s * xi)
    bx(b, (dx[0], y0, FLOOR_Z), (dx[1], y1, top), M_TERM)                                             # desk
    kx = span(s * xw, s * (xi + 0.05))
    bx(b, (kx[0], y0 + 0.05, FLOOR_Z + 0.02), (kx[1], y1 - 0.05, FLOOR_Z + 0.12), M_BLACK)             # kick recess
    # sloped screen panel on the desk's wall side, leaning towards the seat
    n = Vector((-s * 0.34, 0, 0.94)).normalized()      # the panel's own "up", along its face
    a_face = (Vector((0, 1, 0)), n, Vector((0, 1, 0)).cross(n))
    pc = Vector((s * (xw - 0.30), yc, top + 0.42))
    b.box(pc, (length - 0.3, 0.72, 0.10), M_DARK, a_face)
    front = a_face[2] if a_face[2].x * s < 0 else -a_face[2]   # the face towards the seat
    b.box(pc + front * 0.056, (length - 0.5, 0.52, 0.01), M_SCREEN, a_face)
    # keyboard and a row of switches on the desk
    kb = span(s * (xi + 0.12), s * (xi + 0.52))
    bx(b, (kb[0], yc - 0.35, top), (kb[1], yc + 0.35, top + 0.03), M_DARK)
    for k in range(5):
        b.cone((s * (xi + 0.68), y0 + 0.35 + k * 0.18, top), (0, 0, 1), 0.035, 0.035, 0.05, 8, M_WHITE if k % 2 else M_BLACK)
    if name == "Telescope":
        # eyepiece column with its angled eyepiece, and the telescope's feed conduit up the wall
        b.cone((s * (xi + 0.25), y1 - 0.45, top), (0, 0, 1), 0.10, 0.10, 0.55, 12, M_DARK)
        b.cone((s * (xi + 0.25), y1 - 0.45, top + 0.55), (-s * 0.6, 0, 0.8), 0.13, 0.09, 0.28, 12, M_BLACK)
        b.cone((s * (xw - 0.1), y1 - 0.2, top), (0, 0, 1), 0.06, 0.06, 4.0, 8, M_SUPPORT)
    if name == "Comms":
        # radio rack on the wall above the desk: dials, a speaker grille and a headset hook
        rx = span(s * (wall_x(5.5) - 0.02), s * (wall_x(5.5) - 0.42))
        bx(b, (rx[0], y0 + 0.1, top + 0.9), (rx[1], y1 - 0.1, top + 1.85), M_HULL)
        rf = s * (wall_x(5.5) - 0.42)
        for k in range(4):
            b.cone((rf, y0 + 0.4 + k * 0.4, top + 1.25), (-s, 0, 0), 0.07, 0.07, 0.04, 10, M_BLACK)
        gx = span(rf, rf - s * 0.02)
        bx(b, (gx[0], y0 + 0.25, top + 1.45), (gx[1], y1 - 0.25, top + 1.72), M_BLACK)
        b.cone((rf, y1 - 0.15, top + 1.1), (-s, 0, 0), 0.03, 0.03, 0.12, 6, M_SUPPORT)
    if name == "Engineering":
        # a manifold on the wall: three risers with valve wheels and gauges, and a header pipe
        for k in range(3):
            yy = y0 + 0.4 + k * 0.6
            xp = s * (wall_x(5.4) - 0.16)
            b.cone((xp, yy, top), (0, 0, 1), 0.06, 0.06, 1.55, 10, M_SUPPORT)
            b.cone((xp - s * 0.06, yy, top + 0.55), (-s, 0, 0), 0.16, 0.16, 0.03, 12, M_DARK)    # valve wheel
            b.cone((xp - s * 0.06, yy, top + 1.15), (-s, 0, 0), 0.10, 0.10, 0.04, 12, M_WHITE)   # gauge
        b.cone((s * (wall_x(top + 1.55) - 0.16), y0 + 0.2, top + 1.55), (0, 1, 0), 0.07, 0.07, length - 0.4, 10, M_SUPPORT)
    b.finish(col, parent)
    # seat: pan on a pedestal, backrest towards the aisle
    xs_c = s * (xi - 0.45)                     # seat centre 0.45 in from the console: knees under the desk
    pan = FLOOR_Z + 0.50
    sb = Builder(f"Seat_{name}", [M_SEAT, M_DARK, M_BLACK])
    sb.cone((xs_c, yc, FLOOR_Z), (0, 0, 1), 0.10, 0.10, pan - 0.06 - FLOOR_Z, 10, M_BLACK)
    bx(sb, (xs_c - 0.28, yc - 0.28, pan - 0.06), (xs_c + 0.28, yc + 0.28, pan), M_SEAT)
    xb0 = xs_c - s * 0.28
    bxr = span(xb0, xb0 - s * 0.08)
    bx(sb, (bxr[0], yc - 0.27, pan), (bxr[1], yc + 0.27, pan + 0.60), M_SEAT)
    sb.finish(col, parent)
    # colliders: desk (a wall), seat pan (a step), backrest (a wall)
    collider(col, parent, f"Console_{name}", [((dx[0], y0, FLOOR_Z), (dx[1], y1, top + 0.8))])
    collider(col, parent, f"Seat_{name}", [((xs_c - 0.28, yc - 0.28, FLOOR_Z), (xs_c + 0.28, yc + 0.28, pan))])
    collider(col, parent, f"SeatBack_{name}", [((bxr[0], yc - 0.27, pan), (bxr[1], yc + 0.27, pan + 0.60))])
    # the seat empty: where the seated camera is, facing the console (the empty's -Y is its facing, Unity's +Z)
    yaw = math.pi / 2 if s > 0 else -math.pi / 2    # rotates -Y onto +x (s > 0) or -x
    return empty(col, parent, f"Seat_{name}_Point", (xs_c, yc, FLOOR_Z + SEAT_EYE), (0, 0, yaw), 0.4, 'ARROWS'), xs_c


def cat_shelf(col, parent, name, side, y0, y1, z, bed_ys, bed_index0):
    """A shelf on the side wall with a lip, guard netting (a lattice of thin bars) and brackets; a Bed_ empty for each
    cat. Mounted above head height on the sloping wall, so it overhangs no floor."""
    s = side
    x_wall = wall_x(z) + 0.05
    depth = 0.50
    xe = s * (x_wall - depth)
    b = Builder(f"CatShelf_{name}", [M_SUPPORT, M_DARK, M_NET, M_STRAPS])
    px = span(s * x_wall, xe)
    bx(b, (px[0], y0, z - 0.06), (px[1], y1, z), M_SUPPORT)
    lx = span(xe, xe + s * 0.04)
    bx(b, (lx[0], y0, z), (lx[1], y1, z + 0.12), M_DARK)                                             # lip
    # netting: a lattice of thin bars hung from the lip, so a sleeping cat can't roll off
    nx = span(xe, xe + s * 0.015)
    for k in range(int((y1 - y0) / 0.16) + 1):
        yy = y0 + k * 0.16
        bx(b, (nx[0], yy - 0.008, z + 0.12), (nx[1], yy + 0.008, z + 0.42), M_NET)
    for zz in (z + 0.27, z + 0.42):
        bx(b, (nx[0], y0, zz - 0.008), (nx[1], y1, zz + 0.008), M_STRAPS)
    gx = span(s * x_wall, s * (x_wall - depth + 0.1))
    for k in range(int((y1 - y0) / 1.4) + 1):
        yy = y0 + 0.3 + k * 1.4
        if yy > y1 - 0.2:
            break
        bx(b, (gx[0], yy - 0.02, z - 0.36), (gx[1], yy + 0.02, z - 0.06), M_DARK)                     # bracket
    b.finish(col, parent)
    collider(col, parent, f"CatShelf_{name}", [((px[0], y0, z - 0.06), (px[1], y1, z + 0.42))])
    beds = []
    for i, yy in enumerate(bed_ys):
        yaw = (0 if i % 2 else math.pi) + math.radians(12 * (1 if i % 3 else -1))
        beds.append(empty(col, parent, f"Bed_{bed_index0 + i:02d}", (s * (x_wall - depth / 2 - 0.02), yy, z), (0, 0, yaw), 0.2))
    return beds


def lockers(col, parent, y0, y1, side=-1):
    s = side
    x_wall, depth = 2.3, 0.52
    top = FLOOR_Z + 1.92
    xf = s * (x_wall - depth)
    b = Builder("Lockers", [M_HULL, M_DARK, M_BLACK])
    px = span(s * x_wall, xf)
    bx(b, (px[0], y0, FLOOR_Z), (px[1], y1, top), M_HULL)
    n = int(round((y1 - y0) / 1.2))
    sx = span(xf, xf - s * 0.01)
    for k in range(n + 1):
        yy = y0 + (y1 - y0) * k / n
        bx(b, (sx[0], yy - 0.012, FLOOR_Z + 0.05), (sx[1], yy + 0.012, top - 0.05), M_DARK)           # door seams
    hx = span(xf, xf - s * 0.04)
    vx = span(xf, xf - s * 0.005)
    for k in range(n):
        yy = y0 + (y1 - y0) * (k + 0.5) / n
        bx(b, (hx[0], yy + 0.35, FLOOR_Z + 0.9), (hx[1], yy + 0.45, FLOOR_Z + 1.1), M_BLACK)          # handle
        bx(b, (vx[0], yy - 0.5, top - 0.35), (vx[1], yy - 0.15, top - 0.15), M_BLACK)                # vent
    b.finish(col, parent)
    collider(col, parent, "Lockers", [((px[0], y0, FLOOR_Z), (px[1], y1, top))])
    return top


def overhead(col, parent):
    """Ducts and frame ribs under the roof: the busy overhead that makes a 5 m tube read as a packed ship."""
    b = Builder("Overhead", [M_SUPPORT, M_DARK, M_HULL])
    for s in (1, -1):
        b.cone((s * 1.55, -5.2, 7.75), (0, 1, 0), 0.28, 0.28, 11.4, 12, M_SUPPORT)
        for yy in (-4.6, -0.5, 3.4):    # hangers
            b.cone((s * 1.55, yy, 7.75), (s * 0.55, 0, 1), 0.03, 0.03, 1.05, 6, M_DARK)
    for yy in (-2.5, 0.8, 4.1):        # ribs following the inner skin from the lower wall to the roof's peak
        for s in (1, -1):
            for (x0, z0), (x1, z1) in zip(INNER[1:], INNER[2:]):
                a = Vector((s * x0, yy, z0))
                c = Vector((s * x1, yy, z1))
                d = c - a
                length = d.length
                d.normalize()
                inward = Vector((d.z, 0, -d.x))
                if inward.x * s > 0:
                    inward = -inward
                b.box((a + c) / 2 + inward * 0.06, (length + 0.12, 0.14, 0.12), M_DARK, (d, Vector((0, 1, 0)), inward))
    b.finish(col, parent)


def build_interior():
    ship = bpy.data.objects["Ship"]
    old = bpy.data.collections.get("Interior")
    if old:
        for ob in list(old.objects):
            bpy.data.objects.remove(ob, do_unlink=True)
        bpy.data.collections.remove(old)
    col = bpy.data.collections.new("Interior")
    bpy.context.scene.collection.children.link(col)
    root = empty(col, ship, "Interior", (0, 0, 0), size=0.5)
    tail = bpy.data.objects["Tail_D"]
    door_y = tail["door_y"]
    # the fixed rear floor, replacing the hatch (Lague's front floor stays: its top is 2 cm under the new plate's)
    b = Builder("CabinFloor", [M_FLOOR, M_DARK])
    bx(b, (-2.26, -1.45, FLOOR_Z - 0.06), (2.26, door_y - 0.30, FLOOR_Z), M_FLOOR)
    for k in range(9):   # tread strips down the aisle
        yy = -1.0 + k * 0.85
        bx(b, (-0.5, yy - 0.02, FLOOR_Z), (0.5, yy + 0.02, FLOOR_Z + 0.006), M_DARK)
    b.finish(col, root)
    collider(col, root, "Floor", [((-2.32, -8.15, FLOOR_Z - 0.35), (2.32, door_y - 0.29, FLOOR_Z))])
    # the pilot's terminal and seat (Lague's; only the seat had a collider before)
    collider(col, root, "Terminal", [((-2.72, -8.92, 2.7), (2.72, -7.7, 5.4))])
    collider(col, root, "PilotSeat", [((-0.72, -7.2, FLOOR_Z), (0.72, -5.55, 4.62))])
    collider(col, root, "PilotSeatBack", [((-0.55, -5.92, 4.62), (0.55, -5.55, 5.84))])
    seats = {}
    for name, (side, yc, length) in STATIONS.items():
        seats[name] = station(col, root, name, side, yc, length)
    # lockers along the port wall aft, with the port cat shelf on top of them
    top = lockers(col, root, 0.6, 5.4)
    cat_shelf(col, root, "S", +1, -2.4, 6.1, FLOOR_Z + 1.92, [-1.8, -0.4, 1.0, 2.4, 3.8, 5.2], 0)
    cat_shelf(col, root, "P", -1, 0.6, 5.4, top, [0.95, 1.85, 2.75, 3.65, 4.55, 5.2], 6)
    overhead(col, root)
    # door and tail colliders (on the tail's root so they sit with the door)
    tz = IRIS_Z
    ap = APERTURE + 0.02
    y0, y1 = TAIL_Y, door_y
    collider(col, tail, "Transom_L", [((-3.6, y0, 3.4), (-ap, y1, 9.6))])
    collider(col, tail, "Transom_R", [((ap, y0, 3.4), (3.6, y1, 9.6))])
    collider(col, tail, "Transom_T", [((-ap, y0, tz + ap), (ap, y1, 9.6))])
    collider(col, tail, "Transom_B", [((-ap, y0, 3.4), (ap, y1, FLOOR_Z - 0.02))])
    # the round frame: eight boxes tangent to the aperture, so the doorway is the circle and not a square
    for k in range(8):
        a = 2 * math.pi * k / 8 + math.pi / 8
        n = Vector((math.cos(a), 0, math.sin(a)))
        t = Vector((-math.sin(a), 0, math.cos(a)))
        c = Vector((0, (y0 + y1) / 2, tz)) + n * (ap + 0.25)
        fb = Builder(f"COL_DoorFrame_{k}", [M_COL])
        fb.box(c, (1.1, y1 - y0, 0.5), M_COL, (t, Vector((0, 1, 0)), n))
        ob = fb.finish(col, tail)
        ob.display_type = 'WIRE'
        ob.hide_render = True
    # the door itself: a disc the width of the ring, switched off when open
    collider(col, tail, "Door", cyl=((0, door_y + 0.01, tz), (0, 1, 0), APERTURE + 0.15, RING_DEPTH - 0.02, 16))
    collider(col, tail, "Threshold", [((-0.66, door_y - 0.30, FLOOR_Z - 0.02), (0.66, door_y - 0.005, THRESH_Z))])
    collider(col, tail, "Porch", [((-0.75, door_y + RING_DEPTH, THRESH_Z - 0.2), (0.75, door_y + RING_DEPTH + 0.17, THRESH_Z))])
    collider(col, tail, "Recess_L", [((-0.88, door_y - 3.3, 2.68), (-0.76, door_y, 3.61))])
    collider(col, tail, "Recess_R", [((0.76, door_y - 3.3, 2.68), (0.88, door_y, 3.61))])
    collider(col, tail, "Recess_Cap", [((-0.88, door_y - 3.3, 2.68), (0.88, door_y - 3.18, 3.61))])
    for sgn, nm in ((1, "R"), (-1, "L")):
        collider(col, tail, f"Rail_{nm}", [((sgn * 0.78 - 0.05, door_y + 0.85, 2.9), (sgn * 0.78 + 0.05, door_y + 0.95, 4.05))])
    collider(col, tail, "RailBar", [((-0.83, door_y + 0.85, 4.0), (0.83, door_y + 0.95, 4.1))])
    collider(col, tail, "Dorsal", [((-2.5, 3.6, 8.2), (2.5, 7.9, 10.4))])
    # plank sections: a box each, riding with the section (tread plus kick rails; the toe plate on the last)
    for k in range(PLANK_SECTIONS):
        sec = bpy.data.objects[f"Plank_D_{k}"]
        z_top = 0.08 - 0.08 * k
        length = PLANK_SECTION_L + (0.4 if k == PLANK_SECTIONS - 1 else 0)
        collider(col, sec, f"Plank_{k}", [((-PLANK_W / 2, 0, z_top - 0.08), (PLANK_W / 2, length, z_top + 0.12))])
    # the plank's two hinge positions as empties (Unity reads transforms, not custom properties)
    piv = bpy.data.objects["PlankPivot_D"]
    empty(col, tail, "PlankDep", tuple(piv["dep"]), size=0.3)
    empty(col, tail, "PlankStow", tuple(piv["stow"]), size=0.3)
    # interaction zones: the door's control inside by the engineering bench, outside under the belly (by the recess),
    # and at the plank's foot, riding with the last section
    empty(col, tail, "Zone_DoorInside", (1.0, door_y - 1.0, FLOOR_Z + 1.0), size=0.6, kind='CUBE')
    empty(col, tail, "Zone_DoorOutside", (0, door_y - 1.2, 1.6), size=1.2, kind='CUBE')
    z_toe = empty(col, bpy.data.objects[f"Plank_D_{PLANK_SECTIONS - 1}"], "Zone_DoorPlank", (0, PLANK_SECTION_L + 0.2, 0.6), size=0.8, kind='CUBE')
    for name, (side, yc, length) in STATIONS.items():
        seat_pt, xs_c = seats[name]
        empty(col, root, f"Zone_{name}", (xs_c, yc, FLOOR_Z + 1.0), size=0.6, kind='CUBE')
    # Lague's parts the interior replaces: the hatch (the ramp floor), the big starboard conduit, the reference figure
    for n in ("Hatch", "Player Height.001", "Player Height", "Collider Lander", "Hull.001", "Hull.005", "Cylinder", "Cylinder.001"):
        ob = bpy.data.objects.get(n)
        if ob:
            ob.hide_render = ob.hide_viewport = True
    return col


def interior_rig():
    """Cameras and lights for the interior renders (RenderRig; never exported)."""
    col = bpy.data.collections["RenderRig"]

    def cam(name, pos, target, lens=18):
        ob = bpy.data.objects.get(name)
        if ob is None:
            cd = bpy.data.cameras.new(name)
            ob = bpy.data.objects.new(name, cd)
            col.objects.link(ob)
        ob.data.lens = lens
        ob.location = pos
        ob.rotation_euler = (Vector(target) - Vector(pos)).to_track_quat('-Z', 'Y').to_euler()
        return ob
    cams = {"int_door": cam("Cam_int_door", (0.3, 6.2, 5.6), (0, -8, 4.6), 16),
            "int_pilot": cam("Cam_int_pilot", (0.6, -6.2, 5.9), (0.2, 6.6, 4.4), 18),
            "int_eng": cam("Cam_int_eng", (-1.5, 0.9, 5.5), (1.8, 4.2, 4.7), 20),
            "int_stations": cam("Cam_int_stations", (1.0, -0.6, 5.9), (-1.2, -5.6, 4.5), 18),
            "int_shelf": cam("Cam_int_shelf", (-1.2, -0.2, 4.9), (2.7, 2.6, 5.9), 22),
            "int_comms": cam("Cam_int_comms", (-1.4, -1.4, 5.7), (2.0, -3.6, 4.8), 22)}
    for i, yy in enumerate((-6.5, -2.5, 1.5, 5.0)):
        name = f"CabinLight_{i}"
        ob = bpy.data.objects.get(name)
        if ob is None:
            ld = bpy.data.lights.new(name, 'POINT')
            ld.energy = 250
            ld.shadow_soft_size = 0.5
            ob = bpy.data.objects.new(name, ld)
            col.objects.link(ob)
        ob.location = (0, yy, 8.0)
    return cams


def export_fbx(path=FBX):
    """Everything visible in Lague, Variant_D and Interior (meshes and empties, plus the COL_ meshes), Blender's -Y
    forward and Z up mapped to Unity's +Z forward and +Y up, modifiers applied, no leaf bones."""
    keep = set()
    for cname in ("Lague", "Variant_D", "Interior"):
        for ob in bpy.data.collections[cname].all_objects:
            if not (ob.hide_render or ob.hide_viewport) or ob.name.startswith("COL_"):
                keep.add(ob)
    for ob in bpy.data.objects:
        ob.select_set(False)
    for ob in keep:
        ob.hide_viewport = False
        ob.hide_set(False)
        ob.select_set(True)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
                             axis_forward='-Z', axis_up='Y', use_mesh_modifiers=True, mesh_smooth_type='OFF',
                             add_leaf_bones=False, object_types={'MESH', 'EMPTY'}, bake_space_transform=False,
                             use_custom_props=False, path_mode='STRIP')
    for ob in keep:
        if ob.name.startswith("COL_"):
            ob.hide_render = True
    return path, len(keep)


def step2(do_render=True, do_export=True):
    os.makedirs(RENDER_DIR, exist_ok=True)
    set_variant("D")
    set_plank("D", PLANK_SECTION_L, 0, stowed=True)
    set_iris("D", 0.0)
    build_interior()
    cams = interior_rig()
    sc = bpy.context.scene
    paths = []
    if do_render:
        sc.render.resolution_x, sc.render.resolution_y = 1600, 900
        sc.eevee.taa_render_samples = 64
        for v, iris in (("int_door", 0.0), ("int_pilot", 1.0), ("int_eng", 1.0), ("int_stations", 0.0), ("int_shelf", 0.0), ("int_comms", 0.0)):
            set_iris("D", iris)
            sc.camera = cams[v]
            p = os.path.join(RENDER_DIR, f"step2_{v}.png")
            sc.render.filepath = p
            bpy.ops.render.render(write_still=True)
            paths.append(p)
        set_iris("D", 0.0)
    for ob in bpy.data.objects:
        if ob.name.startswith("Ground_") or ob.name == "Figure":
            ob.hide_render = ob.hide_viewport = True
    bpy.ops.wm.save_as_mainfile(filepath=WORK)
    exp = export_fbx() if do_export else None
    return {"renders": paths, "export": exp, "beds": len([o for o in bpy.data.objects if o.name.startswith("Bed_")])}


if __name__ == "__main__":
    result = main()
