"""Read a completed --campaign game run without adding IO to the match itself.

Run with Python 3.10+, passing one or more game review directories. All counts
refer to actual rendered samples. Introduction, screenshot albums and scenes
without the normal camera are excluded from gameplay latency comparisons.
"""

from __future__ import annotations

import argparse
import csv
import json
import math
import re
import struct
from collections import Counter, defaultdict
from itertools import groupby
from pathlib import Path

FLAGS = 'ABCDE'
SQUADS = 'BR'
FIRE = {'shot', 'passengerShot', 'mg', 'ball', 'launch', 'scoutLaunch', 'burn'}
RIDING = {'cycling', 'aboard'}
PLACE = {'foot'} | RIDING


def scalar(v):
    if v in ('True', 'False'):
        return v == 'True'
    try:
        return float(v.removesuffix('ms')) if '.' in v else int(v.removesuffix('ms'))
    except ValueError:
        return v


def items(line):
    return {k: scalar(v) for k, v in re.findall(r'(\w+)=([^\s(]+|\([^)]*\))', line)}


def samples(path, pace, spikes, tail):
    header = struct.Struct('<ii')
    stream = path.read_bytes()
    start, count = header.unpack_from(stream)
    assert count == pace['n'] and len(stream) == header.size + count * 8
    values = struct.unpack_from(f'<{count}d', stream, header.size)
    assert all(math.isfinite(v) and v > 0 for v in values)
    ordered = sorted(values)
    assert abs(sum(values) / count - pace['mean']) < .006
    assert abs(ordered[-1] - pace['max']) < .006
    assert abs(ordered[int(.99 * count)] - tail['p99']) < .006
    assert sum(v > 50 for v in values) == pace['over50']
    assert sum(v > 100 for v in values) == tail['over100']
    outliers = [(start+i, ms) for i, ms in enumerate(values) if ms >= 50]
    assert len(outliers) == len(spikes)
    for (frame, ms), row in zip(outliers, spikes):
        assert frame == row['frame'] and abs(ms - row['ms']) < .006
    longest = max((len(list(chunk)) for high, chunk in groupby(values, key=lambda v: v >= 50) if high), default=0)
    def low(p):
        n = max(1, math.ceil(p * count))
        return round(n * 1000 / sum(ordered[-n:]), 2)
    # Include the entire final partial block. Weight each observation by its
    # duration when computing the share of time in slow frames. Also keep
    # block maxima and 99th percentiles so a late regression stays visible.
    width = max(1, math.ceil(count / 96))
    blocks = []
    for i in range(0, count, width):
        section = sorted(values[i:i + width])
        blocks.append(dict(first=start+i, n=len(section), high=round(section[-1], 2),
                           mean=round(sum(section) / len(section), 2),
                           p99=round(section[int(.99 * len(section))], 2),
                           slow=sum(v > 50 for v in section)))
    assert sum(b['slow'] for b in blocks) == pace['over50']
    assert sum(b['n'] for b in blocks) == count
    return dict(first=start, last=start+count-1, blocks=blocks,
                timeOver50pct=round(100 * sum(v for v in values if v > 50) / sum(values), 3),
                jitter95=round(sorted(abs(a-b) for a, b in zip(values, values[1:]))[int(.95*(count-1))], 2)
                if count > 1 else 0,
                fps=round(1000*count/sum(values), 2),
                worst1pctFPS=low(.01), worst01pctFPS=low(.001),
                over40=sum(v > 40 for v in values), over80=sum(v > 80 for v in values),
                consecutive50=longest, excess50ms=round(sum(max(v-50, 0) for v in values), 2))


