"""Build an offline, to-scale inspection map from the *shipped* quarter files.

Run with Python 3.10+, no modules to install. Never copies camera footage.
Developer photographs, when present, stay in the user's local review folder.
"""
from pathlib import Path
import argparse
import base64
import json
import re
import struct
import block_plan as plan

HERE = Path(__file__).resolve().parent
RES = HERE.parents[1] / 'unity/Assets/Valley/Resources'


def lanes(sites):
    data = (RES / 'UpperLanes.bytes').read_bytes()
    magic, w, h, resolution, n = struct.unpack_from('<4siiii', data)
    x0, x1, z0, z1 = plan.DOMAIN
    assert magic == b'UL01' and n == len(sites)
    assert (w, h) == ((x1-x0)//resolution+1, (z1-z0)//resolution+1)
    assert len(data) == 20 + 8*n + w*h*n*4
    for k, item in enumerate(sites):
        assert (item['x']-x0, z1-item['z']) == struct.unpack_from('<ii', data, 20+8*k)
    # Keep directions only. The lookup values are direction indices, 254 for
    # the closest traversable target cell, and 255 for unreachable cells.
    fields = []
    for k in range(2*n):
        start = 20+8*n+k*w*h*2
        block = data[start:start+w*h]
        assert block.count(254) == 1 and set(block).issubset({*range(8), 254, 255})
        fields.append(base64.b64encode(block).decode('ascii'))
    return dict(w=w, h=h, cell=resolution, fields=fields)


def survey():
    def read(stem):
        return json.loads((RES / 'Block' / (stem+'.json')).read_text('utf-8-sig'))

    area, trees, lot = map(read, ('Plans', 'Grove', 'Parking'))
    x0, x1, z0, z1 = area['bounds']
    assert list(plan.DOMAIN) == area['bounds'] and list(plan.ORIGIN) == area['offset']
    sites = area['sites']
    config = plan.strategic()
    for s, node in zip(sites, config['points'], strict=True):
        assert s['key'] == node['id']
        assert node['pixel'] == dict(x=s['x']-x0, y=z1-s['z'])
        s.update(rx=node['radiusEast'], rz=node['radiusSouth'], cap=node['height'],
                 adj=node['links'], bikes=node['bikeLimit'] if not node['noParking'] else 0,
                 cars=node['vehicleLimit'] if not node['noParking'] else 0)
    houses = []
    for g, h in zip((g for g in area['geometry'] if g['kind'] == 'Block'), plan.HOUSES, strict=True):
        assert tuple(g['at'][::2]) == h[:2] and g['yaw'] == h[5]
        tower=area['towers'][len(houses)]
        assert tower['number']==301+len(houses) and tower['at'][::2]==g['at'][::2]
        houses.append([*h,round(tower['at'][1]+tower['top']*tower['rise']-g['at'][1],2)])
    items = [
        [round(o['at'][0], 2), round(o['at'][2], 2), o['kind'] or o['bank'], o['yaw'],
         *[round(v, 3) for v in o['size']], round(o['at'][1], 2), o.get('group','')]
        for o in area['volumes']]
    cars = [[*o['at'][::2], o['turn'][1], o['model'], o['at'][1]] for o in lot['cars']]
    plants = [[round(o['at'][0], 2), round(o['at'][2], 2),
               round(trees['models'][o['model']]['reach']*o['size'], 2), o['model']]
              for o in trees['plants']]
    heights = [[round(plan.grade_at(x,z), 2) for x in range(x0,x1+1,2)]
               for z in range(z1,z0-1,-2)]
    return dict(shots=area['shots'], domain=area['bounds'], origin=area['offset'],
                houses=houses, roads=area['roads'], sites=sites, lanes=lanes(sites),
                garage=plan.GARAGE, entrances=plan.OPENINGS, links=plan.GAME_LINKS,
                convoy=config['escortPath'], models=[o['label'] for o in lot['models']],
                cars=cars, plants=plants, items=items, height=heights)


def build(destination, runs):
    data = survey()
    sources = []
    for value in runs:
        if not re.fullmatch(r'[a-zA-Z0-9_-]{1,50}', value):
            raise ValueError('Use the review folder name without run prefix')
        path = destination.parent.parent.parent / ('run'+value)
        avail = [p['time'] for p in data['shots'] if (path/('Block-S%04d.png'%p['time'])).is_file()]
        if avail:
            sources.append(dict(run=value, found=avail))
    data['runs'] = sources
    data['walk'] = [p['time'] for p in data['shots'] if p['time'] and
                    (destination.parent/('Walk-%04d.jpg'%p['time'])).is_file()]
    if destination.suffix.lower() != '.html':
        raise ValueError('Choose an output .html file')
    template = (HERE/'block_atlas.html').read_text('utf8')
    assert template.count('/*__DATA__*/null') == 1
    packed = json.dumps(data, ensure_ascii=False, separators=(',',':')).replace('<','\\u003c')
    destination.write_text(template.replace('/*__DATA__*/null', packed),'utf8')
    print('ATLAS', destination, len(data['houses']), len(data['plants']), len(data['items']),
          len(data['cars']), len(data['walk']), [(i['run'], len(i['found'])) for i in sources])


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('output',type=Path)
    parser.add_argument('runs',nargs='*',help='Most recent first. Omit for a standalone plan.')
    args = parser.parse_args()
    build(args.output.resolve(), args.runs)
