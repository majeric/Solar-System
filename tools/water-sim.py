"""A numpy stand-in for WaterSurface.cginc: the sea's look iterated in seconds, without the shared editor.

It renders a patch of ocean seen from a camera h metres above a sphere of radius R, with the shader's own footprint,
roughness and Gerstner sum, and an approximate shading (a flat deep-water colour, a Fresnel sky term and the
specular glint, which is what the surface's regularity shows in). It is not a pixel-for-pixel copy - there is no
detail normal map, no depth colour and no foam - but it reproduces the look the eye judges, and it found the
corduroy's cause in 2026-10-21: each wave was bent by one noise field at the SWELL's scale, which bends the 24 m
swell but only shifts a 3 m chop wave bodily, so every short wave ran dead straight to the horizon.

    python3 tools/water-sim.py            # a ladder of heights with the shader's current settings

Cfg holds the shader's parameters plus the alternatives that were tried and rejected, so the next person can see
what did not work: bendMode 'global' (the old one field at the swell's scale), 'perwave1' (what the shader does
now: one noise lookup a wave turning the bearing of a push at its own scale), 'perwave' (two lookups, no better),
turnSpread (turning each wave's DIRECTION - wrong: in the planet's frame, k * dot(p, d) with d varying in space
adds a term growing with |p|, about 6 km, and the waves cancel into an oily mush), crestWobble and phaseNoise
(too weak), and fadeLo/fadeHi (widening the fade only moves the band, it does not remove it).

Needs numpy and PIL: run it with python3 (3.10), not the default python here.
"""

import numpy as np

R = 6000.0

LENS_CUR = np.array([1,0.795,0.531,0.448,0.331,0.231,0.198,0.136,0.103,0.085])
DIRS_CUR = np.array([
 [-0.2899,0.8466,0.4463],[-0.8183,0.2602,0.5124],[-0.3598,0.8890,-0.2833],
 [-0.0163,0.4147,0.9098],[-0.9833,0.0665,-0.1694],[0.3751,0.9265,-0.0289],
 [-0.4320,-0.2942,0.8525],[-0.4780,0.3718,-0.7958],[0.6616,0.4045,0.6315],
 [-0.7975,-0.5983,0.0776]])
GROUPFLIP_CUR = np.array([0,1,0,1,0,1,0,1,0,1.0])
TWIST = np.array([[0.6486,-0.5740,0.4998],[0.6821,0.7297,-0.0472],[-0.3376,0.3715,0.8649]])

def frac(x): return x - np.floor(x)

def whash(p):
    p = frac(p*0.3183099 + 0.1)*17.0
    return frac(p[...,0]*p[...,1]*p[...,2]*(p[...,0]+p[...,1]+p[...,2]))

def wnoise(x):
    i = np.floor(x); f = frac(x); f = f*f*(3-2*f)
    def H(dx,dy,dz): return whash(i+np.array([dx,dy,dz]))
    fx,fy,fz = f[...,0],f[...,1],f[...,2]
    a = H(0,0,0)+(H(1,0,0)-H(0,0,0))*fx
    b = H(0,1,0)+(H(1,1,0)-H(0,1,0))*fx
    c = H(0,0,1)+(H(1,0,1)-H(0,0,1))*fx
    d = H(0,1,1)+(H(1,1,1)-H(0,1,1))*fx
    return (a+(b-a)*fy) + ((c+(d-c)*fy)-(a+(b-a)*fy))*fz

def ss(a,b,x):
    t = np.clip((x-a)/(b-a),0,1); return t*t*(3-2*t)

class Cfg:
    swellLength=24.0; swellSteepness=0.5; waterGravity=9.81
    seaPatchScale=400.0; seaPatchiness=0.75; waveGroups=0.7; crestBend=0.5
    smoothness=0.927; skyReflection=0.6
    fadeLo=1.5; fadeHi=4.0
    windFloor=0.3; windGain=1.4; bandMix=0.6
    lens=LENS_CUR; dirs=DIRS_CUR; groupFlip=GROUPFLIP_CUR
    lostGain=0.5
    mask=np.ones(10)
    bendMode='perwave1' # what the shader does: one lookup a wave, at its own scale ('global' = the old way)
    crossAngle=0.0      # degrees: split each wave into a pair at +/- this
    bendField=2.5       # per-wave warp: the noise field's size in wavelengths
    bendAmp=3.0         # per-wave warp: the push in wavelengths (times crestBend)
    turnSpread=0.0      # degrees: each wave's direction turned region by region at its own scale
    turnField=3.0       # that field's size in wavelengths
    phaseNoiseAmp=0.0   # cycles: a scalar noise added to each wave's phase (one lookup per wave)
    phaseNoiseField=2.5 # the phase noise's field size in wavelengths
    wobbleAmp=0.0       # radians of phase wobble across the crest
    wobbleScale=0.37    # the wobble's wavenumber over the wave's own

