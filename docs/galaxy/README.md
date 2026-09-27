# Painting the Milky Way

![The finished Milky Way in the game: a lavender band of star clouds crossing the sky, split by a dark dust lane](img/sky_core.jpg)

How the starscape in this project gets its galaxy: a glowing band of star clouds with dark dust lanes, generated once on the GPU and wrapped around the sky. Written for C# developers who have been nodding politely whenever someone says "fragment shader".

**Files:** [`GalaxySky.compute`](../../Assets/Scripts/Celestial/Shaders/Compute/Other/GalaxySky.compute) · [`Galaxy.shader`](../../Assets/Graphics/Materials/Galaxy.shader) · [`StarTest.cs`](../../Assets/Scripts/Game/StarTest.cs) · [`Star.shader`](../../Assets/Graphics/Materials/Star.shader)

> **Interactive version:** [`galaxy-tutorial.html`](galaxy-tutorial.html) is the same article with a live, in-browser version of the galaxy generator (sliders for band width, bulge, star clouds and dust). GitHub shows HTML files as source, so download it and open it in a browser (it expects the `img` folder next to it), or serve the `docs` folder with GitHub Pages.

---

Look up on a dark night far from a city and you'll see it: a faint river of light arching across the sky, clumpy in places, torn by dark rifts, brightest toward Sagittarius. That's our own galaxy seen edge-on from the inside. Our game had stars, but the sky felt like a screensaver. Space needed that river.

This walks through exactly how we built it, step by step, with the real code from the project. You don't need to know shaders already. If you can write a `for` loop in C# and you've dragged a material onto a mesh in Unity, you have everything you need.

## The plan, in one picture

The galaxy is two separate jobs:

1. **Paint it once.** A compute shader draws the whole galaxy into a big texture, a flat map of the sky. This runs once when the scene loads (or when you change a setting), so it can afford to be expensive.
2. **Show it every frame.** A tiny shader on a sphere around the camera looks up the right spot in that texture for each pixel on screen. This is cheap, because it only reads a texture.

The stars are a third, separate piece: little sprites scattered on the same sphere, with more of them packed into the band.

```mermaid
flowchart LR
    subgraph once["Once, on load or when a setting changes"]
        A["StarTest.cs<br/>sets parameters,<br/>calls Dispatch()"] --> B["GalaxySky.compute<br/>runs once per pixel<br/>of the sky map"]
        B --> C["RenderTexture<br/>3072 × 1536 sky map<br/>(longitude × latitude)"]
    end
    subgraph frame["Every frame"]
        D["Galaxy.shader<br/>on a sphere around<br/>the camera"] --> E["Screen<br/>stars and planets<br/>draw on top"]
    end
    C --> D
```

## Shaders for people who write C#

Here's the mental model that makes compute shaders click. Imagine you wanted to fill a `Texture2D` pixel by pixel on the CPU. You'd write a nested loop:

```csharp
for (int y = 0; y < height; y++)
{
    for (int x = 0; x < width; x++)
    {
        texture.SetPixel(x, y, GalaxyColourAt(x, y));
    }
}
```

A compute shader is *just the body of that loop*. You write the function that colours one pixel, and the GPU runs millions of copies of it at the same time. Instead of `x` and `y` loop counters, each copy is handed its own coordinates in a variable called `id`:

```hlsl
RWTexture2D<float4> Result;   // the texture we write into ("RW" = read/write)
uint width;
uint height;

[numthreads(8,8,1)]          // run in little 8×8 tiles of pixels
void CSMain(uint3 id : SV_DispatchThreadID)
{
    if (id.x >= width || id.y >= height)
    {
        return;              // tiles at the edge can hang off the texture
    }

    Result[id.xy] = float4(GalaxyColourAt(id.xy), 1);
}
```

`float4` is just a `Vector4`; `float3` is a `Vector3`. There's no `new`, no garbage collector, no classes, and a function can't call itself. `[numthreads(8,8,1)]` says the GPU should work in tiles of 8×8 pixels, which is why the C# side later divides the width by 8 when it asks for the work to start.

