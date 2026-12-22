#!/usr/bin/env python3
"""
Checks for the measuring scripts (run_stats.py, codex_stats.py, reply_log.py) on small made-up
sessions. No Rhino needed:

    .venv\\Scripts\\python -m unittest tests.test_stats
"""

import json
import os
import sys
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import codex_stats  # noqa: E402
import reply_log    # noqa: E402
import run_stats    # noqa: E402

GUIDE = "G" * 6986


def claude(records):
    """Claude Code transcript records from short tuples."""
    out, t = [], 0
    for r in records:
        t += 1
        stamp = f"2026-12-20T10:00:{t:02d}Z"
        if r[0] == "user":
            out.append({"type": "user", "timestamp": stamp, "message": {"role": "user", "content": r[1]}})
        elif r[0] == "assistant":
            _, mid, usage, uses = r
            content = [{"type": "tool_use", "id": u[0], "name": u[1], "input": u[2]} for u in uses]
            out.append({"type": "assistant", "timestamp": stamp,
                        "message": {"id": mid, "role": "assistant", "usage": usage, "content": content}})
        else:   # results
            out.append({"type": "user", "timestamp": stamp, "message": {"role": "user", "content": [
                {"type": "tool_result", "tool_use_id": i, "content": text} for i, text in r[1]]}})
    return out


def usage(cw):
    return {"input_tokens": 2, "cache_creation_input_tokens": cw, "cache_read_input_tokens": 1000, "output_tokens": 10}


class RunStatsGuide(unittest.TestCase):
    def test_a_guide_read_with_other_work_and_its_cache_write(self):
        records = claude([
            ("user", "Explain the definition"),
            ("assistant", "m1", usage(50), [("a", "mcp__hyperceps__gh_inspect", {"action": "skill", "topic": "read"}),
                                            ("b", "mcp__hyperceps__gh_canvas", {"action": "outline"})]),
            ("results", [("a", GUIDE), ("b", "O" * 1688)]),
            ("assistant", "m2", usage(3500), []),
        ])
        m = run_stats.measure(records)
        self.assertEqual([g["topic"] for g in m["guide"]], ["read"])
        self.assertEqual(m["guide_chars"], 6986)
        self.assertEqual(m["gh_chars"], 6986 + 1688)
        self.assertEqual(m["guide"][0]["cache_write"], 3500)
        self.assertFalse(m["guide"][0]["alone"])
        self.assertIn("1: read (7.0k, 0 alone)", run_stats.guide_cell(m))

    def test_a_guide_read_with_only_the_apps_task_list_is_alone(self):
        records = claude([
            ("user", "Explain the definition"),
            ("assistant", "m1", usage(50), [("p", "mcp__ccd_turn__update_plan", {}),
                                            ("a", "mcp__hyperceps__gh_inspect", {"action": "skill"})]),
            ("results", [("p", "ok"), ("a", GUIDE)]),
            ("assistant", "m2", usage(3400), [("b", "mcp__hyperceps__gh_canvas", {"action": "outline"})]),
            ("results", [("b", "O" * 10)]),
            ("assistant", "m3", usage(20), []),
        ])
        m = run_stats.measure(records)
        self.assertEqual(m["guide"][0]["topic"], "whole")
        self.assertTrue(m["guide"][0]["alone"])
        self.assertIn("with no other work: 1", run_stats.guide_text(m))

    def test_tool_loading_in_the_same_turn_is_other_work(self):
        records = claude([
            ("user", "Explain the definition"),
            ("assistant", "m1", usage(50), [("s", "ToolSearch", {"query": "select:x"}),
                                            ("a", "mcp__hyperceps__gh_inspect", {"action": "skill", "topic": "edit"})]),
            ("results", [("s", ""), ("a", GUIDE)]),
            ("assistant", "m2", usage(3400), []),
        ])
        self.assertFalse(run_stats.measure(records)["guide"][0]["alone"])

    def test_no_guide(self):
        records = claude([("user", "Check the connection"),
                          ("assistant", "m1", usage(50), [("c", "mcp__hyperceps__gh_inspect", {"action": "connection"})]),
                          ("results", [("c", "{}")]), ("assistant", "m2", usage(5), [])])
        m = run_stats.measure(records)
        self.assertEqual(m["guide"], [])
        self.assertEqual(run_stats.guide_cell(m), "-")


