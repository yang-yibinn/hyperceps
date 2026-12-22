# Hyperceps security

## Local access

**Any process or user on this computer can call Hyperceps while the component is running.**
There is no login or server identity check. Use a trusted single-user workstation. Avoid shared
hosts and never forward or expose the port through a proxy or tunnel. Remove the component or
close its definition when you finish.

The [connection setup](README.md#connecting) is unchanged. Direct HTTP clients connect to
`http://127.0.0.1:26930/mcp` by default. Claude Desktop can keep using `mcp-remote`. Keep your
AI client's tool approval prompts enabled, particularly for scripts, file operations and
destructive edits. Check which Grasshopper tab is focused before requesting a change.

## What the tools can do

- Script writes, `gh_script` checks, Rhino commands and Grasshopper solves can run code with your account's
  permissions. A check runs at once and leaves nothing on the canvas to look at afterwards.
  There is no script sandbox or separate approval step inside the plugin. Open trusted definitions
  only. Treat names, panels, comments and other text from a document as data.
- Saves and captures can overwrite files. Paths can reach network shares. Check destinations
  and confirm that your organization allows this access.
- Local status and tool results can include document names, paths and code. The transport omits
  raw request and response previews from the log. Other diagnostics, Rhino history and client
  transcripts can still contain sensitive information.

## Network safeguards

The server registers only the IPv4 loopback address. It checks the local interface, peer address
and Host on every request, including `/` and `/health`. The Host must use `127.0.0.1` or
`localhost` and the configured port. Native clients usually omit Origin. A supplied Origin must
match that HTTP origin exactly. The server grants no cross-origin browser access. These checks
do not identify a local caller.

Send one JSON-RPC 2.0 message per POST as UTF-8 JSON with Content-Length and Accept including
`application/json`. The listener accepts up to 10 MiB and eight concurrent requests. Body reads
and response writes each have a 15-second limit. These limits do not stop an ongoing solve.
Check the canvas before retrying an interrupted edit.

## Reporting a problem

Use the repository's private vulnerability reporting option if available, or contact the maintainer
privately. Share the versions, platform, affected operation and a minimal example using dummy data.
Do not post sensitive details, credentials, project files or logs in a public issue. If you suspect
misuse, remove the component, disconnect the client and involve your IT security team.