> **The one rule that matters:** every pixel is computed on its own, in parallel, with no idea what its neighbours are doing. You can't say "make this pixel a bit brighter than the one to its left". So everything we paint has to be a **formula of position**: give it a spot on the sky, and it tells you the colour there. The rest of this guide builds up that formula.

## Step 1: Flatten the sky into a rectangle

Our texture is a flat rectangle, but the sky is a sphere. The classic way to fold one onto the other is the one used for world maps: the **equirectangular projection**. Across the texture is longitude, −180° to +180°; up the texture is latitude, −90° to +90°.

The trick is to set this up in *galactic* coordinates, so the galaxy's disc lies exactly along latitude 0°, the horizontal middle of the image. Then "the band" is just "the middle stripe of the texture". We tilt the whole thing into place later.

![A sphere with longitude and latitude lines unrolls into a rectangle; the galactic plane is the horizontal centre line](img/sky_mapping.svg)

For each pixel we turn its position into longitude and latitude, and then into a 3D direction on the unit sphere. We need that direction for the noise later, because noise sampled on the sphere has no seams and doesn't pinch at the poles.

```hlsl
float lon = ((id.x + 0.5) / width  - 0.5) * 360;   // -180..180 degrees
float lat = ((id.y + 0.5) / height - 0.5) * 180;   //  -90..90 degrees
float lonRad = lon * PI / 180;
float latRad = lat * PI / 180;

// A point on a unit sphere
float3 dir = float3(cos(latRad) * sin(lonRad), sin(latRad), cos(latRad) * cos(lonRad));
```

The `+ 0.5` samples the centre of each pixel rather than its corner, which keeps the left and right edges of the texture from doubling up when they wrap around.

## Step 2: A band of light

The simplest galaxy is a glowing stripe that is brightest at latitude 0° and fades away above and below. The curve for "bright in the middle, fading smoothly to nothing" is the bell curve, a **Gaussian**:

```hlsl
float gaussian(float x, float sigma)
{
    return exp(-x * x / (2 * sigma * sigma));   // 1 at x = 0, falls smoothly towards 0
}

float band = gaussian(lat, bandWidth);        // bandWidth = 8 degrees
```

![Brightness against latitude: a narrow bell curve for the band and a wider, fainter one for the halo](img/gaussian.svg)

`sigma` is the width: about two thirds of the curve's area sits within one sigma of the centre, so `bandWidth = 8` means "most of the glow within 8° of the plane". The shader also adds a second, three-times-wider and much fainter Gaussian as a halo, so the band doesn't stop abruptly (the dashed curve).

![The sky map with only the band: a smooth horizontal stripe of light](img/stage1_band.jpg)
*After step 2: one Gaussian stripe. It's a start, but it looks like a neon tube.*

## Step 3: The bulge in the middle

Looking toward the galaxy's centre, you look through far more stars, so that part of the band is brighter and thicker. That's a second Gaussian, along longitude, centred on the galactic centre:

```hlsl
float fromCentre = abs(lon - centreLongitude);
fromCentre = min(fromCentre, 360 - fromCentre);   // shortest way round the circle
float bulge = gaussian(fromCentre, bulgeWidth);   // 1 at the centre, 0 far away

float bandSigma = bandWidth * (1 + bulge * 0.8);  // thicker near the centre
float band = gaussian(lat, bandSigma);
float glow = band * (1 + bulgeStrength * bulge);  // and brighter
```

Longitudes wrap: 170° and −170° are only 20° apart, not 340°. Without `min(fromCentre, 360 - fromCentre)` the bulge would be cut in half wherever it crossed the edge of the texture.

![The sky map with a bulge: the stripe swells into a bright oval at one longitude](img/stage2_bulge.jpg)
*After step 3: the band swells toward the galactic centre.*

## Step 4: Noise, the secret ingredient

The real Milky Way is broken into bright *star clouds*, with streaks and clumps. The tool for "natural-looking randomness that still varies smoothly" is **noise**:

