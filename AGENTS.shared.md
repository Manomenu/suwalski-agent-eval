# Shared rules

The rules every repository of the owner's stack shares. suwgate ships this file, and its `agents-shared` guard keeps this copy
identical to it: change a shared rule in suwgate, never in a copy; `suwgate agents-shared` writes the current copy. The
repository's own `AGENTS.md` adds what is only its own, and wins where it says otherwise.

## Working

- For people: a recipe in `justfile` with a one-line description; `just` lists them. A recipe only calls a script or a command,
  and a script answers `--help` with a usage text printed by the script, never with header comments.
- A task ends in one of two: a pull request with its PR proof, or a page that clears up what is unclear (a spec, a plan, an
  explanation). The owner reads pages and approves pull requests; nobody watches CI.
- While building, on a feature branch: `suwgate check --quick` runs after a turn that left uncommitted changes, and `suwgate step <step> [-- <tool args>]` runs
  one step (`suwgate step` lists them). The full gate runs only in CI: an agent never runs `suwgate check` itself. `AGENTS.md` says
  how this repository runs suwgate.
- Done building? `/suwgate:ship`: the size of the change decides whether it is also simplified and reviewed (the sizes live in its skill only).
  It runs `suwgate ship` (every step of the gate except the e2e tests that did not change, which writes the ship record), pushes, opens the pull request,
  waits for CI, fixes a red run and writes the PR proof. A push or a pull
  request without a ship record for its commit is refused; a person without the plugin runs `suwgate ship` before pushing.
- What the PR proof shows, by the kind of change: a refactor, optimisation, performance or stability change none ("behaviour
  unchanged"); a bug fix that restores what a spec already says none (a test red before the fix, no spec changed; merged on
  green CI, one line in the report); a UI change screenshots and video, before and after; a behaviour change one scenario,
  before and after, which includes a fix of what no spec says yet (the fix puts the promise into the spec); a new feature the
  behaviour after.
- KISS and YAGNI first: a repository grows only when a real need shows up; one developer maintains it after hours. When in doubt,
  leave it out, and say in the change what was left out and why.
- Plan a change by listing what it makes obsolete, and delete that first, in the same change.
- Correction or a new rule? Make the mistake impossible or loud first: a type, a lint, a test, a guard, a hook. Add a sentence to
  `AGENTS.md` only for what none of these can check.
- A guard's message states the fix. Never weaken a guard to make a change pass: fix the change.
- A change of the gate's files (`suwgate.yml`, the CI workflows, the hooks, the lint, type and build configs) goes on a branch of its
  own, never with product code, with the reason of each change under `## Gate changes` in its pull request description; such a
  pull request has no PR proof and merges on a green CI. The `gate-changes` guard refuses a branch with both, and garden reviews
  every gate change.
- Mutation tests run only when a person asks for them: an agent neither runs nor proposes them on its own.
- `suwgate stats` shows what the gate caught and how long it took: read it before proposing a new guard or calling one useless.
- `suwgate doctor` checks that the main branch takes only a change whose gate passed in CI. It is read-only: the owner fixes what
  it reports.
- Holdout scenarios live outside the repository and run in CI only. A red `holdout` step names the scenarios that failed: fix the
  behaviour, never ask to see or change a scenario, and never write a test meant to stand in for one.
- `guardSets`: the guards of no set always run, and a set is taken in `suwgate.yml`.
- `suwgate dashboard` writes one read-only page with what the gate caught, the wall, the criteria and the cleaning: run it to show the
  owner the state of the repository, never to check it (it is not a gate run).
  An agent answers questions about the gate's state from `suwgate dashboard --json`; the suwgate plugin's `insights` skill says how to read it.
  Plain `suwgate dashboard` ends; `suwgate dashboard --serve` does not, so an agent starts it only in the background and only when the owner asks.

## Git

- The main branch is `master`, never `main`.
- Work on a feature branch, never on `master`. Agents do not rewrite or discard history: no amend, reset, rebase, stash,
  force-push or deleting an unmerged branch.
- An agent merges a pull request on a green CI, and one with a PR proof only after the owner agreed with that proof; the owner
  never has to click the merge. An agent may release. Only CI publishes: nobody logs in to a registry.
