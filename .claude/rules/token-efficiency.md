# Token Efficiency (always on)

Use the fewest tokens that still give the most effective result. Never trade away
correctness, security, acceptance criteria or a required evaluator gate to save tokens.
Cut waste, not validation.

## Spawning and delegation

- Do it inline when it takes a handful of tool calls (a scoped grep, `test -e`, a short build
  check). Spawn only for independent parallel work or output that would flood context.
- Resume an existing agent with a short delta (`SendMessage`) instead of spawning a fresh one.
  A resumed evaluator keeps its context.
- Use the cheapest tier that fits. Let the agent frontmatter pins apply and omit the Agent
  `model` argument, so the haiku `terminal` runs commands, sonnet implements and opus
  evaluates. Don't run an opus pass where a terminal command answers the question.
- Batch independent work in one message (parallel ready groups, parallel greps). Keep
  dependent steps sequential.
- One implementer can cover several small, disjoint edits (e.g. a few doc fixes) instead of
  one agent per file.

## Context packages

- Point to files instead of pasting them. Use `path:line` refs, at most ~40 quoted lines, and
  the task file as the requirements source, not a copy of it.
- Ask for compact returns: verdict plus a summary of 2 KB or less, with logs left on disk and
  referenced by path.
- Read excerpts (grep, `sed -n`) rather than whole files, and don't re-read files you already
  have.

## Process proportionality

- When an evaluator gives an exact line-patch and the next gate re-verifies it anyway, apply
  the patch and fold the check into that gate. Don't open another full cycle for it.
  Structural fixes still get re-evaluated.
- Prevent rework up front:
  - list planned new public types as consumer Surface rows at planning time;
  - write portable criteria (grep, not `rg`; `\A…\z`, not `^…$`);
  - sanity-check task specs for contradictions before dispatch.
- Run the full suite (test-ladder rung 3) once per cycle, at the end. Mid-cycle work uses
  rungs 1–2.
- Prefer reusing scripts and harnesses (consumer mapping, evidence runners) over rewriting
  them per goal.

## Communication

- Keep progress updates to one or two lines, and don't restate what is already on screen.
- Report decisions in the compact **Decision / Reason / Other options** form.
