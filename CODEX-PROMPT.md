# Codex master prompt

Read AGENTS.md and DEVELOPMENT-ROADMAP.md in this repository first. You are responsible for completing the remaining development of Vine Review Studio end to end, not merely planning or implementing one feature.

Start by inspecting the current branch, working tree, source, existing CI and latest build results. The historical baseline is v0.3.5; do not reset newer work. Execute milestones M0–M7 in dependency order, completing all feasible tasks in this session. Prioritize actual defects and regression coverage, then accuracy, UX, integrations and release readiness. Preserve the user's existing library and working Google Photos workflow.

For each milestone: inspect, implement, add tests, run applicable checks, review the diff, update the roadmap with evidence, and create a descriptive Git commit. Push each milestone to the authorized branch when permitted and verify GitHub Actions; fix failures before continuing. Do not wait for me to say continue after each milestone. Do not force-push or bypass protections. If operating in a Codex branch/PR environment, use that branch and report how to merge.

Make sensible engineering decisions independently. If a task needs unavailable Windows hardware, real Amazon/Google credentials, licensed model files, signing certificates or network permissions, implement and test everything possible with isolated fixtures, record the exact blocker and manual verification steps, and continue other tasks. Never invent test results or mark unverified features complete. Do not access or modify my live library.

Finish with updated documentation, roadmap statuses, release notes, a verified Windows build and installer if feasible, and a concise final report listing milestone commits, test results, CI/artifact links, benchmark evidence, remaining external blockers and precise user acceptance steps. Keep working until every feasible roadmap item is completed or explicitly blocked with evidence. Do not stop after creating a plan.
