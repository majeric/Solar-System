# Runs SpikeFlight in the worktree's editor: python run_set.py label:night:bare[:seconds[:site]] ...
import os
import subprocess
import sys
import time

W = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
os.chdir(W)
sys.path.insert(0, W + '/tools')
import unity  # noqa


def run(*a):
    return subprocess.run([sys.executable, 'tools/unity.py', '--who', 'spike', *a], capture_output=True, text=True).stdout.strip()


for spec in sys.argv[1:]:
    p = spec.split(':')
    label, night, bare = p[0], p[1] == '1', p[2] == '1'
    seconds = p[3] if len(p) > 3 else '90'
    site = p[4] if len(p) > 4 else 'pad-space-elevator'
    print(label, run('play'), flush=True)
    print(unity.ev(f'return SpikeFlight.Run("{label}", {str(night).lower()}, {str(bare).lower()}, {seconds}f, "{site}");'), flush=True)
    t0 = time.time()
    while time.time() - t0 < 400:
        r = unity.ev('return SpikeFlight.Status + " | " + SpikeFlight.Done;', quiet=True) or ''
        if r.endswith('True'):
            break
        time.sleep(4)
    print(label, r, f'{time.time() - t0:.0f} s', flush=True)
    time.sleep(1)
    print(run('--mine', 'stop'), flush=True)
    time.sleep(3)
print('set done')
