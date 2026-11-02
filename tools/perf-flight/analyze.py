# Summaries of SpikeFlight's tsv files: python analyze.py folder label ...
import csv
import statistics as st
import sys

folder = sys.argv[1]


def pct(v, q):
    v = sorted(v)
    return v[int(len(v) * q)] if v else 0


print('label phase frames fps | dt mean p95 | main mean p95 | render mean | gpu mean p95 | loop mean p95 | >30 >50 | draws setpass batches Mtris')
for label in sys.argv[2:]:
    rows = list(csv.DictReader(open(f'{folder}/{label}.tsv'), delimiter='\t'))
    for phase in ('hold', 'fly'):
        r = [x for x in rows if x['phase'] == phase]
        r = r[3:]
        g = lambda k: [float(x[k]) for x in r]
        dt, main, ren, gpu, loop = g('dt_ms'), [x for x in g('cpu_main_ms') if x > 0], g('cpu_render_ms'), [x for x in g('gpu_ms') if 0 < x < 1000], g('loop_ms')
        print(f"{label:18s} {phase:4s} {len(r):5d} {1000 / st.mean(dt):5.0f} | {st.mean(dt):5.1f} {pct(dt, .95):5.1f} | {st.mean(main):5.1f} {pct(main, .95):5.1f} | {st.mean(ren):5.1f} | {st.mean(gpu):5.1f} {pct(gpu, .95):5.1f} | {st.mean(loop):5.1f} {pct(loop, .95):5.1f} | {sum(x > 30 for x in dt):3d} {sum(x > 50 for x in dt):3d} | {st.mean(g('draws')):6.0f} {st.mean(g('setpass')):5.0f} {st.mean(g('batches')):6.0f} {st.mean(g('tris')) / 1e6:5.2f}")
