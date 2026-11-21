"""Counts Majeric's prompts in the Claude Code session transcripts, per day (Pacific time) and per session, the way
the journal's By the Numbers counts them: typed messages and those sent while Claude was working (once, though the
transcript records them twice), leaving out tool results, notices, slash commands, interruptions and agents' messages.
A message the app wrapped in notices (system-reminder blocks before Majeric's words) is judged by his words; a turn the
app marks as not typed by a person (a task one session gave another, an event) is left out. Also prints the sessions,
the agents' transcripts, Claude's replies and the tokens.
    python tools/prompt-stats.py
"""
import json, glob, os, re, collections, datetime
# (the project's session folder: this machine's, or the one the first two months were counted from)
D = next((d for d in (os.path.expanduser("~/.claude/projects/F--Github-Majeric-Solar-System"),
    r"C:/Users/Jeremy Denton/.claude/projects/D--Github-Majeric-Solar-System") if os.path.isdir(d)), None)
REMINDER = re.compile(r"<system-reminder>.*?</system-reminder>", re.S)
NOT = ("<task-notification", "<agent-message", "Another Claude session", "<cross-session", "<command-name>", "<command-message>", "[Request interrupted", "<local-command", "<bash-input>", "<bash-stdout>", "Caveat:", "This session is being continued", "<system-reminder>")
def pacific(ts):
    # (summer time ended at 09:00 UTC on 1 November 2026: seven hours behind before it, eight after)
    utc = datetime.datetime.fromisoformat(ts.replace("Z", "+00:00")).replace(tzinfo=None)
    return utc - datetime.timedelta(hours=7 if utc < datetime.datetime(2026, 11, 1, 9) else 8)
def text_of(c):
    if isinstance(c, str): return c
    if isinstance(c, list):
        parts = []
        for x in c:
            if isinstance(x, dict) and x.get("type") == "text": parts.append(x.get("text", ""))
            if isinstance(x, dict) and x.get("type") == "image": parts.append("[image]")
        return " ".join(parts)
    return ""
def genuine(t):
    t = REMINDER.sub("", t).strip()
    return t and not any(t.startswith(n) for n in NOT)
out = []
for p in sorted(glob.glob(D + "/*.jsonl")):
    sid = os.path.basename(p)[:8]
    seen = {}
    for line in open(p, encoding="utf-8"):
        try: o = json.loads(line)
        except Exception: continue
        ts = o.get("timestamp")
        if not ts: continue
        t = None
        if o.get("type") == "user" and not o.get("isMeta") and not o.get("isCompactSummary"):
            c = o.get("message", {}).get("content")
            if isinstance(c, list) and any(isinstance(x, dict) and x.get("type") == "tool_result" for x in c): continue
            # (newer transcripts say who began the turn: only a person's count)
            if o.get("turnOrigin") not in (None, "human"): continue
            t = text_of(c)
        elif o.get("type") == "attachment" and o["attachment"].get("type") == "queued_command":
            t = text_of(o["attachment"].get("prompt", ""))
        if t is None or not genuine(t): continue
        key = REMINDER.sub("", t).strip()[:200]
        when = pacific(ts)
        # the same prompt recorded twice (queued, then delivered) within a few minutes counts once
        if key in seen and (when - seen[key]).total_seconds() < 1800: continue
        seen[key] = when
        out.append((when, sid, key))
out.sort()
print("prompts", len(out))
print(sorted(collections.Counter(x[0].strftime("%m-%d") for x in out).items()))
print(collections.Counter(x[1] for x in out).most_common())
print("first", out[0][0], "last", out[-1][0])
