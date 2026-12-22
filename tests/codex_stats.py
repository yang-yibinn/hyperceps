#!/usr/bin/env python3
"""
Measure benchmark runs from Codex session logs, as run_stats.py does for Claude Code exports: time,
model responses, tool calls, tokens, characters the model saw from tools, and how it read the
Hyperceps guide.

Codex keeps one log per conversation in ~/.codex/sessions/YYYY/MM/DD/rollout-*.jsonl. A Codex Desktop
conversation can also write logs for its reviewers; --find lists them so you can pick the main one.
The logs carry account identifiers: this script prints only counts and the request's text.

Usage (from the repository folder):
    .venv\\Scripts\\python tests\\codex_stats.py --find "Explain what the current"
    .venv\\Scripts\\python tests\\codex_stats.py LOG --request "Check the Hyperceps" --last "Are there any errors"
    .venv\\Scripts\\python tests\\codex_stats.py LOG1 LOG2 --request "Check the Hyperceps" --last "Are there any errors"

--request and --last work as in run_stats.py: the run starts at the last message containing --request
(default: the last message) and runs to the reply to the first later message containing --last.

Codex often calls Hyperceps from inside its code tool (exec), several calls per script, and stores
results in variables. The log keeps the code and what it printed, not each Hyperceps call, so
"naming Hyperceps" counts code-tool calls whose code names Hyperceps; a call through a helper the code
stored earlier is not seen. Exact Hyperceps calls and
reply sizes come from the plugin's log (tests/reply_log.py). "Seen" is what the code printed, which is
what reached the model.

Tokens: each model response reports input (cached included), cached input, cache writes and output
(reasoning included). Cost-weighted uses run_stats.py's weights (fresh input 1, cache write 1.25,
cache read 0.1, output 5) so the two are comparable; an account's prices may differ.
"""

import argparse
import json
import os
import re
import sys

COST_WEIGHTS_TEXT = "fresh input 1, cache write 1.25, cache read 0.1, output 5"
REVIEW_START = "The following is the Codex agent history"
GUIDE = re.compile(r"""action\s*:\s*["'`]skill["'`]""")
TOPIC = re.compile(r"""topic\s*:\s*["'`]([^"'`]*)["'`]""")


class RunError(Exception):
    pass


def load(path):
    if not os.path.exists(path):
        raise RunError(f"{path}: not found")
    records = []
    with open(path, encoding="utf-8") as f:
        for line in f:
            try:
                records.append(json.loads(line))
            except json.JSONDecodeError:
                continue
    return records


def text_of(content):
    if isinstance(content, str):
        return content
    if isinstance(content, list):
        return "".join(c.get("text", "") for c in content if isinstance(c, dict))
    return ""


def prompt_text(rec):
    """What the person sent, or None. Codex puts its own context in user messages wrapped in tags."""
    p = rec.get("payload") or {}
    if rec.get("type") != "response_item" or p.get("type") != "message" or p.get("role") != "user":
        return None
    text = text_of(p.get("content")).strip()
    return None if not text or text.startswith("<") else text