def roughness(p, c):
    q = p@TWIST.T/max(c.seaPatchScale,1)
    gust = wnoise(q)*0.65 + wnoise(q*2.7+19.1)*0.35
    return (1-c.seaPatchiness) + c.seaPatchiness*(0.15+1.7*ss(0.38,0.62,gust))

def swell(p, up, t, fp, rough, c):
    tilt = np.zeros_like(p); lift = np.zeros(p.shape[:-1]); total = np.zeros(p.shape[:-1])
    lost = np.zeros(p.shape[:-1])
    east = np.stack([up[...,2], np.zeros_like(up[...,0]), -up[...,0]],-1)
    east = east/np.maximum(np.linalg.norm(east,axis=-1,keepdims=True),1e-6)
    north = np.cross(up,east)
    q = p@TWIST.T
    turn = (wnoise(q/(max(c.seaPatchScale,1)*4)+7.3)-0.5)*2.6
    wind = east*np.cos(turn)[...,None] + north*np.sin(turn)[...,None]
    bendQ = q/(c.swellLength*1.5)
    push = np.stack([wnoise(bendQ+3.1), wnoise(bendQ+11.7)],-1)-0.5
    bent = p + (east*push[...,0:1] + north*push[...,1:2])*(c.crestBend*c.swellLength*1.6)
    groupQ = q/c.swellLength
    gC = wnoise(groupQ/6+31.7); gM = wnoise(groupQ/2.2+53.1); gF = wnoise(groupQ/0.8+71.9)
    n = len(c.lens)
    for i in range(n):
        d = c.dirs[i]
        wl = c.swellLength*c.lens[i]
        along = d - up*np.sum(d*up,-1,keepdims=True)
        al = np.linalg.norm(along,axis=-1)
        k = 2*np.pi/wl
        cyc = np.sqrt(c.waterGravity*k)/(2*np.pi)
        band = i/(n-1.0)
        gn = np.where(band<0.5, gC+(gM-gC)*(band*2), gM+(gF-gM)*(band*2-1))
        gn = gn*(1-c.groupFlip[i]) + (1-gn)*c.groupFlip[i]
        group = (1-c.waveGroups) + c.waveGroups*(0.15+1.7*ss(0.35,0.65,gn))
        windward = np.sum(along*wind,-1)/np.maximum(al,1e-4)
        windward = (c.windFloor+c.windGain*windward**2)*(1-band*c.bandMix) + band*c.bandMix
        slope = c.swellSteepness/n*rough*group*windward*c.mask[i]
        keep = ss(c.fadeLo,c.fadeHi, wl/np.maximum(fp,1e-4))*np.clip(al*3-0.3,0,1)
        if c.bendMode == 'perwave1':
            # one lookup: the noise is the push's bearing, the push's length is fixed
            a1 = wnoise(q/(wl*c.bendField) + i*13.7)*2*np.pi
            bi = p + (east*np.cos(a1)[...,None] + north*np.sin(a1)[...,None])*(c.crestBend*wl*c.bendAmp)
        elif c.bendMode == 'perwave':
            bq = q/(wl*c.bendField) + (i*13.7)
            pu = np.stack([wnoise(bq+3.1), wnoise(bq+11.7)],-1)-0.5
            bi = p + (east*pu[...,0:1] + north*pu[...,1:2])*(c.crestBend*wl*c.bendAmp)
        else:
            bi = bent
        if c.turnSpread > 0:
            u0 = along/np.maximum(al,1e-6)[...,None]
            v0 = np.cross(up,u0)
            ta = (wnoise(q/(wl*c.turnField) + i*13.7)-0.5)*2*np.radians(c.turnSpread)
            along = (u0*np.cos(ta)[...,None] + v0*np.sin(ta)[...,None])*al[...,None]
            dloc = along/np.maximum(al,1e-6)[...,None]
        else:
            dloc = d
        phase = k*np.sum(bi*dloc,-1) - frac(t*cyc)*2*np.pi + i*1.7
        if c.phaseNoiseAmp > 0:
            phase = phase + (wnoise(q/(wl*c.phaseNoiseField) + i*13.7)-0.5)*2*np.pi*c.phaseNoiseAmp
        if c.wobbleAmp > 0:
            perp = np.cross(up, along/np.maximum(al,1e-6)[...,None])
            across = np.sum(p*perp,-1)
            phase = phase + c.wobbleAmp*(np.sin(k*c.wobbleScale*across + i*2.1)
                                         + 0.6*np.sin(k*c.wobbleScale*0.41*across + i*5.3))
        if c.crossAngle > 0:
            a = np.radians(c.crossAngle)
            u = along/np.maximum(al,1e-6)[...,None]
            v = np.cross(up,u)
            for sgn, off in ((1, 0.0), (-1, 2.3)):
                du = u*np.cos(a) + v*(sgn*np.sin(a))
                ph = k*np.sum(bi*du,-1) - frac(t*cyc)*2*np.pi + i*1.7 + off
                ss_, cs_ = np.sin(ph), np.cos(ph)
                tilt = tilt + du*(slope*keep*cs_*0.707)[...,None]
                lift = lift + slope*keep*ss_*0.707
            s = 0; co = 0
        else:
            s = np.sin(phase); co = np.cos(phase)
            tilt = tilt + along*(slope*keep*co)[...,None]
            lift = lift + slope*keep*s
        total = total + slope*keep
        lost = lost + slope*(1-keep)
    limit = np.minimum(1, 0.85/np.maximum(total,1e-4))
    nrm = up*(1-lift*limit)[...,None] - tilt*limit[...,None]
    return nrm/np.linalg.norm(nrm,axis=-1,keepdims=True), lost

