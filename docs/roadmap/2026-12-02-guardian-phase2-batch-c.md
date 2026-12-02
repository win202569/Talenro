# Batch C source/mock implementation — UNACCEPTED review checkpoint

## Final disposition — 2026-12-02

Source candidate `f7c52b03` was independently reviewed against `39dd732c`.
**C is NOT complete or accepted. Do not wire these sources into production,
build/run the helper or App, or use the coordinator result as acceptance.**
One Critical and seven Important findings remain unresolved. See the portable
[review and contract blocker](2026-12-02-guardian-batch-c-review-blocker.md).
The one regression-driven repair pass has not begun; no second review was run.

Latest managed run: 592/592, zero failures/skips, exit0,15s,session46003.
PowerShell mock harness:30 assertions passed. These counts apply to this source
candidate, not to the missing cases identified by review. Four command-name traps
reported zero calls; they are NOT a universal native/side-effect detector.
The inert default helper/module boundary was also inspected by source review.
No App/helper build/restore, guardian/App launch, native test, security change,
pin replacement, main merge or destructive cleanup occurred.

The approved checklist explicitly requires fresh approval for architecture or
schema changes. The coordinator currently returns bare Tasks, has no cancellation
or late-retirement handoff contract, and accepts mutually unbound objects. A
complete fix needs an explicit invocation/operation/evidence contract revision,
not merely relaxed checks or more success flags. Pause that change for approval;
preserve source/tests and this disposition as an unfinished development checkpoint.
Earlier descriptions below record implementation intent, not proof it was met.

User approved inline source/mock implementation plus independent final review,
not App/helper build/restore, guardian/App launch or native operation. Base39dd732c.
Ordinary host confirmed, relevant process inventory0, clean linked dev worktree.
Fresh baseline575/575 exit0,15s,session60261. Original290/300/360s and exact binding
remain requirements; current implementation is not live/native acceptance.

## Interface refinements after read-only preflight

Independent preflight reviewed existing A/B against C list, not implementation.
It confirmed these are local source wiring refinements within existing roles:
- Stage-ordered three fresh, one-use B identity verifiers over same retained lease
  and connected pipe. No retries, overlap, PID reopen or cached identity authority.
- Handshake PrepareNextOutbound owns challenge/key/counters; preparation never
  advances Sent. Control PrepareAcknowledgement and distinct SendControlAck port
  avoid fabricated completion and wrong-channel ACKs. No wire schema change.
- Coordinator-only original-exit issuer validates injected raw native/managed
  facts against its exact original lease. Helper never issues exit proof.
- Coordinator evidence is in separate shared GuardianCoordinator.cs, explicitly
  linked to Tests only; schema validator extracted from GuardianReceipts without
  changing its checks so correlation does not duplicate a weaker validator.

## Verification so far

- Outbound interfaces: observed missing-method RED, then3/3 GREEN.
- Runner interface: observed missing-type RED; initial6 cases GREEN.
- Missing settlement: observed assertion RED, then fixed to fail retirement rather
  than silently complete; full-send299999/300000/partial cases added.
- One fixture initially applied partial-write fault to handshake instead of CLOSE;
  corrected test scope, then compilation typo corrected. Neither was claimed as a
  production regression. Related179/179 and full588/588 passed before coordinator.
- Original-exit issuance: missing-contract RED, two raw-reader cases GREEN.
- Final correlation: missing-method RED; schema/exit selected16/16 GREEN.
- Host: missing-type RED; two inert/delegate cases GREEN. Helper project NOT built.
- PowerShell: missing-module RED; no-start5 assertions GREEN; then full mock port
  cases30 assertions GREEN,0 calls detected by four command-name traps. This is
  limited instrumentation, not proof of universal absence of side effects.
  Only the managed fixture assembly was loaded.

## Current boundaries and review focus

Runner has one mutable owner and independent deadline tasks; late results only
retire resources. ResourcesSettled is not finalization; runner Finalized=false and
no original-exit authority. Program entry is deliberately inert (exit2), no ambient
bootstrap/native factories. Coordinator callbacks are trusted injected composition;
policy/UI flags are not permitted substitutes for verified facts or original proof.

Final review must examine not merely counts but contract coverage, especially
preflight/launch/control cross-binding, prompt cancellation, cancellation while
ports are pending, original-exit scope, raw evidence correlation, resource lifetime
and incomplete timeout/task retirement. Source/mock cannot validate native behavior.

Rulings: PowerShell manual bookkeeping, no Bash/setup; existing worktree retained.
Three interface refinements above do not alter roles, access rights or protocol.
Cost if wrong: stale identity, false ACK/prompt permission or false exit proof.
Additional pure coordinator file keeps role separation explicit; wrong linkage
would leak exit authority into helper, so helper csproj excludes it.
Native gateway responsiveness/ownership, helper project compatibility, App dormant
activation and live timing remain NOT_VERIFIED. D still needs approval.
Final independent source review is complete with blocking findings above. No
repair/acceptance claim; native/D approval cannot be inferred from this checkpoint.
