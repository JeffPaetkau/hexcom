"""How the photoreal Morgan's fingers hold his carbine, read from the Hero clip of morgan.glb, and where the carbine lies in his hands.
usage: morgan_hands.py <folder with morgan.glb and rifle.glb>"""
import json, struct, sys

import numpy as np

HOME = sys.argv[1] + '/'
F = np.diag([-1., 1., -1.])                                  # he faces +z in his file and -z in the game


def read(path):
    b = open(path, 'rb').read(); n = struct.unpack('<I', b[12:16])[0]
    return json.loads(b[20:20 + n]), b[28 + n:]


g, raw = read(HOME + 'morgan.glb')
N = g['nodes']; up = {c: i for i, x in enumerate(N) for c in x.get('children', [])}


def values(i):
    a = g['accessors'][i]; v = g['bufferViews'][a['bufferView']]; c = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4}[a['type']]
    return np.frombuffer(raw, 'f4', a['count'] * c, v.get('byteOffset', 0) + a.get('byteOffset', 0)).reshape(a['count'], c)


def turn(q):
    x, y, z, w = q
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


def stand(over):
    out = {}

    def m(i):
        if i not in out:
            x = {**N[i], **over.get(i, {})}; t = np.eye(4); t[:3, :3] = turn(x.get('rotation', [0, 0, 0, 1])); t[:3, 3] = x.get('translation', [0, 0, 0])
            out[i] = m(up[i]) @ t if i in up else t
        return out[i]
    return {N[i].get('name', str(i)): m(i) for i in range(len(N))}


hero = {}
for a in g['animations']:
    if a['name'] == 'Hero':
        for c in a['channels']: hero.setdefault(c['target']['node'], {})[c['target']['path']] = values(a['samplers'][c['sampler']]['output'])[0].tolist()
rest, hero = stand({}), stand(hero)


def quat(m):
    w = np.sqrt(max(0, 1 + m[0, 0] + m[1, 1] + m[2, 2])) / 2
    return np.array([m[2, 1] - m[1, 2], m[0, 2] - m[2, 0], m[1, 0] - m[0, 1], 4 * w * w]) / (4 * w)


for s in 'LR':
    d = hero['wrist.' + s][:3, :3] @ rest['wrist.' + s][:3, :3].T
    print('    //', s)
    for f in range(1, 6):
        row = []
        for j in (1, 2, 3):
            k = f'finger{f}-{j}.{s}'; q = quat(F @ d.T @ hero[k][:3, :3] @ rest[k][:3, :3].T @ F)
            row.append('new(%.4ff, %.4ff, %.4ff, %.4ff)' % tuple(q))
        print('        ' + ', '.join(row) + ',')
if '-v' in sys.argv:
    r, _ = read(HOME + 'rifle.glb')
    for x in r['nodes']: print({k: v for k, v in x.items() if k != 'mesh'})
    print('left hand in the right hand\'s frame\n', np.round(np.linalg.inv(hero['socket.hand_R']) @ hero['socket.hand_L'], 3))
