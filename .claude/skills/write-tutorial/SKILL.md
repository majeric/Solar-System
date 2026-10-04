---
name: write-tutorial
description: Write a step-by-step tutorial article in docs/ about a feature built in this project (a shader, a physics system, a generator, a tool), in the same style as docs/galaxy ("Painting the Milky Way"). Use when the user asks to write up, document as a tutorial, explain in an article, or "capture" some work the way the galaxy tutorial did.
---

# Writing a project tutorial

The model to follow is [`docs/galaxy/README.md`](../../../docs/galaxy/README.md) ("Painting the Milky Way") and its interactive twin `docs/galaxy/galaxy-tutorial.html`. Read the README in full before starting a new article; match its voice, structure and density rather than this summary.

A tutorial here is **the story of how one feature in this repo was built, told so a reader could rebuild it**, using the real code from the project.

Shorter tutorials also live inside journal articles, as a "Build it yourself" section after the story (Majeric, 2026-10-03): see the `journal-article` skill's tutorial layer, modelled on `docs/journal/autopilot.html#build-a-nav-ball`. The voice and rules below apply to both.

## Audience

C# developers who know Unity basics (scripts, materials, the Inspector) but not the specialist topic: shaders, orbital mechanics, rigidbody physics, procedural generation. Explain each specialist idea the first time it appears by mapping it onto something C# they already know. For example, "a compute shader is the body of a per-pixel `for` loop", "`saturate(x)` is `Mathf.Clamp01(x)`", "`lerp` is `Color.Lerp`".

## Before writing

1. **Find the feature's files** and read them fully: the scripts, shaders, prefabs and scene setup. Every code excerpt in the article must come from the real files, trimmed but not rewritten. Keep the names that are in the project.
2. **Find the story.** Check git history (`git log -- <files>`) and the conversation for what was tried, what broke, and why the final design won. The "bugs worth learning from" section needs real bugs, not invented ones.
3. **Split the feature into 5 to 10 steps**, where each step adds one idea and produces a visible or measurable change. Order them so the reader can stop after any step and have something working.
4. **Plan the images before writing.** Each step should end with a picture of its result. Render them from the real system with the later parts switched off, as the galaxy's `stage1_band` → `stage4_dust` were. Use SVG diagrams for concepts (curves, mappings, geometry) and in-game screenshots for the finished result. Put them all in `docs/<topic>/img/`.

## Article structure (`docs/<topic>/README.md`)

1. **`# Title`**: short and evocative, not "How X works" (e.g. "Painting the Milky Way").
2. **Hero image** of the finished result, with descriptive alt text.
3. **One-paragraph summary**: what it is, how it works in a clause, and who it's written for, with a light touch of humour.
4. **`**Files:**` line** linking each source file relative to the article, separated by ` · `.
5. **Interactive-version callout** (if there is one): a `>` blockquote pointing to the HTML file, noting that GitHub shows HTML as source so readers should download it or serve `docs` with GitHub Pages.
6. `---`, then a **motivating opening**: the real-world thing being imitated, and why the game needed it.
7. **"The plan, in one picture"**: the pieces and how they connect, as a numbered list plus a Mermaid `flowchart`. Separate "once" work from "every frame" work where that applies.
8. **A primer section** for the core concept, framed for C# developers, ending with a `> **The one rule that matters:**` callout.
9. **`## Step N: <plain-English name>`** sections. Each has:
   - the idea in a few sentences;
   - the real code excerpt (commented, trimmed with `// ...` where needed);
   - a short explanation of the non-obvious lines, especially the gotchas (a wrap-around, a units trap, a precision trap);
   - a result image with an italic caption: *After step N: what changed.* Name any remaining flaw honestly and say what the fix would be.
10. **Running it from C#** (or the equivalent wiring step): the Unity glue code, followed by a bullet list of gotchas such as formats, colour space and string-named parameters.
11. **"Two bugs worth learning from"** (or three): real bugs from building it. For each, give the symptom, the actual cause, the fix, and the general lesson. Bold the bug's name.
12. **`## Recap`**: a numbered list, one line per core idea.
13. **Next project ideas**: one or two concrete extensions, including any known flaw left unfixed.
14. `---` and an italic credit line: built on Sebastian Lague's Solar System, plus any algorithm credits, plus how the images were made.

## Voice

- **Warm, plain and concrete.** Short sentences. Use "we" for what the project did and "you" for the reader.
- **Explain the why behind every trick**, not just the what: why `+ 0.5`, why `tex2Dlod`, why the minimum rather than the average.
- **Admit flaws** in captions and in the recap. The galaxy article points out its "handwriting" dust loops.
- **Define jargon inline the first time,** in bold (**Gaussian**, **domain warping**), then use it freely.
- **No filler,** no marketing tone, and no "In this tutorial we will…" throat-clearing.
- **Units and numbers:** give real values from the project (`bandWidth = 8`, "3072 × 1536") so readers can reproduce the result.

## Interactive HTML version (`docs/<topic>/<topic>-tutorial.html`)

Build one whenever the feature has parameters worth playing with:

- The **same article text**, converted to HTML.
- **Self-contained:** one file, inline CSS and JS, no external scripts or CDNs. It only depends on the `img/` folder next to it.
- **Light and dark theme** via `prefers-color-scheme`.
- **A live demo:** a small JavaScript port of the core algorithm drawing to `<canvas>`, with sliders for the key parameters, placed at the step where those parameters are introduced. Keep the port faithful to the real code (same formulas and constants), and say so in the text.
- **Small illustrative canvases** where they help, like the galaxy's four noise tiles.
- It must work when opened straight from disk (`file://`).

## After writing

1. **Link the article from the root `README.md`,** under "Additions in this version", with a bold title link, a one-sentence description including who it's for, and a thumbnail image linking to the article.
2. **Check every link and image path** resolves relative to where the file lives.
3. **Check every code excerpt still matches the source.** If the code changed during writing, update the excerpt.
4. **Show the user the rendered article** (open the HTML version, or publish a preview) and ask for feedback before committing.
