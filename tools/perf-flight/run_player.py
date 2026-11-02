# Runs the standalone flight: python run_player.py builtin|urp label:night:bare[:seconds[:site]] ...
import os
import subprocess
import sys
import time

B = r'D:/Github/urp-spike-cache/'
which = sys.argv[1]
out = B + 'results'
os.makedirs(out, exist_ok=True)
for spec in sys.argv[2:]:
    p = spec.split(':')
    label = p[0]
    args = [B + f'builds/{which}/Heliopause.exe', '-screen-width', '1920', '-screen-height', '1080', '-screen-fullscreen', '0',
            '-logFile', f'{out}/{label}.log', '-spikeFlight', label, '-spikeOut', out]
    if p[1] == '1':
        args.append('-spikeNight')
    if p[2] == '1':
        args.append('-spikeBare')
    if len(p) > 3 and p[3]:
        args += ['-spikeSeconds', p[3]]
    if len(p) > 5:
        args += ['-spikeLamps', p[5]]
    if len(p) > 4:
        args += ['-spikeSite', p[4]] if p[4] else []
    t0 = time.time()
    proc = subprocess.Popen(args, cwd=os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))
    try:
        proc.wait(timeout=420)
    except subprocess.TimeoutExpired:
        proc.kill()
        print(label, 'timed out', flush=True)
    print(label, proc.returncode, f'{time.time() - t0:.0f} s', os.path.exists(f'{out}/{label}.txt'), flush=True)
print('set done')
