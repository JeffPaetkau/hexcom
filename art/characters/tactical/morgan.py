"""The photoreal Sgt. Morgan made light enough for the game: his own surfaces, textures and head on a smaller skeleton whose joints are the ones
rig.py and Rig.cs already have (they were measured from him).  Reads game/characters/morgan and writes nothing there.
usage: morgan.py <characters/morgan> <cache folder> <game/assets/soldiers/morgan> [mesh] [textures]
"""
import json, os, struct, sys

import numpy as np
from PIL import Image, ImageDraw
from scipy.ndimage import distance_transform_edt
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components

HOME, OUT, GAME = (a.rstrip('/') + '/' for a in sys.argv[1:4])
WHAT = sys.argv[4:] or ['mesh', 'textures']
Image.MAX_IMAGE_PIXELS = None
os.makedirs(OUT, exist_ok=True); os.makedirs(GAME, exist_ok=True)
SOLE = 0.0362                                               # his boots' soles are this far under his file's floor

# one sheet of 4096 for all he wears: column, row, size in units of 1024
SHEET = {"Carrier": (0, 0, 2), "Armour": (2, 0, 2), "Trousers": (0, 2, 1), "Shirt": (1, 2, 1), "Belt": (0, 3, 1), "Boots": (1, 3, 1), "Gloves": (2, 2, 1)}
KEEP = {"Carrier": 98928, "Armour": 34000, "Belt": 30000, "Boots": 12000, "Gloves": 12000, "Shirt": 11000, "Trousers": 12000}
FAR = {"Carrier": 17000, "Armour": 13000, "Belt": 9000, "Boots": 7000, "Gloves": 5900, "Shirt": 7000, "Trousers": 6100}   # from a dozen metres on
SHINE = {"Carrier": .35, "Armour": .45, "Belt": .4, "Boots": .4, "Gloves": .35, "Shirt": .25, "Trousers": .25}


def read(path):
    b = open(path, 'rb').read(); n = struct.unpack('<I', b[12:16])[0]
    return json.loads(b[20:20 + n]), b[28 + n:]


def values(g, raw, i):
    a = g['accessors'][i]; v = g['bufferViews'][a['bufferView']]
    t = {5126: 'f4', 5123: 'u2', 5121: 'u1', 5125: 'u4'}[a['componentType']]; c = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4, 'MAT4': 16}[a['type']]
    return np.frombuffer(raw, t, a['count'] * c, v.get('byteOffset', 0) + a.get('byteOffset', 0)).reshape(a['count'], c)


def round_(p): return p * np.array([-1, 1, -1], 'f4')      # he faces +z in his file, -z in the game


def surface(g, raw, prim, bone=None):
    """positions, normals, tangents, uv, bones, weights, triangles, in the game's space"""
    a = prim['attributes']; get = lambda k: values(g, raw, a[k])
    p, n = round_(get('POSITION')), round_(get('NORMAL')); t = get('TANGENT').copy(); t[:, :3] = round_(t[:, :3])
    out = dict(p=p, n=n, t=t, uv=get('TEXCOORD_0').astype('f4'), i=values(g, raw, prim['indices']).reshape(-1, 3)[:, ::-1].astype('i4'))   # the engine winds its triangles the other way
    if bone is not None:
        out['p'] = p + np.array([0, SOLE, 0], 'f4'); j, w = bone[get('JOINTS_0')], get('WEIGHTS_0').astype('f8')
        if w.max() > 1.5: w = w / 255.
        # what several small bones did is one bone's now
        for k in range(1, 4):
            for m in range(k):
                same = (j[:, k] == j[:, m]) & (w[:, k] > 0); w[same, m] += w[same, k]; w[same, k] = 0
        o = np.argsort(-w, 1); j = np.take_along_axis(j, o, 1); w = np.take_along_axis(w, o, 1); j = np.where(w > 0, j, 0)
        out['j'], out['w'] = j.astype('i4'), (w / w.sum(1, keepdims=True)).astype('f4')
    return out


def write(name, s, **more):
    row = np.concatenate([s['p'], s['n'], s['t'], s['uv']], 1).astype('<f4')
    head = json.dumps(dict(vertices=len(row), triangles=len(s['i']), skinned='j' in s, **more)).encode()
    with open(OUT + name + '.bin', 'wb') as f:
        f.write(struct.pack('<I', len(head))); f.write(head); f.write(row.tobytes())
        if 'j' in s: f.write(s['j'].astype('<i4').tobytes()); f.write(s['w'].astype('<f4').tobytes())
        f.write(s['i'].astype('<i4').tobytes())
    print('[morgan]', name, len(s['i']), 'triangles')


