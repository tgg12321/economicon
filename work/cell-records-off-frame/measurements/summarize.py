# SPDX-License-Identifier: AGPL-3.0-only
# Where each captured frame's CPU time went, out of the JSON run.ps1 writes: the caller's fill, the engine's
# pack and the rest of the frame (progress.md, T1).
import json, io, sys, statistics

for path in sys.argv[1:]:
    s = json.load(io.open(path, encoding='utf-8'))['scenarios'][0]
    h = s['frameHitches']
    print(f"{path}: median {s['medianNanoseconds']/1e6:.3f} ms, 99th {s['percentile99Nanoseconds']/1e6:.3f} ms, "
          f"max {s['maximumNanoseconds']/1e6:.3f} ms, hitches {s['hitches']}, bytes {s['allocatedBytes']}")
    print(f"  threshold {h['thresholdNanoseconds']/1e6:.1f} ms, over {h['overTheThreshold']}, captured {h['captured']}")
    rows = []
    for f in h['frames']:
        z = {q['name']: q['durationNanoseconds'] for q in f['cpuZones']}
        frame, fill, pack = z['frame'], z.get('planet:fill', 0), z.get('planet:replace', 0)
        rows.append((f['submittedFrame'], f['frameTimeNanoseconds'], frame, fill, pack, frame - fill - pack,
                     f['cpuTimeToSubmitNanoseconds']))
    for r in rows:
        print(f"  frame {r[0]:5d} interval {r[1]/1e6:6.3f} cpu {r[2]/1e6:6.3f} = fill {r[3]/1e6:6.3f} "
              f"({100*r[3]/r[2]:4.1f}%) + pack {r[4]/1e6:6.3f} ({100*r[4]/r[2]:4.1f}%) + rest {r[5]/1e6:6.3f} "
              f"({100*r[5]/r[2]:4.1f}%), of which submit {r[6]/1e6:.3f}")
    if rows:
        print(f"  medians of the captured: cpu {statistics.median(r[2] for r in rows)/1e6:.3f} ms, "
              f"fill {statistics.median(r[3] for r in rows)/1e6:.3f} ms, "
              f"pack {statistics.median(r[4] for r in rows)/1e6:.3f} ms, "
              f"rest {statistics.median(r[5] for r in rows)/1e6:.3f} ms; "
              f"worst cpu {max(r[2] for r in rows)/1e6:.3f} ms, worst pack {max(r[4] for r in rows)/1e6:.3f} ms")
