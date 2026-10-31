---
name: research-before-solving
description: Before designing a fix or a new system in Heliopause, find how the real world and other games already solve it, list the options, then pick one. And when work is split into slices (layers, agents), visit where the slices meet and solve that seam on purpose. Use before any non-trivial fix, when a fix in one layer breaks another, or when briefing agents on separate parts of one place.
---

# Research before solving; solve the seams

Majeric (2026-10-25): "Part of problem solving is stopping and visiting where those slices meet and then focusing on
solving that intersecting problem. It also helps to take a step back and do a little research to itemise the
possible solutions before charging ahead... Before reinventing the wheel check to see if there's an existing
solution."

The lesson came from the railway: an agent "fixed" two lines that ran through each other by regrading one, and carved
a sheer-walled canyon through the fields. Real railways solved crossings long ago (bridges, tunnels, flying and
burrowing junctions, points, diamonds), and so have Transport Fever and Cities: Skylines. Looking first would have
picked a bridge in minutes.

## Before a fix or a new system

1. **Name the problem in plain words** ("two tracks cross at nearly the same height").
2. **How does the real world do it?** The trade (railway engineering, landscaping, architecture, game physics) usually
   has standard answers with known numbers (clearances, gradients, radii). Find them.
3. **How have other games done it?** Search for shipped games with the same problem (racing games and flight sims for
   streaming; Transport Fever, Cities: Skylines and OpenTTD for transport; No Man's Sky and Outerra for planets). Prefer
   primary sources: developer talks, blogs, official docs. Be polite to small sites (CLAUDE.md, "The web").
4. **Itemise the options** in a short list: each with what it is, who uses it, its cost, and how it fits Heliopause.
5. **Pick one, say why,** and only then write code. For anything bigger than a small fix, show Majeric the options
   list first.

Keep it proportionate: ten to thirty minutes for a real design question, none for a typo.

## Step back at checkpoints

Majeric (2026-10-25): "As an AI model, you tend to get tunnel vision. It's worth pausing and stepping back." Stop
and look at the whole before carrying on whenever:

- a problem is getting its second pass (one more pass on the same approach is a warning sign);
- a fix makes something else worse;
- a new round of agents is about to start.

Ask: is this the right problem? What does the whole place look like now? Is the split of work itself the cause? What
would someone seeing it fresh question first?

## Where slices meet

Work here is split by layer (plan, ground, countryside, settlements, rail, water, sites) and often by agent. Each
slice passes its own checks while the seams between them break:

- the countryside planted in rivers;
- ground patches cleared live cells, so everything popped;
- a rail fix carved a canyon through fields.

So:

- **List the seams** a change touches before starting: which other layers stand on, cut into, or read from this one.
- **Visit them:** render the places where layers meet (tunnel mouths, field edges at the railway, settlement
  edges, river banks) and look, from eye level and above, in daylight.
- **Give a seam an owner.** When a bug lives between layers, one agent owns that place end to end (plan, ground,
  geometry, behaviour) rather than each layer patching its side.
- **Pass the shared world check**, not only your own: no floaters, no clearance hits, no ground in tunnels, no
  cliffs steeper than allowed, and the standard daylight views (no tool does this for the current
  world yet: to-do `a-world-check-for-the`).
- **The coordinator reviews the pictures** before calling anything done, not just the agent's verdict.
