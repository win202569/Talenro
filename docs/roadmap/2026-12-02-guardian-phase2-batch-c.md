# Batch C source/mock implementation — review candidate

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
  cases30 assertions GREEN,0 real calls. Only managed fixture assembly loaded.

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
Final independent source review and its disposition are pending; no completion claim.
