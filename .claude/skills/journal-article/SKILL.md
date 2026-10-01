---
name: journal-article
description: Write a new article for Heliopause's development journal (docs/journal) - the page structure, story-telling with setup, glance figures, inline SVG diagrams that work in both themes, the index card and pager links, checking it renders, and republishing. Use when Majeric asks to update the journal or write up a piece of work.
---

# A journal article

The journal is `docs/journal/`: one HTML page per article, `journal.css` and `journal.js` shared, a card for each on
`index.html`. Read two recent articles first (`generator.html`, `air.html`) and copy their structure exactly.

## Rules

- "Update the journal" means **new articles for new work**. Append to an old one only for a small addition to its
  own feature.
- Credit Majeric by name. Quote them where their words started the work.
- **Tell problems as stories:** what we were doing, what we expected, what happened (how it was noticed), what we
  suspected and tried, the cause, the fix, the lesson. No symptom/cause/fix lists.
- Honest about what's unfinished or unverified.
- Numbers from the real work (line counts, timings, triangle counts), code excerpts trimmed from the real files.

## Page structure

`<nav class="topbar">` (back to the journal, a kicker), `<header class="hero">` (an image with full alt text, eyebrow,
h1, a dek of 2-3 sentences), then `<main class="page">` with `<div class="col">` sections: `.glance` (four big
figures), `p.files`, the story in h2 sections, figures (`figure.wide` for diagrams), a Recap list, `nav.pager`
(previous / next), `p.credit`.

## Diagrams

Inline SVG with classes styled from the journal's tokens (`var(--surface)`, `--line`, `--ink`, `--muted`, `--accent`,
`--warm`, `--faint`), so they work in both themes; never hard-coded colours. A viewBox with room for labels, `.small`
text for notes, arrow markers with explicit fills, a `min-width` and `overflow-x: auto` wrapper. Check monospace text
fits its boxes (it runs wide: 13 px headings, 10 px small).

## Wiring it in

- A hub image in `img/hub/` (crop an existing render or map with PIL), a card on `index.html` after the last.
- The previous last article's pager "next" points to the new one.

## Checking

Serve `docs/` (`.claude/launch.json` "docs", port 8765) and render with headless Chrome:
`chrome --headless=new --hide-scrollbars --force-dark-mode --user-data-dir=<temp> --window-size=1280,5600 --screenshot=<png> http://localhost:8765/journal/<page>.html`,
slice the tall image with PIL and look at every diagram. The browser pane's screenshots time out when the app is
hidden. Send Majeric a screenshot.

## Publishing

The journal is also an artifact (https://claude.ai/artifact/CjExLBUPbjjuSLBkfHZjvG): republish with the Artifact tool,
`url` set, `file_path` docs/journal/index.html, and `files` mapping each new or changed page and image
(e.g. `{"generator.html": "docs/journal/generator.html", "img/hub/generator.jpg": "docs/journal/img/hub/generator.jpg"}`).
Only when Majeric asks.