def marks(k, p):
    """What is marked for far off, by where it sits on him: 1 cyan, .5 pale."""
    x, y, z = np.abs(p[:, 0]), p[:, 1], p[:, 2]
    if k == 'Armour': return np.where((y > 1.33) & (x > .2), 1., .5)
    if k == 'Carrier': return np.where((z > .135) & (y > 1.37), 1., np.where((y > 1.50) & (x > .075), 1., 0.))
    return np.zeros(len(p))


def knees(k, s, names):
    """In his file a knee's plate goes with the thigh and its straps with the shin, and they part when he kneels: here all of it is on one bone."""
    if k not in ('Armour', 'Trousers'): return
    _, at = np.unique(np.round(s['p'], 5), axis=0, return_inverse=True); at = at.ravel(); t = at[s['i']]; e = np.concatenate([t[:, :2], t[:, 1:]]); n = at.max() + 1
    piece = connected_components(coo_matrix((np.ones(len(e)), (e[:, 0], e[:, 1])), (n, n)), directed=False)[1][at]
    for q in range(piece.max() + 1):
        v = piece == q; low, high = s['p'][v].min(0), s['p'][v].max(0)
        if low[1] > .40 and high[1] < .66 and (k == 'Armour' or high[2] < -.03):
            s['j'][v] = 0; s['j'][v, 0] = names.index('knee.L' if low[0] < 0 else 'knee.R'); s['w'][v] = [1, 0, 0, 0]


def skeleton(g, raw):
    """The bones that are kept, and where each of his 169 goes."""
    sk = g['skins'][0]; names = [g['nodes'][j]['name'] for j in sk['joints']]; up = {c: i for i, x in enumerate(g['nodes']) for c in x.get('children', [])}
    ib = values(g, raw, sk['inverseBindMatrices']).reshape(-1, 4, 4).transpose(0, 2, 1); at = {n: round_(np.linalg.inv(m)[:3, 3]) + [0, SOLE, 0] for n, m in zip(names, ib)}
    bones, parent = ['pelvis', 'spine04', 'spine03', 'spine02', 'spine01', 'neck01', 'neck02', 'neck03', 'head'], [-1, 0, 1, 2, 3, 4, 5, 6, 7]
    joint = {'pelvis': (at['upperleg01.L'] + at['upperleg01.R']) / 2}
    for s in 'LR':
        for chain, root in ((['clavicle', 'shoulder01', 'upperarm01', 'upperarm02', 'lowerarm01', 'lowerarm02', 'wrist'], 'spine01'), (['upperleg01', 'upperleg02', 'lowerleg01', 'lowerleg02', 'foot', 'toes'], 'pelvis')):
            for b in chain:
                bones.append(b + '.' + s); parent.append(bones.index(root)); root = b + '.' + s
        bones.append('knee.' + s); parent.append(bones.index('upperleg02.' + s)); joint['knee.' + s] = at['lowerleg01.' + s]
        joint['toes.' + s] = np.array([-.1720 if s == 'L' else .1720, .0620, -.1514])
        for f in range(1, 6):
            root = 'wrist.' + s
            for k in (1, 2, 3): bones.append(f'finger{f}-{k}.{s}'); parent.append(bones.index(root)); root = bones[-1]
    node = {x.get('name'): i for i, x in enumerate(g['nodes'])}; to = []
    for n in names:
        b = n
        while b not in bones:
            if b.startswith('toe'): b = 'toes.' + b[-1]; break
            if b in ('root', 'pelvis.L', 'pelvis.R', 'spine05'): b = 'pelvis'; break
            b = g['nodes'][up[node[b]]]['name']
        to.append(bones.index(b))
    where = [[round(float(v), 5) for v in joint.get(b, at.get(b))] for b in bones]
    eyes = json.load(open(HOME + 'head/eyes.json'))        # where each ball sits: its middle in mm and its axes
    json.dump(dict(names=bones, parents=parent, joints=where, sole=SOLE, eyes={k: dict(at=v[0], axes=v[1]) for k, v in eyes.items() if k in 'LR'}), open(GAME + 'rig.json', 'w'), separators=(',', ':'))
    print('[morgan]', len(bones), 'bones')
    return np.array(to), bones