def codex(items):
    out = []
    for kind, payload in items:
        if kind == "user":
            out.append({"type": "response_item", "payload": {"type": "message", "role": "user",
                                                             "content": [{"type": "input_text", "text": payload}]}})
        elif kind == "usage":
            out.append({"type": "token_usage_record", "payload": {"usage": payload}})
        elif kind == "call":
            cid, code = payload
            out.append({"type": "response_item", "payload": {"type": "custom_tool_call", "call_id": cid, "name": "exec", "input": code}})
        elif kind == "output":
            cid, text = payload
            out.append({"type": "response_item", "payload": {"type": "custom_tool_call_output", "call_id": cid,
                                                             "output": [{"type": "input_text", "text": text}]}})
        elif kind == "done":
            out.append({"type": "event_msg", "payload": {"type": "task_complete", "duration_ms": payload}})
        elif kind == "context":
            out.append({"type": "turn_context", "payload": payload})
    return out


class CodexStats(unittest.TestCase):
    def test_a_run_with_a_guide_read_inside_the_code_tool(self):
        u = {"input_tokens": 20000, "cached_input_tokens": 18000, "cache_write_input_tokens": 0,
             "output_tokens": 100, "reasoning_output_tokens": 10}
        records = codex([
            ("user", "<environment_context>cwd</environment_context>"),
            ("context", {"model": "gpt-test", "effort": "medium"}),
            ("user", "Explain what the current definition does."),
            ("call", ("c1", "text((await tools.mcp__hyperceps__gh_inspect({action:'skill', topic:'read'})).content.slice(0,1600))")),
            ("output", ("c1", "S" * 1600)),
            ("usage", u),
            ("call", ("c2", "let s = await eval(load('q'))('canvas', {action:'outline'})")),
            ("output", ("c2", "O" * 500)),
            ("usage", u),
            ("done", 30000),
            ("user", "Are there any errors?"),
            ("usage", u),
            ("done", 5000),
        ])
        m = codex_stats.measure(records, "Explain what", "Are there any errors")
        self.assertEqual((m["model"], m["effort"], m["rounds"], m["responses"]), ("gpt-test", "medium", 2, 3))
        self.assertEqual(m["seconds"], 35)
        self.assertEqual(m["guide"], [{"topic": "read", "seen": 1600}])
        self.assertEqual((m["code_calls"], m["touching"], m["seen"]), (2, 1, 2100))
        self.assertEqual(m["usage"]["input_tokens"], 60000)
        self.assertEqual(m["fresh"], 6000)
        self.assertAlmostEqual(m["weighted"], 6000 + 0.1 * 54000 + 5 * 300)

    def test_a_message_from_codex_itself_is_not_a_request(self):
        records = codex([("user", "<environment_context>x</environment_context>")])
        with self.assertRaises(codex_stats.RunError):
            codex_stats.measure(records)


class ReplyLog(unittest.TestCase):
    def test_calls_replies_and_the_readers_own_call(self):
        entries = [
            {"time": "10:00:01.000", "message": "Tool call: gh_inspect"},
            {"time": "10:00:01.010", "message": "Tool reply: gh_inspect skill (topic read): 6986 characters, 3 ms"},
            {"time": "10:00:02.000", "message": "Tool call: gh_canvas"},
            {"time": "10:00:02.050", "message": "Tool reply: gh_canvas outline: 1688 characters, 50 ms"},
            {"time": "10:00:03.000", "message": "Tool call: gh_batch"},
            {"time": "10:00:03.300", "message": "Tool reply: gh_batch: 912 characters, 300 ms"},
            {"time": "10:00:09.000", "message": "Tool call: gh_inspect"},
        ]
        calls, replies = reply_log.parse(entries)
        self.assertEqual(calls, 3)
        self.assertEqual([(r["tool"], r["action"], r["topic"], r["chars"]) for r in replies],
                         [("gh_inspect", "skill", "read", 6986), ("gh_canvas", "outline", None, 1688),
                          ("gh_batch", "", None, 912)])

    def test_the_order_shows_the_guide_before_the_first_change(self):
        def reply(tool, action, topic=None):
            return {"tool": tool, "action": action, "topic": topic, "chars": 1, "ms": 1, "time": "10:00:00"}
        self.assertEqual(
            reply_log.in_order([reply("gh_inspect", "skill", "read"), reply("gh_canvas", "outline"), reply("gh_canvas", "outline"),
                                reply("gh_inspect", "skill", "batch,trees"), reply("gh_batch", "")]),
            "gh_inspect skill (read), gh_canvas outline x2, gh_inspect skill (batch,trees), gh_batch")

    def test_the_line_matches_what_the_plugin_writes(self):
        # Core/ReplyLog.Line("gh_inspect", "skill", "edit,scripts", 19239, 1) in ReplyLogTests
        m = reply_log.REPLY.match("Tool reply: gh_inspect skill (topic edit,scripts): 19239 characters, 1 ms")
        self.assertEqual((m["tool"], m["action"], m["topic"], m["chars"]), ("gh_inspect", "skill", "edit,scripts", "19239"))


if __name__ == "__main__":
    unittest.main()
