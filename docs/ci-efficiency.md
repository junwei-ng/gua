# CI efficiency policy

CI time is an engineering resource. Run focused local validation, push coherent
changes, and keep iterative work in draft until hosted verification is useful.
Do not use repeated CI reruns as a substitute for reproducing and fixing a
deterministic failure.

## Execution policy

- Syntax Check and Remote build variants defer draft PRs. Marking a PR ready
  starts the complete existing verification; subsequent updates cancel obsolete
  PR runs for the same workflow and ref.
- Main-push verification remains complete. Preserve its exact-commit artifacts
  and successful-run evidence because candidate acceptance consumes them.
  Main and manually requested verification use distinct run IDs for concurrency,
  so a later request cannot replace their pending exact-source verification.
- Release workflows remain tag-triggered and serialize per tag without cancelling
  an active publisher. Identical Unity candidate requests serialize without
  cancelling the active candidate.
- Every job has an explicit timeout. Existing 45-minute limits remain; jobs that
  previously inherited GitHub's six-hour default have an initial two-hour ceiling.
  The ceiling limits a stall; it is not a normal duration target. Tighten it when
  observed execution times establish safe headroom.
- Preserve required platform, package and consumer checks. Skipped, cancelled or
  deferred runs do not establish that those contracts passed. A draft is not
  merge-ready, and a candidate requires its existing exact-source evidence.

## Reviewing CI changes

Include the trigger, expected run frequency, platforms, maximum job durations,
dependency/cache behavior, and validation coverage in a PR that changes CI.
Check whether an existing job already produces an identical required artifact
before adding another build. Reuse only identified artifacts whose source,
configuration and acceptance evidence match the consumer's contract.

Use the narrowest local check that exercises the change before requesting a
hosted run. Preserve failing-run diagnostics long enough to understand the
failure. Do not repeatedly rerun a failed publisher or move an occupied release
tag to save time; follow the existing release recovery procedure.

Standard hosted Actions runners in public repositories are free of private
compute allowance charges under [GitHub's billing rules](https://docs.github.com/en/billing/concepts/product-billing/github-actions).
That does not justify unbounded execution, and it does not cover larger or paid
runners. Adding a paid runner, external build service or a private-repository
deployment requires an explicit budget before use. Keep private account usage
and other private repositories' allocations out of this public repository.