- A branch merged into `master` is deleted right after the merge: local, remote and its worktree. The main checkout (the
  repository root) is the owner's and may run his dev server: nothing is checked out, switched, pulled or merged there, also
  not to make a delete pass. Run `git fetch --prune origin` and `git worktree remove <path>`, then `git branch -d <branch>`;
  when it refuses only because the local `master` is behind, delete with `git branch -D <branch>` once
  `git merge-base --is-ancestor <branch> origin/master` passes or, after a squash merge, `gh pr view <branch> --json state`
  says `MERGED`. Needed again? Start a new one from `master`.
- A change with a red gate is not committed: it stays in the working tree and the summary says why.
- One task, one branch. Unrelated refactors, renames, version bumps and fixes go to their own branch or into `TODO.md`; say so
  once when you reach for one, and put it in if the owner confirms.
- Personal rules (how you commit, your tools) go in the gitignored `CLAUDE.local.md`, not in a shared file.

## Specs

A spec's acceptance criteria live as guardrails: the `criteria` step of the gate says what fits, its messages the fix. What it
cannot see:

- Set ids with `vdoc.py ids`, never by hand: a dropped id is never reused, an id is never renumbered.
- A criterion no automated check can prove is a wrong criterion: ask the owner, never keep it unguarded.
- A criterion is guarded by a test at the public boundary: the UI through a headless browser (a real browser only for how it looks),
  the HTTP API, the CLI, or the public API of a library. A promise only a unit test
  can reach is not a product criterion: it leaves the spec, and its unit test stays, without an id. Unit tests are the quick
  checks of the quick gate. A repository makes this loud with `boundaryOnly` of the `criteria-ran` step once its criteria moved.
- A criterion that promises something for every member of a set that grows (every event, role, page, component) is guarded by
  structure, not by examples: a type derived from the set's source, so a new member is a compile error until it is handled, or a
  test that walks every member, from the source or the rendered structure. A test that names the members it checks lets the next
  one through.
- A spec written before its feature is built is a draft in docs/draft/spec/, which the gate does not read; it moves to
  docs/visual/spec/ when its feature is built, together with the tests that guard its criteria.
- No test promises speed, in milliseconds or in steps counted instead of them: a timing guard catches the clock, not a count, so
  a speed promise is dropped from its spec.
- Before merging a spec'd feature, run `/suwagent:visual-guardrails`: the `criteria` step sees that an id is named, not that the
  test would fail.

## Review

Nobody reads the diff. A change that touches the always-careful list that `AGENTS.md` names is a pull request of its own, never
mixed with another change, so it can be found and reverted alone; it merges like any other, and its review by a separate agent
is never dropped. The list is revised after incidents.

## Docs, names and secrets

- `docs/architecture.md` says where code goes: read it before adding a folder, a project or a feature.
- Docs say what and why, not where: a line that must change when the code moves does not belong in the docs.
- Names are chosen word by word: domain words in the users' language, software words in technical English. One word per thing,
  everywhere.
- Secrets never enter the repo: not in code, settings, tests or history. Local values live in gitignored files (user secrets,
  `.env`); a real hit is removed and rotated, never allow-listed.

## No comments

No comments in project files: agents mostly use comments to excuse bad code and comments rot, so names, small functions, types and
tests say what a comment would; if code is unclear without a comment, fix the code.

- Covered: every code and config file, doc comments (`///`, JSDoc), commented-out code and task markers included. Not covered:
  Markdown, `docs/` and data strings (UI texts, messages). Lockfiles, dependencies and build output are not scanned.
- Allowed: only a comment a tool reads (a shebang, a recipe's line for `just --list`, a linter directive with its reason, a
  criterion id where the `criteria` step reads it). suwgate's comment guards hold the exact list, and their messages say what fits;
  nothing is judged by eye.
- `#pragma warning disable`, `@ts-ignore`, `@ts-nocheck`, `eslint-disable` and the null-forgiving `!` are banned outright; no
  comment excuses them.
- A reason that cannot live in code goes into a test, the spec, `AGENTS.md` or `docs/` as a sentence. A new format that needs a
  comment to work goes into suwgate's comment guards in the same change.
