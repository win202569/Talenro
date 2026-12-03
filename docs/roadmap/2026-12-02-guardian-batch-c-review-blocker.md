# Batch C independent source review — contract revision required

Update2026-12-03: user approved design work and selected approach1 (retain existing
orchestration). [Formal revision design](../superpowers/specs/2026-12-03-guardian-batch-c-contract-revision-design.md)
is prepared for approval after a read-only builder check. No source fixes or tests
this turn; every finding below remains open. Design approval and a revised
implementation checklist precede any repair. No App/helper/guardian launch/build.

Date2026-12-02. Review range `39dd732c..f7c52b03`, branch
`codex/c12-b01-task9-coordinator`. This is an UNFINISHED development checkpoint.
The reviewer was read-only and did not rerun tests or call native gateways.
Main-agent source inspection confirms the binding, pending-ACK and retirement
gaps below. All findings retain their effect-based severity; none is waived.

## Blocking findings and required regressions

Paths below are relative to `clients/windows/`; references describe f7c52b03.

1. **Critical: cross-run authority.** `tests/guardian-coordinator.psm1` validates
   READY against the returned control session, not the invocation's requested
   RunId/digest; it does not bind the assignment to the captured T0/frequency and
   returned original launch lease. It accepts a non-null exit observer and asks
   that observer to validate its own proof. `GuardianCoordinator.cs` checks issuer
   self-consistency, not association with this invocation, and final ownership
   does not require the exact exit proof just observed. Independently valid but
   miswired objects can therefore authorize the wrong run; no forged MAC needed.
   Add genuine foreign-session/lease/observer/proof substitutions, changed T0 only,
   and duck-typed issuer rejection. Fixture assignment must consume actual inputs.
2. **Important: incomplete preflight.** The module requires six artifacts but not
   their fixed names, helper pins, exact executable/quoted command profile or
   manifest-to-digest relationship. Missing or malformed fields can compare equal.
   Post-run checking iterates caller-defined artifact keys only. Define a fixed,
   fully typed synthetic manifest and validate all required fields and unchanged
   pins; no real artifact pin generation is authorized. Negative cases must each
   prevent the sole launch, including missing values and command trailing space.
3. **Important: ACK blocks timer.** `GuardianEffectRunner.cs` puts final control
   ACK in its only work slot. Pending ACK prevents the290000 claim; a completed
   timer can spin until300000. Faulted ACK aborts through the outer catch. BOUND
   receipt uses300000 instead of the binding deadline after `armed=true`.
   Reproduce pending/faulted/lost ACK after authentic app BOUND: one timely claim,
   no coordinator prompt/relaunch, no busy loop. Keep binding receipt deadline.
4. **Important: retirement not proved.** `ResourcesSettled` initially completes
   while resources are live. A faulted/cancelled operation can bypass settlement
   collection; the retirement routine swallows it and may dispose resources while
   a callback remains active. Correlation lacks timely producer retirement proof.
   Hold callbacks across360000 with pending/missing/faulted settlement: no early
   disposal/finalization, exactly one release after proven retirement, never
   retroactive in-cap acceptance. A returned result with null settlement alone
   does not cover this case.
5. **Important: false scheduled coverage.** `GuardianCoordinator.cs` invents
   positive receipt ownership checks and accepts incomplete transcripts; READY,
   BOUND and ENQUEUED are not required for Passed. Pre290000 Deadline claim and
   REJECTED/COMPLETED contradiction can pass. Missing claim with downstream rows
   can become NotExercised. Require actual ownership/finalization evidence and
   a complete correlated transcript, distinguish legitimate early exit, test a
   genuine Passed path and each contradictory/missing milestone. The runner never
   emits guardian FINAL; manually fabricated fixture FINAL is not end-to-end proof.
6. **Important: coordinator lifetime/phone.** Module timeouts abandon pending
   Tasks without cancellation or tracked late retirement. Retained original and
   control lifetime are not owned; synchronous final/hash callbacks have no deadline
   mechanism. Phone cancellation runs only at return, not on claim/binding loss
   during exit wait; a throwing callback can escape the fixed result. Test a real
   outstanding coordinator phone step/stale reply, pending assignment/exit and
   cancellation failure. Do not mask these with helper-local phone cancellation.
