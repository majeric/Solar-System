# The URP look test in one project's editor: python run_look.py <project root> <label> [--day-only] [--night-only]
# Play at the elevator's base, make the town, then the fixed spots by night and by day (LookRun). Waits for the GPU's
# memory to be under 12 GB before starting, as the main editor comes first, and stops play whatever happens.
import os
import subprocess
import sys
import time

ROOT = sys.argv[1]
LABEL = sys.argv[2]
os.chdir(ROOT)
sys.path.insert(0, ROOT + '/tools')
import unity  # noqa


CLOUDS = 'foreach (PlanetEffects p in Resources.FindObjectsOfTypeAll<PlanetEffects>()) { p.displayClouds = %s; } return "clouds set";'


def gpu_mib():
    out = subprocess.run(['nvidia-smi', '--query-gpu=memory.used', '--format=csv,noheader,nounits'], capture_output=True, text=True).stdout
    return int(out.strip().split()[0])


def run(*a):
    return subprocess.run([sys.executable, 'tools/unity.py', '--who', 'look', *a], capture_output=True, text=True).stdout.strip()


def wait_for(code, done, limit):
    t0 = time.time()
    r = ''
    while time.time() - t0 < limit:
        r = unity.ev(code, quiet=True) or ''
        if done(r):
            break
        time.sleep(3)
    return r


if not unity.ev('return Application.dataPath;').replace('\\', '/').startswith(ROOT.replace('\\', '/')):
    sys.exit('this is not the project asked for')
while gpu_mib() > 12000:
    print('GPU memory', gpu_mib(), 'MiB: waiting', flush=True)
    time.sleep(30)
print('GPU memory at the start', gpu_mib(), 'MiB', flush=True)
print(run('open-scene', 'Assets/Scenes/LargeSolarSystem.unity', '--discard'), flush=True)
print(run('play'), flush=True)
try:
    print(run('--mine', 'site', 'elevator-base'), flush=True)
    print(unity.ev(CLOUDS % 'false'), flush=True)   # clouds misdraw on URP: off, like the spike's measured runs
    time.sleep(5)
    print(unity.ev('return TownLights.Make();'), flush=True)
    town = wait_for('return TownLights.Ready + " " + TownLights.Report;', lambda r: r.startswith('True'), 240)
    print(town, flush=True)
    if not town.startswith('True'):
        sys.exit('the town was not made')
    for name, height in (('night', -0.7), ('day', 0.75)):
        if ('--day-only' in sys.argv and name == 'night') or ('--night-only' in sys.argv and name == 'day'):
            continue
        print(unity.ev(f'return LookRun.SunTo({height}f);'), flush=True)
        print(wait_for('return LookRun.Done + " " + LookRun.Status;', lambda r: r.startswith('True'), 180), flush=True)
        print('GPU memory', gpu_mib(), 'MiB', flush=True)
        print(unity.ev(f'return LookRun.Begin("{LABEL}-{name}");'), flush=True)
        print(wait_for('return LookRun.Done + " " + LookRun.Status;', lambda r: r.startswith('True'), 400), flush=True)
        if name == 'night':
            # What the frame goes on: the same spots with the picture effects off, then the town's lights off too
            for variant, code in (('nolook', 'return UrpLook.Set(false, false, false);'), ('nolights', 'TownLights.MostLit = 0; return "town lights off";')):
                print(unity.ev(code), flush=True)
                time.sleep(2)
                print(unity.ev(f'return LookRun.Begin("{LABEL}-{name}-{variant}");'), flush=True)
                print(wait_for('return LookRun.Done + " " + LookRun.Status;', lambda r: r.startswith('True'), 400), flush=True)
            print('lamp choice ms', unity.ev('return TownLights.ChooseMs;'), flush=True)
            print(unity.ev('TownLights.MostLit = 230; return UrpLook.Set(true, true, true);'), flush=True)
finally:
    print(unity.ev('Time.timeScale = 1; return "clock back";'), flush=True)
    print(unity.ev(CLOUDS % 'true'), flush=True)
    print(run('--mine', 'stop'), flush=True)
print('look done', flush=True)
