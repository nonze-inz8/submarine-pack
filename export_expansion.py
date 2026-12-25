import bpy, numpy as np, gzip, struct, io, subprocess
from pathlib import Path
from mathutils import Matrix as M
from collections import defaultdict

wd = Path(__file__).parent
base = wd.parent / 'outputs'
axes = M(((-1, 0, 0), (0, 0, 1), (0, -1, 0))).to_4x4()
inv = axes.inverted()

ROOT_MAP = {
    '01_Bulava_U_ROOT': 'Bulava_U',
    '02_Trident_III_ROOT': 'Trident_III',
    '03_Bark_ROOT': 'Bark',
    '04_Compact_ROOT': 'Compact',
    '05_Zircon_M_ROOT': 'Zircon_M',
    '06_Tomahawk_V_ROOT': 'Tomahawk_V',
    '07_Burevestnik_ROOT': 'Burevestnik',
    '08_LRASM_SL_ROOT': 'LRASM_SL',
    '09_Kit_ROOT': 'Kit',
    '10_Mk48_8_ROOT': 'Mk48_8',
    '11_Fizik_3_ROOT': 'Fizik_3',
    '12_Shkval_2_ROOT': 'Shkval_2',
    '13_Calibr_PL_ROOT': 'Calibr_PL',
    '14_Sea_Lance_ROOT': 'Sea_Lance',
    '15_Zapad_ROOT': 'Zapad',
    '16_Captor_SL_ROOT': 'Captor_SL',
}

def w(n):
    buf.write(struct.pack('<i', n))

def st(x):
    a = x.encode()
    w(len(a))
    buf.write(a)

def fl(*xs):
    buf.write(struct.pack('<%df' % len(xs), *xs))

def quat(q):
    return q.x, q.y, q.z, q.w

def props(q):
    return ','.join('%.8g' % x for x in q)

def delta(a, b):
    u = axes @ a @ inv
    v = axes @ b @ inv
    return 'oq=' + props(quat(u.to_quaternion().rotation_difference(v.to_quaternion()))) + ';op=' + props(v.translation - u.translation)

def matid(m):
    if m in idx:
        return idx[m]
    n = len(mats)
    idx[m] = n
    name = m.name if m else 'Default'
    tex = b''
    metal = 0.1
    rough = 0.6
    em = [0, 0, 0]
    c = [0.5, 0.5, 0.5, 1]
    if m:
        c = list(m.diffuse_color)
        if m.node_tree:
            b = m.node_tree.nodes.get('Principled BSDF')
            if b:
                metal = b.inputs['Metallic'].default_value
                rough = b.inputs['Roughness'].default_value
                em = [x * min(0.8, b.inputs['Emission Strength'].default_value) for x in b.inputs['Emission Color'].default_value[:3]]
            for node in m.node_tree.nodes:
                if node.type == 'TEX_IMAGE' and node.image and node.image.packed_file:
                    im = node.image
                    tex = im.packed_file.data
                    if im.size[0] > 1024:
                        iFile = wd / 'transcode_expansion.bin'
                        iFile.write_bytes(tex)
                        subprocess.run([
                            'C:/Users/MSI/AppData/Local/Programs/Python/Python313/python.exe', '-c',
                            "from PIL import Image;im=Image.open(r'" + str(iFile) + "').convert('RGB');im.thumbnail((1024,1024));im.save(r'" + str(iFile) + "','JPEG',quality=88)"
                        ], check=True)
                        tex = iFile.read_bytes()
                    c = [1, 1, 1, 1]
                    break
    mats.append((name, c, metal, rough, em, tex))
    return n

def attr(arr, key, dtype, n=1):
    a = np.empty(len(arr) * n, dtype=dtype)
    arr.foreach_get(key, a)
    return a.reshape(-1, n) if n > 1 else a

def mesh(name, items, local):
    vs = []
    fs = defaultdict(list)
    count = 0
    for o in items:
        if o.type != 'MESH':
            continue
        ev = o.evaluated_get(dg)
        me = ev.to_mesh()
        if not me or not len(me.polygons):
            ev.to_mesh_clear()
            continue
        a = np.asarray(axes @ local @ o.matrix_world, np.float32)
        vi = attr(me.loops, 'vertex_index', 'i')
        pos = attr(me.vertices, 'co', 'f', 3)[vi] @ a[:3, :3].T + a[:3, 3]
        normals = attr(me.corner_normals, 'vector', 'f', 3) @ np.linalg.inv(a[:3, :3])
        normals /= np.maximum(0.0001, np.linalg.norm(normals, axis=1)[:, None])
        uv = attr(me.uv_layers.active.data, 'uv', 'f', 2) if me.uv_layers.active else np.zeros((len(vi), 2), 'f')
        uv = np.nan_to_num(uv)
        v = np.concatenate([pos, normals, uv], axis=1)
        v[:, 3:6] = np.round(v[:, 3:6], 4)
        v[v == 0] = 0
        _, ix, rev = np.unique(v.view('V32').reshape(-1), return_index=True, return_inverse=True)
        tri = attr(me.loop_triangles, 'loops', 'i', 3)
        faces = rev.reshape(-1)[tri].astype('i') + count
        if np.linalg.det(a[:3, :3]) < 0:
            faces = faces[:, ::-1]
        ids = attr(me.loop_triangles, 'material_index', 'i')
        for mi in np.unique(ids):
            mid = matid(me.materials[mi] if mi < len(me.materials) else None)
            fs[mid].append(faces[ids == mi])
        vs.append(v[ix])
        count += len(ix)
        ev.to_mesh_clear()
    if not count:
        return -1
    v = np.vstack(vs)
    assert np.isfinite(v).all()
    meshes.append((name, v, {k: np.vstack(vv).astype('i') for k, vv in fs.items()}))
    return len(meshes) - 1