def measure(records, request=None, last=None):
    prompts = [(i, t) for i, t in ((i, prompt_text(r)) for i, r in enumerate(records)) if t]
    if not prompts:
        raise RunError("No typed messages found in this log.")
    if request:
        matches = [(i, t) for i, t in prompts if request.lower() in t.lower()]
        if not matches:
            raise RunError(f"No message containing {request!r}. Messages: "
                           + "; ".join(" ".join(t.split())[:60] for _, t in prompts))
        start, text = matches[-1]
    else:
        start, text = prompts[-1]
    final = start
    if last:
        after = [i for i, t in prompts if i > start and last.lower() in t.lower()]
        if after:
            final = after[0]
        elif last.lower() not in text.lower():
            raise RunError(f"No message containing {last!r} after the request.")
    later = [i for i, _ in prompts if i > final]
    end = later[0] if later else len(records)
    rounds = sum(1 for i, _ in prompts if start <= i <= final)

    usage = {"input_tokens": 0, "cached_input_tokens": 0, "cache_write_input_tokens": 0,
             "output_tokens": 0, "reasoning_output_tokens": 0}
    responses, ms, model, effort = 0, 0, None, None
    # The model and effort in force during the run: the last settings record before its end, which
    # Codex may write just before the request.
    for rec in records[:end]:
        if rec.get("type") == "turn_context":
            p = rec.get("payload") or {}
            model, effort = p.get("model") or model, p.get("effort") or effort
    calls, outputs = {}, {}
    order = []
    for rec in records[start:end]:
        p = rec.get("payload") or {}
        kind = p.get("type")
        if rec.get("type") == "token_usage_record":
            responses += 1
            for k in usage:
                usage[k] += (p.get("usage") or {}).get(k) or 0
        elif kind == "task_complete":
            ms += p.get("duration_ms") or 0
        elif kind in ("custom_tool_call", "function_call"):
            calls[p.get("call_id")] = (p.get("name") or "?", p.get("input") or p.get("arguments") or "")
            order.append(p.get("call_id"))
        elif kind in ("custom_tool_call_output", "function_call_output"):
            out = p.get("output")
            outputs[p.get("call_id")] = text_of(out) if not isinstance(out, dict) else text_of(out.get("content"))

    code_calls = touching = direct = seen = 0
    guide = []
    for cid in order:
        name, code = calls[cid]
        code = code if isinstance(code, str) else json.dumps(code)
        out = outputs.get(cid, "")
        seen += len(out)
        if "hyperceps" in name:
            direct += 1
        else:
            code_calls += 1
            touching += "hyperceps" in code
        if GUIDE.search(code) or ("hyperceps" in name and name.endswith("gh_inspect") and '"skill"' in code):
            topic = TOPIC.search(code)
            guide.append({"topic": (topic.group(1) if topic else "") or "whole", "seen": len(out)})

    fresh = usage["input_tokens"] - usage["cached_input_tokens"] - usage["cache_write_input_tokens"]
    weighted = (fresh + 1.25 * usage["cache_write_input_tokens"] + 0.1 * usage["cached_input_tokens"]
                + 5 * usage["output_tokens"])
    return {"request": text, "rounds": rounds, "seconds": ms / 1000, "model": model, "effort": effort,
            "responses": responses, "usage": usage, "fresh": fresh, "weighted": weighted,
            "code_calls": code_calls, "touching": touching, "direct": direct, "seen": seen, "guide": guide}


def mmss(seconds):
    minutes, secs = divmod(int(round(seconds)), 60)
    return f"{minutes}:{secs:02d}"


def tokens(n):
    return f"{n / 1e6:.2f}M" if n >= 1e6 else f"{n / 1e3:.0f}k"


def guide_cell(m):
    g = m["guide"]
    return "-" if not g else f"{len(g)}: {'+'.join(x['topic'] for x in g)} (seen {sum(x['seen'] for x in g):,})"


def print_run(m):
    u = m["usage"]
    print(f"Request: {' '.join(m['request'].split())[:120]}")
    print(f"Model: {m['model'] or '?'}, effort {m['effort'] or '?'}")
    print(f"Time: {mmss(m['seconds'])} over {m['rounds']} round{'s' if m['rounds'] > 1 else ''} (Codex's task times)")
    print(f"Model responses: {m['responses']}")
    print(f"Tool calls: {m['code_calls']} code-tool calls, {m['touching']} of them naming Hyperceps in their code "
          f"(helpers stored earlier are not followed; exact calls: tests/reply_log.py); {m['direct']} direct Hyperceps calls")
    print(f"Characters the model saw from tools: {m['seen']:,}")
    print(f"Tokens: input {u['input_tokens']:,} (cached {u['cached_input_tokens']:,}, cache writes "
          f"{u['cache_write_input_tokens']:,}, fresh {m['fresh']:,}); output {u['output_tokens']:,} "
          f"(reasoning {u['reasoning_output_tokens']:,})")
    print(f"Cost-weighted: {m['weighted']:,.0f} input-token equivalents ({COST_WEIGHTS_TEXT})")
    if m["guide"]:
        print(f"Guide: {len(m['guide'])} read{'s' if len(m['guide']) > 1 else ''} ("
              + ", ".join(f"{x['topic']}, {x['seen']:,} characters seen" for x in m["guide"]) + ")")
    else:
        print("Guide: not read")


