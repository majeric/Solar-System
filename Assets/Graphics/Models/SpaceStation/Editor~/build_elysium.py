"""Low-poly Elysium-style spin habitat (Blender build script).

Spin axis = Blender +Z (Unity +Y after FBX export). Ring in the XY plane, open to space on its inner face.
Run inside Blender; exports Elysium.fbx next to the Unity assets.
"""
import bpy, bmesh, math, random
from mathutils import Vector, Matrix

OUT_FBX = r"D:\Github\Majeric-Solar-System\Assets\Graphics\Models\SpaceStation\Elysium.fbx"
LAMP_FBX = r"D:\Github\Majeric-Solar-System\Assets\Graphics\Models\SpaceStation\StreetLamp.fbx"

R = 1500.0          # floor radius (spin gravity measured here)
HALF_W = 200.0      # half the floor width, along the axis
WALL_H = 160.0      # wall height above the floor, towards the axis
WALL_T = 20.0       # wall thickness
HULL_T = 40.0       # hull thickness below the floor
SEGS = 96           # facets around the ring
CHUNKS = 96         # floor-level meshes are split into this many pieces round the ring, so each is lit by only
                    # the few street lamps near it (forward rendering lights an object with 4 extra lights at most)
HUB_R, HUB_Z = 110.0, (-320.0, 160.0)
SPOKES = 6
PAD_Z = -100.0      # landing pad across the floor: on the -z half, away from the sunlit rim's wall shadow
SEED = 3

PALETTE = {
    "Hull":      ("E9E7E1", 0.5, 0.0),
    "HullPanel": ("C9C8C4", 0.6, 0.0),
    "HullDark":  ("5A5E66", 0.6, 0.2),
    "Wall":      ("D8D6D0", 0.7, 0.0),
    "Grass":     ("6FA84A", 0.9, 0.0),
    "GrassDark": ("4E8A3A", 0.9, 0.0),
    "Path":      ("E6DCC3", 0.9, 0.0),
    "Water":     ("3FA7D6", 0.1, 0.0),
    "Villa":     ("F4F2EC", 0.6, 0.0),
    "Roof":      ("B9B6AE", 0.6, 0.0),
    "Glass":     ("2E4A63", 0.1, 0.3),
    "Tree":      ("3F7A35", 0.9, 0.0),
    "Trunk":     ("7A5A3C", 0.9, 0.0),
    "Pad":       ("6C7078", 0.7, 0.0),
    "Orange":    ("E8651C", 0.5, 0.0),
    "Light":     ("BFEFFF", 0.3, 0.0),   # emissive in Unity
    "LampGlass": ("FFD9A0", 0.2, 0.0),   # swapped for a lit/unlit material at runtime
    "Solar":     ("1D2E5C", 0.2, 0.4),
}
MAT = {n: i for i, n in enumerate(PALETTE)}