def ownership(records, end):
    lead = Counter({'B': 0, '=': 0, 'R': 0})
    flips, occupied = Counter(), Counter()
    changes = []
    last = dict.fromkeys(FLAGS)
    living = Counter()
    previous = None
    for i, (t, state, b, r) in enumerate(records):
        duration = (records[i+1][0] if i+1 < len(records) else end) - t
        assert duration >= -.011
        duration = max(duration, 0)
        gap = state.count('B') - state.count('R')
        front = 'B' if gap > 0 else 'R' if gap < 0 else '='
        lead[front] += duration
        living['B'] += b*duration
        living['R'] += r*duration
        if front != '=' and front != previous:
            changes.append((t, front))
            previous = front
        for flag, owner in zip(FLAGS, state):
            if owner == '-':
                continue
            if last[flag] is not None and owner != last[flag]:
                flips[flag] += 1
            last[flag] = owner
            occupied[owner] += duration
    return dict(leadSeconds={k: round(v, 2) for k, v in lead.items()},
                meanNPCs={k: round(living[k]/end, 2) for k in SQUADS},
                flagSeconds={k: round(occupied[k], 2) for k in SQUADS},
                flips=[flips[f] for f in FLAGS],
                leadSwitches=max(0, len(changes)-1), leads=changes, last=records[-1][1])


def events(path):
    by_team = {s: Counter() for s in SQUADS}
    by_post = defaultdict(Counter)
    by_role = defaultdict(Counter)
    roster = set()
    occupants = defaultdict(set)
    room, sheltered = Counter(), Counter()
    last = None
    for line in path.read_text('utf8', errors='replace').splitlines():
        w = line.split()
        if not w:
            continue
        if w[0] == 'EVENT':
            _, t, squad, area, event, x, z = w
            by_team[squad][event] += 1
            if event in FIRE:
                by_post[area][squad] += 1
            last = event, squad
        elif w[0] == 'RIDE' and last:
            _, actor, role, ride, _ = w
            event, squad = last
            by_role[role][event] += 1
            roster.add((actor, squad))
            if event in RIDING:
                occupants[role].add(ride)
            last = None
        elif w[0] == 'ROOM' and w[3] in FIRE:
            room[w[2]] += 1
        elif w[0] == 'COVERED' and w[3] in FIRE:
            sheltered[w[2]] += 1
    return dict(actions=by_team, fireBySector=by_post, byRole=by_role,
                uniqueActors=len(roster), vehicles={k: len(v) for k, v in occupants.items()},
                roomFire=room, coveredFire=sheltered)


def digest(folder):
    report = {'id': folder.name}
    posts, spikes, steps = [], [], defaultdict(list)
    startup, costs, launch, traces = [], {}, {}, defaultdict(list)
    major = {'PACE', 'SETTLE', 'TAIL', 'SORTIES', 'PRESENT-ALL', 'TIMING', 'LANE-TEST',
             'GROUND', 'PANEL-RAYS', 'RESIDENT', 'CYCLES', 'GFX', 'PACING', 'LANE-INNER',
             'LANE-TYRES', 'LANE-SAMPLES', 'STONE-PRIME'}
    complete, capture = False, False
    pressure, zones, slots = {}, {}, defaultdict(set)
    first_warning = None
    with (folder/'player.log').open(encoding='utf8', errors='replace') as source:
        for line in source:
            lead = line.partition(' ')[0]
            if lead == 'POSTS':
                _, t, team, b, r = line.split()
                posts.append((float(t), team, int(b), int(r)))
            elif lead == 'POST-CONTACT':
                p = pressure[line.split()[1]] = items(line)
                assert abs(p['span'] - p['both'] - p['oneSide'] - p['clear']) < .04
                assert abs(p['span'] - p['bear'] - p['rabbit'] + p['both'] - p['clear']) < .04
            elif lead == 'ZONE-D':
                row = items(line)
                zones[row.pop('radius')] = row
            elif lead == 'DEPLOY':
                row = items(line)
                slots[row['team']].add(row['slot'])
            elif lead == 'CAMPAIGN':
                if line.startswith('CAMPAIGN complete'):
                    complete = True
                else:
                    report['campaign'] = line.strip()
            elif lead == 'SPIKE':
                spikes.append(items(line))
            elif lead == 'COST':
                row = items(line)
                if 'foot' in row:
                    report['cpu'] = row
                elif 'frame' in row:
                    costs[row['frame']] = row
            elif lead in {'METHOD', 'ENGINE', 'BIKEPLAN', 'WALKPLAN', 'HITKIND', 'DENT', 'FIXED'}:
                row = items(line)
                if 'ms' in row:
                    key = lead + '.' + str(row.get('stage', row.get('kind', '')))
                    steps[key].append(row['ms'])
                    if row['ms'] > 4:
                        traces[row['frame']].append((row['ms'], key))
            elif lead == 'PRESENT':
                row = items(line)
                if row['cpu'] >= 40 or row['present'] >= 20:
                    launch[row['observed']] = row
            elif lead == 'VALLEY' and ' HITCH ' in line:
                startup.append(items(line))
            elif lead in major:
                report[lead.lower()] = items(line)
            elif lead == 'ALBUM':
                capture = True
            elif not first_warning and re.search(r'Invalid campaign|\b\w+Exception:|Assertion failed|Crash!!!', line):
                first_warning = line.strip()
    report['error'] = first_warning
    report['complete'] = complete
    report['postContact'] = pressure
    report['zones'] = zones
    report['slots'] = {k: len(v) for k,v in slots.items()}
    assert complete and not capture and 'tail' in report and report['pace']['render'], folder
    if (folder/'intervals.bin').exists():
        report['intervals'] = samples(folder/'intervals.bin', report['pace'], spikes, report['tail'])
    report['ownership'] = ownership(posts, report['tail']['sim'])
    report.update(events(folder/'battle-events.log'))
    report['hot'] = {k: [len(v), round(sum(v), 2), max(v)] for k, v in steps.items()}
    report['hitches'] = startup
    for spike in spikes:
        f = spike['frame']
        spike['cost'] = costs.get(f, {})
        spike['jobs'] = sorted(traces.get(f, []), reverse=True)[:6]
        spike['previous'] = sorted(traces.get(f-1, []), reverse=True)[:3]
        spike['presentation'] = [launch[j] for j in range(f+1, f+6) if j in launch]
    report['peaks'] = sorted(spikes, key=lambda s:s['ms'], reverse=True)
    return report