if 'mesh' in WHAT:
    g, raw = read(HOME + 'morgan.glb'); (to, names) = skeleton(g, raw); mask = Image.new('L', (4096, 4096), 77); pen = ImageDraw.Draw(mask)
    for m in g['meshes']:
        for pr in m['primitives']:
            k = g['materials'][pr['material']]['name'].split('.')[-1]
            if k in SHEET:
                s = surface(g, raw, pr, to); knees(k, s, names); c, r, size = SHEET[k]; s['uv'] = (np.array([c, r]) + s['uv'] * size).astype('f4') / 4
                level = marks(k, s['p'][s['i']].mean(1))
                for t in np.argsort(level, kind='stable'): pen.polygon([tuple(q) for q in s['uv'][s['i'][t]] * 4096], fill=int(255 * level[t]), outline=int(255 * level[t]))
                write('body_' + k, s, keep=KEEP[k], far=FAR[k])
            elif k in ('Face', 'Neck'): write('head_' + k, surface(g, raw, pr, to), keep={'Face': 9000, 'Neck': 2400}[k], far={'Face': 4500, 'Neck': 1200}[k])
    # the gaps between his pieces take the mark of the nearest, or from afar, where the sheet is averaged, every mark would fade into them
    a = np.asarray(mask); a = a[tuple(distance_transform_edt(a == 77, return_distances=False, return_indices=True))]
    Image.fromarray(a).save(OUT + 'marks.png')
    r, raw = read(HOME + 'rifle.glb'); q = [n for n in r['nodes'] if n['name'] == 'muzzle'][0]; x, y, z, w = q['rotation']
    col0 = np.array([1 - 2 * (y * y + z * z), 2 * (x * y + z * w), 2 * (x * z - y * w)]); col1 = np.array([2 * (x * y - z * w), 1 - 2 * (x * x + z * z), 2 * (y * z + x * w)]); col2 = np.cross(col0, col1)
    B = np.stack([-col1, col2, -col0], 1)                   # right, up and back of the carbine, in the frame of the palm that holds it
    muzzle = np.array(q['translation']); s = surface(r, raw, [m for m in r['meshes'] if m['name'] == 'Rifle.Mesh'][0]['primitives'][0])
    # surface() turned it round; undo that, and put the grip's middle (level with the palm's) at the origin with the bore straight over it
    o = np.array([(muzzle @ B)[0], 0., -.008]); lay = lambda v: (round_(v) @ B).astype('f4')
    s['p'], s['n'] = lay(s['p']) - o.astype('f4'), lay(s['n']); s['t'][:, :3] = lay(s['t'][:, :3]); write('gun_rifle', s, keep=12000, far=5000)
    print('[morgan] rifle', s['p'].min(0), s['p'].max(0)); print('  palm R', np.round(B.T, 4).tolist(), np.round(-o, 4).tolist())
    for n in r['nodes']:
        if 'rotation' in n:
            x, y, z, w = n['rotation']; R = np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])
            print('  ', n['name'], np.round(np.array(n['translation']) @ B - o, 4).tolist(), np.round(B.T @ R, 4).tolist())

def keep(im, name, exact=False):
    im.save(f'{GAME}{name}.webp', lossless=exact, exact=True, quality=100 if exact else 95 if 'normal' in name else 90, alpha_quality=100, method=4)


if 'textures' in WHAT:
    for kind in ('base', 'orm', 'normal'):
        sheet = np.zeros((4096, 4096, 4 if kind == 'orm' else 3), 'u1')
        for k, (c, r, size) in SHEET.items():
            a = np.asarray(Image.open(f'{HOME}morgan_{k.lower()}_{kind}.png').convert('RGB').resize((1024 * size,) * 2, Image.LANCZOS))
            if kind == 'orm': a = np.dstack([a, np.full(a.shape[:2], int(255 * SHINE[k]), 'u1')])
            sheet[r * 1024:(r + size) * 1024, c * 1024:(c + size) * 1024] = a
        sheet = Image.fromarray(sheet)
        if kind == 'base': sheet.putalpha(Image.open(OUT + 'marks.png'))
        keep(sheet, f'worn_{kind}')
        a = Image.open(f'{HOME}morgan_carbine_{kind}.png').convert('RGB').resize((1024, 1024), Image.LANCZOS)
        if kind == 'orm': a.putalpha(115)
        keep(a, f'rifle_{kind}')
    for name, size in (('face_base', 2048), ('face_normal', 2048), ('face_gloss', 1024), ('neck_base', 1024), ('neck_normal', 1024), ('neck_gloss', 512), ('iris', 256), ('white', 512)):
        im = Image.open(f'{HOME}head/{name}.png'); keep(im.resize((size, size), Image.LANCZOS), name)
    for name in ('face_vis0', 'face_vis1', 'neck_vis0', 'neck_vis1'): keep(Image.open(f'{HOME}head/{name}.png'), name, True)
    # the head's own shaders and materials, looking for their pictures here
    for name in ('eye.gdshader', 'hair.gdshader', 'hair_shadowed.gdshader', 'skin.gdshader', 'tear.gdshader', 'eye_L.tres', 'eye_R.tres', 'fuzz.tres', 'lash.tres', 'long.tres', 'short.tres', 'tear.tres'):
        t = open(HOME + 'head/' + name, encoding='utf8').read()
        open(GAME + name, 'w', encoding='utf8').write(t if name.endswith('shader') else t.replace('res://characters/morgan/head/', 'res://assets/soldiers/morgan/').replace('.png', '.webp'))
    print('[morgan] textures', sum(os.path.getsize(GAME + f) for f in os.listdir(GAME) if f.endswith('.webp')) // 1000000, 'MB')
