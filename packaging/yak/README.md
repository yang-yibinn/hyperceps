# Hyperceps {{VERSION}}

**A highly token-efficient MCP for Claude, Codex, and other AI agents to build and edit your Grasshopper definitions.**

This package installs the Hyperceps Grasshopper plugin and its built-in guide for MCP clients.
No separate skill installation is needed.

## Get started

Use a trusted single-user workstation. Any process on the computer can call the tools, including
scripts, while the component is running. Keep your AI app's tool approvals enabled.

1. **Plugin:** installed by this package. Drop the component on your canvas: *Params → Util → Hyperceps*.
2. **Connect** your AI app to `http://127.0.0.1:26930/mcp`. For Claude Code:
   `claude mcp add --scope user --transport http hyperceps http://127.0.0.1:26930/mcp`
   For Codex, add this to `config.toml` in the `.codex` folder of your user folder and restart Codex:

   ```toml
   [mcp_servers.hyperceps]
   url = "http://127.0.0.1:26930/mcp"
   ```

Before canvas work, Hyperceps asks clients such as Claude Code, Claude Desktop and Codex to read
the guide from the running build once per conversation, only the parts the task needs:
`gh_inspect(action='skill', topic='read')` for questions, or `topic='edit'` before changes. The
whole guide is `gh_inspect(action='skill')` or `gh://skill`. A connection check alone can skip it.

If you installed the Hyperceps Claude skill separately, you can remove it. The `skill/hyperceps`
folder and `hyperceps-skill.zip` remain available for compatibility.

Documentation, benchmark and source: https://github.com/yang-yibinn/hyperceps

Developed by Yibin Yang at Adrian Smith + Gordon Gill Architecture (AS+GG). Built on top of Cordyceps
by Brooks Talley (MIT), which was inspired by grasshopper-mcp by Alfred Chen.