- **Value noise:** a random number at every point of a 3D grid, smoothly blended in between. `noise(p)` gives a value between 0 and 1 that changes gently as you move.
- **Fractal noise (fbm):** several layers (*octaves*) stacked, each twice the frequency and half the strength of the last, for big shapes *and* fine detail.
- **Domain warping:** before sampling the noise at `p`, nudge `p` by *another* noise. Straight edges become swirls and streaks.
- **Ridged noise:** noise folded so its middle value becomes a sharp crest. Thin filaments, perfect for dust (step 5).

![Four noise tiles: value noise, fbm, domain-warped fbm, ridged noise](img/noise_gallery.png)
*Left to right: value noise, fbm (6 octaves), fbm with domain warping, ridged noise. Rendered with the same functions as the shader.*

fbm is a C# `for` loop you could have written yourself:

```hlsl
float fbm(float3 p, int octaves)
{
    float sum = 0;
    float amplitude = 0.5;
    for (int i = 0; i < octaves; i++)
    {
        sum += noise(p) * amplitude;
        p = p * 2.03 + 17.1;     // zoom in (and shift, so octaves don't line up)
        amplitude *= 0.5;        // each finer layer counts half as much
    }
    return sum;
}
```

The galaxy uses a warp vector, two layers of warped fbm (a large one deciding where the bright clouds are, a fine one giving them texture), and a sprinkle of grain for the unresolved stars:

```hlsl
float3 warp = float3(fbm(dir * cloudScale * 0.4, 3),
                     fbm(dir * cloudScale * 0.4 + 5.2, 3),
                     fbm(dir * cloudScale * 0.4 + 9.7, 3)) - 0.5;

float largeClouds = fbm(dir * cloudScale * 0.5 + warp, 4);
float fineClouds  = fbm(dir * cloudScale * 2.5 + warp * 2, 6);
float clouds = saturate((largeClouds * 0.55 + fineClouds * 0.45 - 0.5) * cloudContrast + 0.5);

float grain = noise(dir * 140 + 3.3) * 0.5 + noise(dir * 300 + 7.7) * 0.5;

// The band's edge wobbles too, so it isn't a perfect straight line
float band = gaussian(lat + warp.x * bandWidth * 0.8, bandSigma);
float glow = band * (0.25 + clouds * 1.4) * (1 + bulgeStrength * bulge) * (0.75 + grain * 0.5);
```

The noise is sampled with `dir`, the 3D direction, not the pixel's x and y. With x and y it would stretch near the poles (like Greenland on a world map) and have a seam where the left edge meets the right. `saturate(x)` is shader-speak for `Mathf.Clamp01(x)`; the `clouds` line is a contrast control, the same as an image editor's contrast slider.

![The sky map with star clouds: the band is broken into mottled, clumpy clouds](img/stage3_clouds.jpg)
*After step 4: the band breaks into star clouds with ragged, wobbling edges.*

## Step 5: Dust lanes

The most striking thing about the real Milky Way is the *dark* stuff: lanes of dust that block the light behind them. Dust is built from thin filaments (ridged noise), big soft patches (fbm, so the dust comes and goes along the band) and a darker rift down the middle. Dust doesn't add colour; it **subtracts light**:

```hlsl
float filaments = ridged(dir * dustScale + warp * 1.2, 6);
float dustBlobs = fbm(dir * dustScale * 0.3 + 2.3, 4);
float dustBand  = gaussian(lat + (dustBlobs - 0.5) * dustWidth * 2.5, dustWidth * (1 + bulge * 0.6));

float dust = saturate(filaments * 1.9 - 0.55) * saturate(dustBlobs * 2 - 0.4) * dustBand * dustStrength;
glow *= 1 - saturate(dust);    // where there's dust, less light gets through
```

![The sky map with dust: dark lanes cut through the bright star clouds](img/stage4_dust.jpg)
*After step 5. Look closely and you'll see a flaw: some lanes curl into loops that look a bit like handwriting, where the ridged noise's crests close into circles. Stretching the dust noise along the band (scaling longitude more than latitude) is the next fix on the list.*