def s2l(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def materials():
    out = []
    for name, (hx, rough, metal) in PALETTE.items():
        m = bpy.data.materials.get("Elysium_" + name) or bpy.data.materials.new("Elysium_" + name)
        m.use_nodes = True
        rgb = [s2l(int(hx[i:i + 2], 16) / 255) for i in (0, 2, 4)]
        b = m.node_tree.nodes["Principled BSDF"]
        b.inputs["Base Color"].default_value = (*rgb, 1)
        b.inputs["Roughness"].default_value = rough
        b.inputs["Metallic"].default_value = metal
        if name == "Light":
            b.inputs["Emission Color"].default_value = (*rgb, 1)
            b.inputs["Emission Strength"].default_value = 4.0
        m.diffuse_color = (*rgb, 1)
        out.append(m)
    return out


def polar(r, th, z):
    return Vector((r * math.cos(th), r * math.sin(th), z))


def frame(th):
    """Floor frame at angle th: tangent, axis, up (towards the spin axis)."""
    return (Vector((-math.sin(th), math.cos(th), 0)), Vector((0, 0, 1)), Vector((-math.cos(th), -math.sin(th), 0)))


def floor_r(th):
    """Radius of the flat floor facet under angle th."""
    step = 2 * math.pi / SEGS
    k = round(th / step - 0.5)
    d = th - (k + 0.5) * step
    return R * math.cos(step / 2) / math.cos(d)


class Builder:
    def __init__(self, name):
        self.name = name
        self.bm = bmesh.new()

    def box(self, c, size, mat, axes, taper=1.0):
        """Oriented box; axes = (x, y, z) unit vectors, taper scales the +z end."""
        hx, hy, hz = (s / 2 for s in size)
        vs = []
        for sz in (-1, 1):
            k = taper if sz > 0 else 1.0
            for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                vs.append(self.bm.verts.new(c + axes[0] * (sx * hx * k) + axes[1] * (sy * hy * k) + axes[2] * (sz * hz)))
        for q in ((0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)):
            self.bm.faces.new([vs[i] for i in q]).material_index = MAT[mat]

    def cone(self, base, axis, r0, r1, h, sides, mat, cap=True, rot=0.0):
        axis = axis.normalized()
        t = axis.orthogonal().normalized()
        b = axis.cross(t)
        ring0, ring1 = [], []
        for k in range(sides):
            a = rot + 2 * math.pi * k / sides
            d = t * math.cos(a) + b * math.sin(a)
            ring0.append(self.bm.verts.new(base + d * r0))
            if r1 > 0:
                ring1.append(self.bm.verts.new(base + axis * h + d * r1))
        if r1 > 0:
            for k in range(sides):
                self.bm.faces.new((ring0[k], ring0[(k + 1) % sides], ring1[(k + 1) % sides], ring1[k])).material_index = MAT[mat]
            if cap:
                self.bm.faces.new(ring1).material_index = MAT[mat]
        else:
            tip = self.bm.verts.new(base + axis * h)
            for k in range(sides):
                self.bm.faces.new((ring0[k], ring0[(k + 1) % sides], tip)).material_index = MAT[mat]
        if cap:
            self.bm.faces.new(list(reversed(ring0))).material_index = MAT[mat]

    def loft(self, section, segs, mat_fn, closed=True, span=None):
        """Revolve a closed (r, z) section around Z. mat_fn(seg_index, edge_index) -> material name.
        span = (first, last) segment indices to build, for a piece of the ring."""
        first, last = span if span else (0, segs)
        rings = {}
        for s in range(first, last + 1):
            th = 2 * math.pi * s / segs
            rings[s] = [self.bm.verts.new(polar(r, th, z)) for r, z in section]
        n = len(section)
        for s in range(first, last):
            a, b = rings[s], rings[s + 1]
            for e in range(n if closed else n - 1):
                f = self.bm.faces.new((a[e], a[(e + 1) % n], b[(e + 1) % n], b[e]))
                f.material_index = MAT[mat_fn(s, e)]

    def finish(self, mats, collection):
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces[:])
        for f in self.bm.faces:
            f.smooth = False
        me = bpy.data.meshes.new(self.name)
        self.bm.to_mesh(me)
        self.bm.free()
        for m in mats:
            me.materials.append(m)
        ob = bpy.data.objects.new(self.name, me)
        collection.objects.link(ob)
        return ob


