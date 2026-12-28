"""The head of the photoreal Sgt. Morgan made light enough for the game: face, neck, eyes and hair on a smaller skeleton whose joints are the ones
rig.py and Rig.cs already have (they were measured from him).  Reads game/characters/morgan and writes nothing there.
usage: morgan.py <characters/morgan> <cache folder> <game/assets/soldiers/morgan> [mesh] [textures]
"""
import json, os, struct, sys

import numpy as np
from PIL import Image

HOME, OUT, GAME = (a.rstrip('/') + '/' for a in sys.argv[1:4])
WHAT = sys.argv[4:] or ['mesh', 'textures']
Image.MAX_IMAGE_PIXELS = None
os.makedirs(OUT, exist_ok=True); os.makedirs(GAME, exist_ok=True)
SOLE = 0.0362                                               # his boots' soles are this far under his file's floor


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
    g, raw = read(HOME + 'morgan.glb'); (to, names) = skeleton(g, raw)
    for m in g['meshes']:
        for pr in m['primitives']:
            k = g['materials'][pr['material']]['name'].split('.')[-1]
            if k in ('Face', 'Neck'): write('head_' + k, surface(g, raw, pr, to), keep={'Face': 9000, 'Neck': 2400}[k], far={'Face': 4500, 'Neck': 1200}[k])


def keep(im, name, exact=False):
    im.save(f'{GAME}{name}.webp', lossless=exact, exact=True, quality=100 if exact else 95 if 'normal' in name else 90, alpha_quality=100, method=4)


if 'textures' in WHAT:
    for name, size in (('face_base', 2048), ('face_normal', 2048), ('face_gloss', 1024), ('neck_base', 1024), ('neck_normal', 1024), ('neck_gloss', 512), ('iris', 256), ('white', 512)):
        im = Image.open(f'{HOME}head/{name}.png'); keep(im.resize((size, size), Image.LANCZOS), name)
    for name in ('face_vis0', 'face_vis1', 'neck_vis0', 'neck_vis1'): keep(Image.open(f'{HOME}head/{name}.png'), name, True)
    # the head's own shaders and materials, looking for their pictures here
    for name in ('eye.gdshader', 'hair.gdshader', 'hair_shadowed.gdshader', 'skin.gdshader', 'tear.gdshader', 'eye_L.tres', 'eye_R.tres', 'fuzz.tres', 'lash.tres', 'short.tres', 'tear.tres'):
        t = open(HOME + 'head/' + name, encoding='utf8').read()
        open(GAME + name, 'w', encoding='utf8').write(t if name.endswith('shader') else t.replace('res://characters/morgan/head/', 'res://assets/soldiers/morgan/').replace('.png', '.webp'))
    print('[morgan] textures', sum(os.path.getsize(GAME + f) for f in os.listdir(GAME) if f.endswith('.webp')) // 1000000, 'MB')
