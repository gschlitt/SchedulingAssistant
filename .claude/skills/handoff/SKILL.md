---
name: handoff
description: Wrap up this session so a fresh one can pick up exactly where we left off (Release Ledger pattern).
disable-model-invocation: true
---

Prepare to hand this work off to a new session. The rules are in CLAUDE.md, "Release Ledger". Do these in order:

1. **Update the ledger:** do everything in `.claude/skills/update-work/SKILL.md`. That brings the ACTIVE entry and
   its NOTES.md up to date and sends lasting lessons to CLAUDE.md or `docs/dev/`. Session progress never goes in
   CLAUDE.md.

2. **Run the full suite** (CLAUDE.md, "Which tests to run"), with a .trx, unless it already passed after the
   session's last code change. Skip it when the session changed no code.

3. **Check the state is honest:** the entry's State names the branch, anything broken or half-finished, and failing
   tests; the Steps say what to do next, in order; Open questions say what's waiting on Greg.

4. **Commit** the session's code and state docs on the current branch (no new branch). If something is unfinished,
   start the message with "unfinished:".

5. **Push** (rule 2). On master, don't push and don't ask (a master push redeploys the WASM demo): end the reply with a reminder naming the unpushed commits.

6. **Propose a new session** titled with the ACTIVE entry's title, briefed only: "Read release_state/README.md;
   continue the ACTIVE entry."

7. Reply with the commit hash and a one-line summary.

Extra notes from Greg, if any: $ARGUMENTS