def build():
    rng = random.Random(SEED)
    mats = materials()
    col = bpy.context.scene.collection
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)

    # ---------------------------------------------------------------- ring shell (collides)
    top = R - WALL_H
    # floor strips across the width: (z0, z1, material)
    strips = [(-HALF_W, -170, "GrassDark"), (-170, -40, "Grass"), (-40, -22, "Path"), (-22, 22, "Water"),
              (22, 40, "Path"), (40, 170, "Grass"), (170, HALF_W, "GrassDark")]
    # outer structure: U-channel, open towards the axis
    section = [(top, HALF_W + WALL_T), (R + HULL_T, HALF_W + WALL_T), (R + HULL_T, -HALF_W - WALL_T),
               (top, -HALF_W - WALL_T), (top, -HALF_W)]
    section += [(R, z0) for z0, _, _ in strips] + [(R, HALF_W), (top, HALF_W)]
    names = {}

    def ring_mat(s, e):
        if e == 0:
            return "Hull" if s % 2 else "HullPanel"      # outer wall face (+z side)
        if e == 1:
            return "Hull" if (s // 2) % 2 else "HullPanel"  # outer hull
        if e == 2:
            return "Hull" if s % 2 else "HullPanel"      # outer wall face (-z side)
        if e == 3:
            return "Hull"                                # wall top
        if e == 4:
            return "Wall"                                # inner wall face (-z)
        if 5 <= e < 5 + len(strips):
            return strips[e - 5][2]
        if e == 5 + len(strips):
            return "Wall"                                # inner wall face (+z)
        return "Hull"                                    # wall top (+z)
    per = SEGS // CHUNKS
    chunk_obs = []
    for c in range(CHUNKS):
        ring = Builder(f"Ring_{c:02d}")
        ring.loft(section, SEGS, ring_mat, span=(c * per, (c + 1) * per))
        chunk_obs.append(ring.finish(mats, col))

    # ---------------------------------------------------------------- hull ribs + wall-top light strips (visual)
    deco = Builder("RingDetail")
    for s in range(0, SEGS, 4):
        th = 2 * math.pi * s / SEGS
        t, a, up = frame(th)
        # rib wrapping the outside of the U-channel
        c = polar(R + HULL_T + 3, th, 0)
        deco.box(c, (14, 2 * (HALF_W + WALL_T) + 12, 6), "HullDark", (t, a, -up))
        for sz in (1, -1):
            c = polar(R + HULL_T / 2 - (WALL_H + HULL_T) / 2 + 20, th, sz * (HALF_W + WALL_T + 3))
            deco.box(c, (14, 6, WALL_H + HULL_T + 6), "HullDark", (t, a, up))
    for sz in (1, -1):
        # glowing light strip along both wall tops
        pts = []
        for s in range(SEGS):
            th = 2 * math.pi * (s + 0.5) / SEGS
            t, a, up = frame(th)
            L = 2 * math.pi * top / SEGS * 0.92
            deco.box(polar(top - 1.5, th, sz * (HALF_W + WALL_T / 2)), (L, 4, 3), "Light", (t, a, up))
    # rows of lit windows on the outside faces of both walls
    for s in range(SEGS):
        for sz in (1, -1):
            for row, rr in enumerate((top + 45, top + 95, top + 145)):
                for j in (0.3, 0.7):
                    if (s + row) % 5 == 0 and j > 0.5:
                        continue   # a few dark windows break up the pattern
                    th = 2 * math.pi * (s + j) / SEGS
                    t, a, up = frame(th)
                    deco.box(polar(rr, th, sz * (HALF_W + WALL_T + 0.6)), (22, 1.2, 9), "Light", (t, a, up))
    deco_ob = deco.finish(mats, col)

    # ---------------------------------------------------------------- villas, pools, trees, landing pad (collide)
    towns = [Builder(f"Villas_{c:02d}") for c in range(CHUNKS)]
    tree_bs = [Builder(f"Trees_{c:02d}") for c in range(CHUNKS)]
    pad = Builder("LandingPad")
    landing_segs = {SEGS - 2, SEGS - 1, 0, 1, 2}
    for s in range(SEGS):
        th0 = 2 * math.pi * s / SEGS
        town, trees = towns[s * CHUNKS // SEGS], tree_bs[s * CHUNKS // SEGS]
        if s in landing_segs:
            continue
        for side in (1, -1):
            if rng.random() < 0.55:
                th = th0 + rng.uniform(0.2, 0.8) * 2 * math.pi / SEGS
                z = side * rng.uniform(70, 145)
                t, a, up = frame(th)
                yaw = rng.uniform(-0.4, 0.4)
                ct, st = math.cos(yaw), math.sin(yaw)
                tx, ax = t * ct + a * st, -t * st + a * ct
                base = polar(floor_r(th), th, z) - up * 0.5
                w, d, h = rng.uniform(28, 46), rng.uniform(18, 28), rng.uniform(8, 11)
                town.box(base + up * h / 2, (w, d, h), "Villa", (tx, ax, up))
                town.box(base + up * (h * 0.55), (w * 0.7, d + 0.6, h * 0.35), "Glass", (tx, ax, up))
                town.box(base + up * (h + 0.8), (w + 6, d + 6, 1.6), "Roof", (tx, ax, up))
                if rng.random() < 0.5:
                    w2 = w * rng.uniform(0.4, 0.6)
                    off = tx * rng.uniform(-w / 4, w / 4)
                    town.box(base + off + up * (h + 1.6 + 4), (w2, d * 0.7, 8), "Villa", (tx, ax, up))
                    town.box(base + off + up * (h + 1.6 + 8.6), (w2 + 4, d * 0.7 + 4, 1.2), "Roof", (tx, ax, up))
                # pool on the canal side of the villa
                pool = base + ax * (-side) * (d / 2 + 9) + up * 0.55
                town.box(pool, (w * 0.6, 10, 0.2), "Water", (tx, ax, up))
                town.box(pool - up * 0.1, (w * 0.6 + 3, 13, 0.25), "Path", (tx, ax, up))
        for _ in range(4):
            th = th0 + rng.random() * 2 * math.pi / SEGS
            z = rng.choice((1, -1)) * rng.uniform(45, 195)
            t, a, up = frame(th)
            base = polar(floor_r(th), th, z) - up * 0.3
            hgt = rng.uniform(10, 16)
            trees.cone(base, up, 0.9, 0.7, 4, 5, "Trunk")
            trees.cone(base + up * 3.5, up, rng.uniform(3.5, 5.5), 0, hgt, 6, "Tree", rot=rng.random())
    # landing pad at angle 0, on the +z lawn
    t, a, up = frame(0.0)
    base = polar(floor_r(0.0), 0.0, PAD_Z) - up * 0.3
    pad.cone(base, up, 34, 34, 0.8, 12, "Pad")
    pad.cone(base + up * 0.8, up, 30, 30, 0.1, 12, "Orange")
    pad.cone(base + up * 0.9, up, 26, 26, 0.1, 12, "Pad")
    for k in range(6):
        ang = 2 * math.pi * k / 6
        d = t * math.cos(ang) + a * math.sin(ang)
        pad.box(base + d * 36 + up * 1.0, (2.5, 2.5, 2.0), "Light", (t, a, up))
    chunk_obs += [b.finish(mats, col) for b in towns + tree_bs if len(b.bm.faces)]
    pad_ob = pad.finish(mats, col)

    # ---------------------------------------------------------------- hub, spokes, solar wings (collide)
    hub = Builder("Hub")
    z0, z1 = HUB_Z
    hub.cone(Vector((0, 0, z0)), Vector((0, 0, 1)), HUB_R, HUB_R, z1 - z0, 12, "Hull")
    hub.cone(Vector((0, 0, -40)), Vector((0, 0, 1)), HUB_R + 4, HUB_R + 4, 30, 12, "Glass", cap=False)
    hub.cone(Vector((0, 0, z1)), Vector((0, 0, 1)), 70, 40, 60, 12, "HullPanel")
    hub.cone(Vector((0, 0, z1 + 60)), Vector((0, 0, 1)), 40, 40, 40, 12, "HullDark")
    # docking ring at the top, with lights
    hub.cone(Vector((0, 0, z1 + 100)), Vector((0, 0, 1)), 90, 90, 12, 16, "Hull")
    for k in range(8):
        ang = 2 * math.pi * k / 8
        d = Vector((math.cos(ang), math.sin(ang), 0))
        hub.box(Vector((0, 0, z1 + 106)) + d * 92, (8, 8, 8), "Light", (d.cross(Vector((0, 0, 1))), Vector((0, 0, 1)), d))
    hub.cone(Vector((0, 0, z0)), Vector((0, 0, -1)), HUB_R, 30, 120, 12, "HullDark")
    hub.cone(Vector((0, 0, z0 - 120)), Vector((0, 0, -1)), 6, 2, 160, 6, "HullDark")   # antenna mast
    # radiator fins along the hub
    for k in range(4):
        ang = 2 * math.pi * k / 4 + math.pi / 4
        d = Vector((math.cos(ang), math.sin(ang), 0))
        hub.box(Vector((0, 0, -150)) + d * (HUB_R + 45), (4, 70, 260), "HullPanel", (d.cross(Vector((0, 0, 1))), d, Vector((0, 0, 1))))
    # spokes: from the hub out to the -z outer edge of the ring (keeps the interior and +z face clear)
    for k in range(SPOKES):
        th = 2 * math.pi * (k + 0.5) / SPOKES
        p0 = polar(HUB_R - 10, th, -230)
        p1 = polar(R + HULL_T - 10, th, -(HALF_W + WALL_T + 12))
        d = (p1 - p0)
        L = d.length
        d.normalize()
        side = Vector((0, 0, 1)).cross(d).normalized()
        upv = d.cross(side)
        hub.box((p0 + p1) / 2, (24, 24, L), "Hull", (side, upv, d))
        # light beads along each spoke
        for j in range(1, 10):
            hub.box(p0 + d * (L * j / 10) + upv * 13, (5, 3, 5), "Light", (side, upv, d))
        # attachment collar at the ring
        hub.box(p1 - d * 20, (44, 44, 40), "HullDark", (side, upv, d))
    # solar wings off the bottom of the hub
    for k in range(2):
        sgn = 1 if k == 0 else -1
        d = Vector((sgn, 0, 0))
        hub.box(Vector((sgn * (HUB_R + 60), 0, z0 - 60)), (120, 10, 10), "HullDark", (d, Vector((0, 1, 0)), Vector((0, 0, 1))))
        for j in range(3):
            c = Vector((sgn * (HUB_R + 140 + j * 130), 0, z0 - 60))
            hub.box(c, (120, 200, 3), "Solar", (d, Vector((0, 1, 0)), Vector((0, 0, 1))))
            hub.box(c + Vector((0, 0, 1)), (124, 6, 3), "HullDark", (d, Vector((0, 1, 0)), Vector((0, 0, 1))))
    hub_ob = hub.finish(mats, col)

    root = bpy.data.objects.new("Elysium", None)
    col.objects.link(root)
    for o in chunk_obs + [deco_ob, pad_ob, hub_ob]:
        o.parent = root
    # pad marker empty: origin on the pad, used by the game to spawn/land
    marker = bpy.data.objects.new("LandingPadMarker", None)
    col.objects.link(marker)
    marker.location = polar(floor_r(0.0), 0.0, PAD_Z)
    marker.parent = root
    return root


def build_lamp():
    """One street lamp, standing on the origin: up is +Z, the arm reaches along +X. About 7 m tall."""
    mats = materials()
    col = bpy.context.scene.collection
    old = bpy.data.objects.get("StreetLamp")
    if old:
        for c in list(old.children):
            bpy.data.objects.remove(c, do_unlink=True)
        bpy.data.objects.remove(old, do_unlink=True)
    lamp = Builder("StreetLamp")
    Z, X, Y = Vector((0, 0, 1)), Vector((1, 0, 0)), Vector((0, 1, 0))
    lamp.cone(Vector((0, 0, 0)), Z, 0.45, 0.32, 0.7, 6, "HullDark")          # base
    lamp.cone(Vector((0, 0, 0.7)), Z, 0.16, 0.12, 6.3, 6, "HullDark")        # pole
    lamp.box(Vector((0.55, 0, 6.9)), (1.4, 0.16, 0.16), "HullDark", (X, Y, Z))  # arm
    head = Vector((1.25, 0, 6.9))
    lamp.cone(head - Z * 0.55, Z, 0.26, 0.42, 0.45, 6, "LampGlass")          # lantern glass, widening upwards
    lamp.cone(head - Z * 0.1, Z, 0.5, 0.0, 0.35, 6, "HullDark")              # cap
    lamp.cone(head - Z * 0.62, Z, 0.2, 0.26, 0.07, 6, "HullDark")            # bottom ring
    ob = lamp.finish(mats, col)
    ob.location = (0, 0, 0)
    point = bpy.data.objects.new("LightPoint", None)       # where the lamp's light sits
    col.objects.link(point)
    point.location = head - Z * 0.7
    point.parent = ob
    return ob


def _export(path, roots):
    bpy.ops.object.select_all(action='DESELECT')
    for r in roots:
        r.select_set(True)
        for c in r.children_recursive:
            c.select_set(True)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS',
                             bake_space_transform=True, object_types={'EMPTY', 'MESH'}, use_mesh_modifiers=True,
                             mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False, axis_forward='-Z', axis_up='Y')


def export():
    _export(OUT_FBX, [bpy.data.objects["Elysium"]])
    _export(LAMP_FBX, [bpy.data.objects["StreetLamp"]])


if __name__ == "__main__":
    build()
    build_lamp()