## Step 6: Colour

Blend between three colours by brightness: blue at the faint edges, lavender through the band, and a warm white in the brightest part of the core.

```hlsl
float t = saturate(glow * 0.9);
float3 colour = lerp(edgeColour.rgb, bandColour.rgb, saturate(t * 1.6));
colour = lerp(colour, coreColour.rgb, saturate((t - 0.55) * 2.2) * (0.4 + bulge * 0.6));

// A faint, mottled sky so empty space isn't pure black
float3 sky = skyColour.rgb * (0.6 + fbm(dir * 2.0 + 40, 4) * 0.8);

Result[id.xy] = float4(sky + colour * glow * brightness, 1);
```

`lerp` is `Color.Lerp`. The `(0.4 + bulge * 0.6)` only lets the warm core colour appear near the galactic centre, so a random bright cloud far out in the band stays lavender.

## Step 7: Running it from C#

The C# side needs a `RenderTexture` the shader may write into, the parameters, and one `Dispatch`. From `StarTest.GenerateGalaxyTexture()`:

```csharp
var width = galaxyResolution;          // 3072
var height = width / 2;                // 360° across, 180° up

galaxyTexture = new RenderTexture(width, height, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
{
    enableRandomWrite = true,            // lets the compute shader write to it
    wrapModeU = TextureWrapMode.Repeat,  // longitude wraps around...
    wrapModeV = TextureWrapMode.Clamp,   // ...latitude doesn't
    filterMode = FilterMode.Bilinear
};
galaxyTexture.Create();

galaxyCompute.SetTexture(0, "Result", galaxyTexture);
galaxyCompute.SetInt("width", width);
galaxyCompute.SetInt("height", height);
galaxyCompute.SetFloat("bandWidth", bandWidth);
galaxyCompute.SetFloat("bulgeStrength", bulgeStrength);
// ...and so on for every parameter...
galaxyCompute.SetVector("bandColour", bandColour.linear);   // note: .linear!

// numthreads is 8×8, so we need width/8 × height/8 groups (rounded up)
galaxyCompute.Dispatch(0, Mathf.CeilToInt(width / 8f), Mathf.CeilToInt(height / 8f), 1);
```

- **`ARGBHalf`** stores 16-bit floats instead of 8-bit bytes. The galaxy is faint, and 8 bits would give visible banding in the dark gradients. Half floats also let the bright core go above 1.0 for HDR.
- **`.linear` on the colours.** Inspector colours are in gamma (sRGB) space, but shaders do their maths in linear space. Forget this and every colour comes out washed out or too dark.
- **Parameter names are strings.** `SetFloat("bandWidth", ...)` must match the shader's variable exactly. A typo gives no error; the value is just quietly zero.

## Step 8: Wrapping it around the sky

`StarTest` builds a sphere mesh around the camera and gives it `Galaxy.shader`. For each pixel of the sphere on screen, the shader works backwards through step 1: take the view direction, turn it into longitude and latitude, and read the texture there.

```hlsl
float4 frag(v2f i) : SV_Target
{
    // Rotate the view direction into galactic coordinates (the tilt of the galaxy)
    float3 d = normalize(mul((float3x3)worldToGalactic, normalize(i.dir)));

    float lon = atan2(d.x, d.z);           // -PI..PI
    float lat = asin(clamp(d.y, -1, 1));   // -PI/2..PI/2
    float2 uv = float2(lon / (2 * PI) + 0.5, lat / PI + 0.5);

    float3 galaxy = tex2Dlod(_GalaxyTex, float4(uv, 0, 0)).rgb * galaxyIntensity;
    return float4(galaxy, 1);
}
```

`worldToGalactic` tilts the galaxy relative to the solar system. It's built in C# from an ordinary Euler angle, `Matrix4x4.Rotate(Quaternion.Inverse(Quaternion.Euler(galacticPlaneEuler)))`, so you can swing the Milky Way around the sky from the Inspector.