def render(h=40.0, t=12.0, w=800, hgt=450, fov=70.0, pitch=None, c=Cfg, sunAz=35.0, sunEl=30.0, aa=1):
    cam = np.array([0.0, R+h, 0.0])
    horizonDip = np.degrees(np.arctan2(np.sqrt(2*R*h), R))
    if pitch is None: pitch = -horizonDip - 8.0     # horizon in the upper third
    f = 1/np.tan(np.radians(fov/2))
    ys, xs = np.mgrid[0:hgt*aa, 0:w*aa]
    ndx = ((xs+0.5)/(w*aa)*2-1)*(w/hgt)/f
    ndy = -((ys+0.5)/(hgt*aa)*2-1)/f
    fwd = np.array([np.cos(np.radians(pitch)),np.sin(np.radians(pitch)),0.0])
    right = np.array([0.0,0.0,-1.0])
    upv = np.cross(fwd,right)
    d = fwd + right*ndx[...,None] + upv*ndy[...,None]
    d = d/np.linalg.norm(d,axis=-1,keepdims=True)
    b = 2*np.sum(cam*d,-1); cc = np.dot(cam,cam)-R*R
    disc = b*b-4*cc
    hit = disc > 0
    sq = np.sqrt(np.maximum(disc,0))
    tt = (-b-sq)/2
    hit &= tt > 0
    tt = np.where(hit, tt, 1.0)
    p = cam + d*tt[...,None]
    up = p/np.linalg.norm(p,axis=-1,keepdims=True)
    pixelAngle = 2/(f*hgt)
    fp = tt*pixelAngle/np.maximum(np.abs(np.sum(d*up,-1)),0.08)
    rough = roughness(p, c)
    nrm, lost = swell(p, up, t, fp, rough, c)
    # sun in the local frame of the view (fixed world direction)
    sa, se = np.radians(sunAz), np.radians(sunEl)
    sun = np.array([np.cos(se)*np.cos(sa), np.sin(se), np.cos(se)*np.sin(sa)])
    hvec = sun - d
    hvec = hvec/np.maximum(np.linalg.norm(hvec,axis=-1,keepdims=True),1e-6)
    ang = np.arccos(np.clip(np.sum(hvec*nrm,-1),-1,1))
    width = np.sqrt((1-c.smoothness)**2 + lost*lost*c.lostGain)
    e = ang/np.maximum(width,1e-4)
    spec = np.exp(-e*e)*(1-c.smoothness)/np.maximum(width,1e-4)
    lam = np.clip(np.sum(nrm*sun,-1),0,1)
    base = np.array([0.045,0.10,0.19])
    sky = np.array([0.35,0.52,0.66])
    fres = 0.02+0.98*(1-np.clip(np.sum(-d*nrm,-1),0,1))**5
    col = base*(0.35+0.65*lam)[...,None] + sky*(fres*c.skyReflection)[...,None] + np.array([1.0,0.98,0.9])*spec[...,None]
    col = np.where(hit[...,None], col, np.array([0.55,0.68,0.70]))
    if aa > 1:
        col = col.reshape(hgt,aa,w,aa,3).mean(axis=(1,3))
        fp = fp.reshape(hgt,aa,w,aa).mean(axis=(1,3))
        hit = hit.reshape(hgt,aa,w,aa).any(axis=(1,3))
    return np.clip(col,0,1), fp, hit

def save(img, path):
    from PIL import Image
    Image.fromarray((np.clip(img,0,1)**(1/2.2)*255).astype(np.uint8)).save(path)


if __name__ == "__main__":
	from PIL import Image, ImageDraw
	tiles = []
	for h in [1.8, 10, 25, 40, 60, 100, 300]:
		img, _, _ = render(h=h)
		save(img, "water-sim-tile.png")
		tile = Image.open("water-sim-tile.png").resize((640, 360))
		ImageDraw.Draw(tile).text((8, 8), f"{h} m up", fill=(255, 255, 0))
		tiles.append(tile)
	w, hh = tiles[0].size
	sheet = Image.new("RGB", (w * 2, hh * 4))
	for i, tile in enumerate(tiles):
		sheet.paste(tile, ((i % 2) * w, (i // 2) * hh))
	sheet.save("water-sim.png")
	print("wrote water-sim.png")