def clean_part_name(raw_name, prefix):
    if raw_name.startswith(prefix):
        return raw_name[len(prefix):]
    return raw_name

bpy.ops.wm.open_mainfile(filepath=str(base / 'Fleet_Expansion_v2.blend'), use_scripts=False)
sc = bpy.context.scene
mats = []
meshes = []
idx = {}
groups = {}
dg = bpy.context.evaluated_depsgraph_get()

for root_name, group_id in ROOT_MAP.items():
    root = bpy.data.objects.get(root_name)
    if not root:
        print('MISSING ROOT:', root_name)
        continue
    target_scene = None
    for s in bpy.data.scenes:
        if root_name in s.objects:
            target_scene = s
            break
    if target_scene is not None:
        bpy.context.window.scene = target_scene
        sc = target_scene
    sc.frame_set(150)
    bpy.context.view_layer.update()
    opened = {p: p.matrix_local.copy() for p in root.children_recursive}
    sc.frame_set(0)
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()

    prefix = root_name[:-4]  # e.g. '01_Bulava_U_'
    ns = []
    groups[group_id] = ns
    z_min, z_max = 1e9, -1e9
    anim_count = 0

    def walk(o, par):
        global z_min, z_max, anim_count
        m = o.matrix_local.copy()
        n = clean_part_name(o.name, prefix)
        j = len(ns)
        mi = mesh(f'{group_id}_{n}', [o], o.matrix_world.inverted())
        if mi >= 0:
            v = meshes[mi][1]
            # Transform vertex positions into root Unity space for length calc
            rel = np.asarray(axes @ root.matrix_world.inverted() @ o.matrix_world @ axes.inverted(), np.float32)
            pts = v[:, :3] @ rel[:3, :3].T + rel[:3, 3]
            z_min = min(z_min, float(pts[:, 2].min()))
            z_max = max(z_max, float(pts[:, 2].max()))
        dp = delta(m, opened[o]) if o in opened else ''
        if o in opened and (m.to_quaternion().rotation_difference(opened[o].to_quaternion()).angle > 0.01):
            anim_count += 1
        ns.append((n, par, m, mi, dp))
        for ch in o.children:
            walk(ch, j)

    for ch in root.children:
        walk(ch, -1)
    total_len = (z_max - z_min) if z_max > z_min else 0.0
    print(f'GROUP {group_id:12s}: {len(ns):2d} nodes  anim={anim_count:2d}  z=[{z_min:6.2f}, {z_max:6.2f}]  len={total_len:6.2f}')

buf = io.BytesIO()
buf.write(b'ATL2')
w(2)
w(len(mats))
for name, c, m, r, e, t in mats:
    st(name)
    fl(*c, m, 1 - r, *e)
    w(2 if t else 0)
    w(len(t))
    buf.write(t)
w(len(meshes))
for name, v, fs in meshes:
    st(name)
    w(len(v))
    buf.write(v[:, :3].tobytes())
    buf.write(v[:, 3:6].tobytes())
    buf.write(v[:, 6:8].tobytes())
    w(len(fs))
    for k, f in fs.items():
        w(k)
        w(f.size)
        buf.write(f.tobytes())
w(len(groups))
for grp, ns in groups.items():
    st(grp)
    w(len(ns))
    for n, parent, tr, mi, props_s in ns:
        st(n)
        w(parent)
        p, q, s = (axes @ tr @ inv).decompose()
        fl(*p, *quat(q), *s)
        w(mi)
        st(props_s)
    w(0)
    w(0)

path = wd / 'data' / 'Akula941.Expansion.bin.gz'
with gzip.open(path, 'wb', compresslevel=4) as gz:
    gz.write(buf.getbuffer())
print('PACK EXPANSION', len(meshes), sum(len(v) for _, v, _ in meshes), len(mats), path.stat().st_size, flush=True)