> **The seam that shouldn't be there.** Why `tex2Dlod(..., 0)` instead of `tex2D`? GPUs pick a mip level by how fast the UV changes between neighbouring pixels. Where longitude jumps from +180° back to −180°, the UV leaps from 1 to 0 in a single pixel, the GPU picks the blurriest mip, and a thin line appears across the sky. `tex2Dlod` says "just use mip 0", and the line vanishes.

A few header settings make it behave like a sky rather than an object:

```hlsl
Tags { "Queue" = "Background" }   // drawn before everything else
ZWrite Off                        // never hides anything drawn later
Cull Off                          // we're inside the sphere, so draw its inside faces
Blend One One                     // add light, like real starlight
```

The sphere follows the camera: `StarTest` hooks `Camera.onPreCull` and moves it to the camera right before rendering, so the sky is effectively infinitely far away.

## Step 9: Stars in the band

On top of the glow sit individually visible stars, and a share of them are placed *in the band*, weighted toward the centre and thinned along the dust lane. That's rejection sampling on the CPU: pick a random spot, and keep it only if a random number says the band is dense enough there.

```csharp
var longitude = Random.Range(-180f, 180f);
var fromCentre = Mathf.DeltaAngle(longitude, galacticCentreLongitude);
var bulge = 1 + bulgeStrength * Mathf.Exp(-fromCentre * fromCentre / (2 * bulgeWidth * bulgeWidth));
if (Random.value * (1 + bulgeStrength) > bulge)
{
    continue;   // rejected: try again (the centre accepts far more often)
}

var latitude = GaussianRandom() * bandWidth;   // Box-Muller: a bell-curve random number
```

Each star is a tiny camera-facing quad sized in screen pixels by `Star.shader`, so stars stay crisp at any resolution instead of shrinking to nothing and shimmering.

![In-game, looking along the galactic band away from the centre](img/sky_band.jpg)
*In the game, looking 110° away from the galactic centre: fainter and bluer out here, just as the bulge Gaussian says it should be.*

## Two bugs worth learning from

**The flickering stars.** Stars should fade against a bright background, so each star samples last frame's image around itself and dims if the surroundings are bright. The first version *averaged* eight samples in a ring, and the stars flickered: last frame's image contains the *other stars*, so a neighbour under one sample dimmed this star, which changed the neighbour's samples next frame, and round it went. Taking the **minimum** of the eight samples fixed it: a genuinely bright sky is bright in every direction, but one star under one sample can no longer drag its neighbours around. The galaxy shader also subtracts its own brightness, so the Milky Way doesn't mistake itself for daylight.

**The dark blob in the Scene view.** That fade uses the Game camera's image, but the Scene view shares the same materials, so it read the *Game* view's image at its own screen positions and hid its stars in the shape of wherever the planet sat in the Game view. The fix is a global shader value set in `Camera.onPreCull`: 1 for the camera the image comes from, 0 for every other camera. One material can be drawn by several cameras in the same frame.

![A banded gas giant with the Milky Way rising behind it](img/planet_sky.jpg)

## Recap

1. A compute shader is the body of a per-pixel loop. Everything is a formula of position.
2. Map the sky to a rectangle in galactic coordinates, so the band is simply the middle stripe.
3. A Gaussian of latitude makes the band; a Gaussian of longitude makes the bulge.
4. Warped fractal noise breaks it into star clouds; ridged noise makes stringy dust, which subtracts light.
5. Colour by brightness, and pass colours to shaders with `.linear`.
6. Draw it every frame on a camera-following sphere with one texture read, using `tex2Dlod` to dodge the seam.

Next project ideas: fix the dust loops from step 5 by stretching the dust noise along the band, or add a faint, distant galaxy (a small elliptical smudge is just another Gaussian, in two dimensions).

---

*Built on [Sebastian Lague's Solar System](https://github.com/SebLague/Solar-System). Value noise after Inigo Quilez. The step images were rendered directly from `GalaxySky.compute` with parts of the formula switched off.*
