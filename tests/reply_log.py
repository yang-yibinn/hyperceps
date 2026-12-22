#!/usr/bin/env python3
"""
Hyperceps calls and reply sizes from the plugin's own log, for any client: Claude Code, Claude Desktop
or Codex. Claude Desktop keeps no transcript to read, so this is how its runs are measured; for the
others it gives the exact calls that run_stats.py and codex_stats.py read from the client's side.

The plugin logs "Tool call: TOOL" when a call arrives and "Tool reply: TOOL ACTION (topic T): N
characters, M ms" when it answers (Core/ReplyLog: names and sizes only, never text). It keeps the
last 500 log lines in memory, two per call, so clear it before a run and read it right after:

    .venv\\Scripts\\python tests\\reply_log.py --clear     before a run: empties the log
    .venv\\Scripts\\python tests\\reply_log.py             after the run: its calls

It only reads the log (gh_inspect(action='log')), never the document, so any open file is fine. Its
own call is left out.
"""

import argparse
import asyncio
import collections
import json
import re
import sys

from mcp import ClientSession
from mcp.client.streamable_http import streamable_http_client

DEFAULT_URL = "http://127.0.0.1:26930/mcp"
LOG_LINES = 500
REPLY = re.compile(r"^Tool reply: (?P<tool>[^\s:]+)(?: (?P<action>[^(:]+?))?(?: \(topic (?P<topic>[^)]*)\))?: "
                   r"(?P<chars>\d+) characters, (?P<ms>\d+) ms$")


def parse(entries):
    """Calls and replies from the log's entries (dicts with time and message), the reader's own call left out."""
    entries = list(entries)
    if entries and entries[-1].get("message") == "Tool call: gh_inspect":
        entries = entries[:-1]   # this script's own log read: its reply isn't written yet
    calls = sum(1 for e in entries if str(e.get("message", "")).startswith("Tool call: "))
    replies = []
    for e in entries:
        m = REPLY.match(str(e.get("message", "")))
        if m:
            replies.append({"time": e.get("time"), "tool": m["tool"], "action": (m["action"] or "").strip(),
                            "topic": m["topic"], "chars": int(m["chars"]), "ms": int(m["ms"])})
    return calls, replies


def in_order(replies):
    """The calls in the order they were answered, repeats in a row counted: shows whether the guide's
    editing topics came before the first change."""
    steps = []
    for r in replies:
        name = f"{r['tool']} {r['action']}".strip() + (f" ({r['topic']})" if r["topic"] else "")
        if steps and steps[-1][0] == name:
            steps[-1][1] += 1
        else:
            steps.append([name, 1])
    return ", ".join(name + (f" x{n}" if n > 1 else "") for name, n in steps)


def report(calls, replies, total):
    if total >= LOG_LINES:
        print(f"The log is full ({total} lines): older calls may be missing. Clear it before each run.")
    print(f"Hyperceps calls: {calls} received, {len(replies)} answered")
    by = collections.OrderedDict()
    for r in replies:
        key = f"{r['tool']} {r['action']}".strip()
        n, c = by.get(key, (0, 0))
        by[key] = (n + 1, c + r["chars"])
    print("| Tool and action | Calls | Reply characters |")
    print("| --- | --- | --- |")
    for key, (n, c) in sorted(by.items(), key=lambda kv: -kv[1][1]):
        print(f"| {key} | {n} | {c:,} |")
    if replies:
        print("In order: " + in_order(replies))
    all_chars = sum(r["chars"] for r in replies)
    guide = [r for r in replies if r["tool"] == "gh_inspect" and r["action"] == "skill"]
    guide_chars = sum(r["chars"] for r in guide)
    print(f"Reply characters: {all_chars:,}")
    if guide:
        share = f"{guide_chars / all_chars:.0%}" if all_chars else "-"
        print(f"Guide: {len(guide)} read{'s' if len(guide) > 1 else ''} ("
              + ", ".join(f"{r['time']} {r['topic'] or 'whole'} {r['chars']:,}" for r in guide)
              + f"), {guide_chars:,} characters, {share} of reply characters")
    else:
        print("Guide: not read")


async def run(args):
    async with streamable_http_client(args.url) as streams:
        async with ClientSession(streams[0], streams[1]) as session:
            init = await session.initialize()
            print(f"Connected to {init.server_info.name} {init.server_info.version}")
            result = await session.call_tool("gh_inspect", {"action": "log", "limit": LOG_LINES,
                                                            "clear": "true" if args.clear else "false"})
            data = json.loads(result.content[0].text)
            if not data.get("success"):
                print(f"The log could not be read: {data}")
                return 1
            if args.clear:
                print(f"Cleared the log ({data.get('total', 0)} lines). Start the run now.")
                return 0
            calls, replies = parse(data.get("entries", []))
            report(calls, replies, data.get("total", 0))
            return 0


def main():
    parser = argparse.ArgumentParser(description="Hyperceps calls and reply sizes from the plugin's log")
    parser.add_argument("--url", default=DEFAULT_URL)
    parser.add_argument("--clear", action="store_true", help="empty the log before a run")
    args = parser.parse_args()
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")
    try:
        return asyncio.run(run(args))
    except Exception as e:   # the plugin isn't running, or the port is wrong
        print(f"Could not talk to Hyperceps at {args.url}: {e!r}")
        print("Is Grasshopper open with the Hyperceps component on the canvas?")
        return 2


if __name__ == "__main__":
    sys.exit(main())