def print_table(rows):
    print("| Run | Model | Rounds | Time | Responses | Code-tool calls (naming Hyperceps) | Direct calls | Guide reads "
          "| Seen from tools | Input (cached) | Output | Cost-weighted |")
    print("|" + " --- |" * 12)
    for label, m in rows:
        if isinstance(m, str):
            print(f"| {label} | {m[:200]} |")
            continue
        u = m["usage"]
        print(f"| {label} | {m['model'] or '?'} {m['effort'] or ''} | {m['rounds']} | {mmss(m['seconds'])} | {m['responses']} | "
              f"{m['code_calls']} ({m['touching']}) | {m['direct']} | {guide_cell(m)} | {m['seen']:,} | "
              f"{tokens(u['input_tokens'])} ({tokens(u['cached_input_tokens'])}) | {tokens(u['output_tokens'])} | {tokens(m['weighted'])} |")
    print()
    print(f"Cost-weighted tokens use run_stats.py's weights: {COST_WEIGHTS_TEXT}.")


def find(text, folder):
    """Logs in folder whose typed messages contain text: path, start, model, prompts, first prompt."""
    found = []
    for root, _, files in os.walk(folder):
        for name in files:
            if not (name.startswith("rollout-") and name.endswith(".jsonl")):
                continue
            path = os.path.join(root, name)
            try:
                records = load(path)
            except (RunError, OSError, UnicodeDecodeError):
                continue
            prompts = [t for t in (prompt_text(r) for r in records) if t]
            if not any(text.lower() in t.lower() for t in prompts):
                continue
            model = next(((r.get("payload") or {}).get("model") for r in records if r.get("type") == "turn_context"), None)
            started = next((r.get("timestamp") for r in records if r.get("timestamp")), "?")
            review = bool(prompts) and prompts[0].startswith(REVIEW_START)
            found.append((started, path, model, len(prompts), review, prompts[0] if prompts else ""))
    for started, path, model, n, review, first in sorted(found):
        print(f"{started}  {model or '?'}  {n} messages{'  (a reviewer, not the conversation)' if review else ''}")
        print(f"  {path}")
        if not review:
            print(f"  first message: {' '.join(first.split())[:100]}")
    if not found:
        print(f"No Codex log in {folder} has a message containing {text!r}.")


def main():
    parser = argparse.ArgumentParser(description="Time, responses, tool calls, tokens and guide reads for Codex runs")
    parser.add_argument("logs", nargs="*", help="Codex session logs (rollout-*.jsonl)")
    parser.add_argument("--request", help="part of the request's text (default: the last message)")
    parser.add_argument("--last", help="part of the last follow-up message (default: the request alone)")
    parser.add_argument("--find", help="list the logs with a message containing this text")
    parser.add_argument("--sessions", default=os.path.join(os.path.expanduser("~"), ".codex", "sessions"),
                        help="where --find looks (default: ~/.codex/sessions)")
    args = parser.parse_args()
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")

    if args.find:
        find(args.find, args.sessions)
        return 0
    if not args.logs:
        parser.error("give one or more Codex logs, or --find")
    if len(args.logs) == 1:
        try:
            print_run(measure(load(args.logs[0]), args.request, args.last))
        except RunError as e:
            print(e)
            return 1
        return 0
    rows = []
    for path in args.logs:
        try:
            rows.append((os.path.basename(path)[:36], measure(load(path), args.request, args.last)))
        except RunError as e:
            rows.append((os.path.basename(path)[:36], str(e)))
    print_table(rows)
    return 0


if __name__ == "__main__":
    sys.exit(main())