def overview(d):
    p, t, o, e = d['pace'], d['tail'], d['ownership'], d['actions']
    z, c = d['zones'].get('flag30', {}), d['zones'].get('contact2', {})
    r = dict(run=d['id'], campaign=d.get('campaign'), n=p['n'], seconds=t['elapsed'],
             mean=p['mean'], median=t['p50'], p95=p['p95'], p99=t['p99'], p999=t['p999'],
             max=p['max'], over33=t['over33'], over50=p['over50'], over100=t['over100'],
             maxIntro=d.get('settle',{}).get('max'), flagMax=z.get('max'), flagN=z.get('n'),
             contactMax=c.get('max'), contactN=c.get('n'), last=o['last'], leadChanges=o['leadSwitches'],
             flips=' '.join(map(str, o['flips'])), bothSec=round(sum(x['both'] for x in d['postContact'].values()),2))
    timing = d.get('intervals', {})
    for key in ('fps', 'worst1pctFPS', 'worst01pctFPS', 'over40', 'over80', 'jitter95',
                'timeOver50pct', 'consecutive50', 'excess50ms'):
        r[key] = timing.get(key)
    sync = d.get('pacing', {})
    for key in ('vsync', 'queue', 'target', 'hz'):
        r[key] = sync.get(key)
    for k in SQUADS:
        r['lead'+k] = o['leadSeconds'][k]
        r['fire'+k] = sum(e[k][a] for a in FIRE)
        r['down'+k] = e[k]['down']
    return r


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('runs', nargs='+', type=Path)
    ap.add_argument('--out', type=Path)
    args = ap.parse_args()
    reports = [digest(folder) for folder in args.runs]
    rows = [overview(r) for r in reports]
    if args.out:
        args.out.mkdir(parents=True, exist_ok=True)
        for d in reports:
            (args.out/(d['id']+'.json')).write_text(json.dumps(d, ensure_ascii=False, indent=1), 'utf8')
        with (args.out/'campaigns.csv').open('w', encoding='utf-8-sig', newline='') as target:
            writer = csv.DictWriter(target, fieldnames=rows[0])
            writer.writeheader()
            writer.writerows(rows)
    for r in rows:
        print(r['run'],r['n'],r['mean'],r['p99'],r['max'],r['over50'],r['over100'],
              r['last'],r['leadChanges'],r['flips'],r['bothSec'],r['downB'],r['downR'])
    assert all(not d['error'] for d in reports), 'Review runtime errors before using results'


if __name__ == '__main__':
    main()