7. **Important: runner/session/send correlation.** Constructor does not establish
   that handshake/control/key match the runner policy/guardian/App. SEND_STARTED
   precedes final identity verification, SEND_COMPLETE records wake time rather
   than physical completion, and RequestTimely precedes receipt acknowledgement.
   Bind all dependencies; separate intent, physical completion and durable evidence;
   retain the immediate pre-send clock check; define control-key disposal owner.
   Add genuine cross-session substitution and delayed receipt/send regressions.
8. **Important: coverage/claim mismatch.** Four command-name traps are not universal
   side-effect detection. Deadline-burst tests may jump to360000 before processing
   the300000 wake. The purported concurrent Early case has no authenticated Early
   message. Missing cases include READY exactly10000/missing, assigned elapsed500,
   duplicate invocation/lost assignment and the full instance-drift matrix.
   Use synchronized fakes; inspect inert composition independently of counters.

## Scope decision and next approval

The checklist states: architecture/rights/schema changes require fresh approval.
This is not permission to weaken any check, alter wire format, add process rights,
run the helper/App or replace reviewed pins. The specific contract gap is that
existing coordinator async members return bare Tasks and accept no cancellation
or retirement ownership object; finalization accepts rows plus a digest rather
than producer ownership/settlement evidence. Self-validation of unrelated opaque
objects cannot substitute for one invocation binding.

Request approval to **design a narrow source-only contract revision** covering:

- immutable invocation identity tying reviewed manifest, control session, captured
  origin, retained original and exact exit/final proofs together;
- operation ownership/cancellation and late-retirement handoff that exists even
  when a public Task faults or times out; coordinator phone invalidation independent
  of the pending exit wait;
- provenance/settlement-bearing correlation inputs rather than invented positive
  ownership booleans, and independent ACK delivery in the runner.

This is a proposal for the next decision, not an approved API/schema. Preserve
the thirteen logical responsibilities where possible; choose exact signatures
only after resolving ownership. Keep290/300/360s, one attempt/no retry, exact
identity and all preflight checks. Then update the implementation checklist and
perform the one RED/GREEN repair pass with full managed/mock verification. Do not
claim missing source-only behavior is merely a deferred native concern.

## Rulings made, including costs if wrong

1. Existing linked worktree and PowerShell/manual ledger used instead of Bash
   setup: respects the host constraint; cost is manual bookkeeping error.
2. Three distinct one-use B identity adapters composed over the same leases:
   preserves revalidation; wrong stage wiring could authorize a stale target.
3. Added stage-specific outbound handshake/control preparation and separate ACK
   transport: preserves private counters/challenges and channel separation; wrong
   binding could falsely enable prompts. Review found owner integration incomplete.
4. Added coordinator-only original-exit issuer over injected raw facts: keeps
   original-exit authority out of helper; wrong association could certify a foreign
   original. Review confirmed that association is insufficient, not accepted.
5. Separate pure coordinator source and extracted receipt schema validation are
   excluded from helper: avoids duplicated schema logic; wrong project links could
   leak authority. Schema validation alone is NOT correlation/ownership proof.
6. Native gateway responsiveness, cancellation/handle ownership, token/CIM/pipe/
   process facts, native exit agreement, helper build compatibility, actual command
   line/pin provenance, receipt durability, OS timing, App activation/dispatcher/
   original-window behavior, actual phone input and physical close/exit remain
   NOT_VERIFIED. Cost of treating mocks as native proof would be unsafe acceptance;
   all native gates remain closed. Reviewer did not reproduce the592/30 counts.
7. Stop before contract/schema revision, keep all Critical/Important items open:
   the approved plan reserves this decision for the user. Cost is a delayed,
   explicitly unaccepted checkpoint, not a narrowed definition of C completion.
8. Preserve raw records, scratch ledger and worktree because review is not clean;
   push only ordinary source/tests/documentation checkpoint, no main/PR. Costs:
   extra recovery material and unfinished code on dev branch; warnings must remain.

## Deferred minors

- New C: fixed allowlisted stage-specific error codes instead of one generic
  post-preflight code; affects diagnosis, not a waiver of any safety failure.
- Prior B: separate acceptor/resource fake fixtures; retained as previously deferred,
  not independently re-reviewed in this C pass.

## Recovery

Read this document, the C implementation record and approved C checklist before
continuing. Source f7c52b03 has full592/592 exit0 and mock30 assertion evidence but
is not accepted; no source changes followed final review. The next documentation
commit preserves this blocker. No tests remain running according to completed
session46003; do not act on historical PIDs or reuse B's old kill authorization.
No second final review requested. No actual production composition is supplied.
