# Batch C narrow contract revision — approved design

Date: 2026-12-03. User selected approach 1: retain PowerShell orchestration,
add unified invocation, operation-lifetime and evidence contracts. **User approved
this design2026-12-03 and requested implementation/test planning only.** See the
[revised checklist](../plans/2026-12-03-guardian-batch-c-revision-checklist.md).
No source changes, tests, App/helper restore or build, guardian/App launch, native
calls, live pins or security changes follow from this approval.

Source checkpoint: `f7c52b03`; recovery checkpoint: `002efb9e`, existing branch
`codex/c12-b01-task9-coordinator`. Historical592 managed tests and30 mock assertions
do not cover the open review findings. C remains unaccepted until repair and
verification. This design does not authorize that repair.

Independent read-only builder check completed2026-12-03. Its one important gap
was remote retirement provenance; section6 now specifies original producer exit
plus resource/flush provenance and collector retirement. The checker found no
further important decision needed before planning with that clarification. This
is design clarity only, not source verification or native feasibility approval.

Authorities: [cooperative close design](2026-11-16-windows-cooperative-close-guardian-design.md),
[phase2 contracts](../plans/2026-11-16-windows-guardian-phase2-adapter-contracts.md),
[C checklist](../plans/2026-12-02-guardian-batch-c-checklist.md),
[eight blocking findings](../../roadmap/2026-12-02-guardian-batch-c-review-blocker.md).
This approved design replaces the incomplete local C orchestration contracts only;
it does not replace wire v1/v2, process rights, deadlines or native acceptance gates.

## 1. Intent and approaches

Prevent valid-but-foreign sessions/proofs from being combined, prevent blocked
completion/cleanup from stalling the close deadline, and distinguish durable,
attributable evidence from rows that merely have the right shape.

Selected by user: **1, keep existing orchestration**. PowerShell retains sequencing
and the thirteen logical port responsibilities. Small managed contracts own typed
authority, immutable identity, resource tracking and validation. Advantage: smaller
migration, reuse A/B. Cost: both language boundaries require integration tests.

Alternative 2: move the complete coordinator owner loop into C#, leaving PowerShell
as a thin entry. More concentrated state ownership, but larger change and more
replacement tests. Not selected. Keeping bare Tasks and adding more public
Verified booleans is not a viable alternative: it cannot establish provenance.

Non-goals: new native implementations, startup mechanism, service, kill fallback,
auto retry, reconnect, policy auto-generation, changed command profile, production
composition, App UI wiring, or re-review of the old source as if already repaired.

## 2. Invariants

- Ordinary user/token/session, zero-target, launcher/source/helper/six-App pins,
  paths and all reparse ancestor checks remain mandatory before any target launch.
- Path equality remains OrdinalIgnoreCase; exact command equality remains Ordinal,
  including quoted executable plus exactly one U+0020. No trim, normalization of
  commands, wildcard, missing-field equality or PID-only authority.
- Retained original process and connected pipe instances; native creation and CIM
  microsecond identity; never reopen to replace an unavailable original.
- READY <=10000ms on a separate prelaunch budget; actual T0-to-BOUND <=10000ms.
  Both binding ACKs required for coordinator input. T0 captured once immediately
  before sole target launch; evidence acquired at500ms stays500ms.
- Scheduled claim >=290000ms; physical send completion, App acceptance and actual
  original-window close invocation <300000ms. Original exit, all final evidence
  and coordinator decision <360000ms. At the boundaries, deadline wins over queued
  completions. No T0 renewal or retroactive success.
- One claim, send attempt, enqueue and callback. No retry after partial/unknown
  submission or lost ACK. Only App closes its own original window normally.
- Each phone step <=60000ms, last new prompt <=210000ms; stale replies never revive
  authority. WaitNext <=2000ms. Independent guardian timer never depends on chat.
- Cancellation is a request, not proof of nondelivery, completed cleanup or exit.
  Keep old artifacts, pins and raw records. No key/frame/remote-handle disclosure.

## 3. Invocation binding, not mutual self-certification

Proposed conceptual types below are design names, not existing APIs or final
method signatures. They are sealed, non-serializable authority objects issued by
trusted local validators. Script input, constructors exposed to callers, JSON,
record `with`, matching type names or success flags must not manufacture them.
This protects against accidental/foreign-run wiring, not hostile in-process code
or an administrator; the original threat boundary remains unchanged.

### Reviewed manifest

`ReviewedManifest` owns a defensive immutable copy of reviewed input and its
canonical SHA256 digest. Reject absent, extra, duplicate, malformed or ambiguous
fields before comparison. Required data: schema/version, source commit and named
source hashes, complete launcher identity/version/hash, helper artifact list,
six fixed App artifact names/hashes, candidate/helper/receipt roots and exact
command profiles, expected ordinary SID/session and fixed timing constants.

The six App entries retain their existing names, not arbitrary artifact1..6:
`Talenro.Demo.App.exe`, `Talenro.Demo.App.dll`, `Talenro.Demo.Core.dll`,
`Views/AccountPage.xbf`, `Talenro.Demo.App.deps.json`,
`Talenro.Demo.App.runtimeconfig.json`. The new helper profile must explicitly list
all required helper outputs; it is neither optional nor inferred from a directory.
The later build gate fixes actual helper packaging and reviewed hashes; C uses
an explicitly synthetic profile with no live-mode eligibility. No historical
ordinary candidate hash is promoted into the new cooperative candidate.

Canonicalization is versioned, length-delimited UTF8 with fixed field order,
sorted named maps under ordinal ordering, checked integer encoding and a single
hash representation. Reject duplicate names under path comparison too. Strings
are preserved exactly for hashing (including command whitespace); semantic path
comparison does not rewrite the manifest. The implementation plan fixes byte
vectors before code. Compute digest from validated bytes, compare to independently
reviewed digest; never trust a supplied digest alone or regenerate expected pins.
Pre/post observations must cover the complete fixed manifest, not caller keys.

### Staged immutable binding

`InvocationScope` is created once per approved invocation with a private local
identity and single-use launch latch. It owns manifest, expected coordinator,
registered guardian lease/control endpoint, operation registry and phone authority.
The same scope cannot be reused by a second PowerShell invocation; a fresh scope
requires a new approved run, not an implicit replacement after failure.

Before launch, a `ReadyBinding` binds that scope, reviewed manifest, independently
verified retained guardian and control connection/session. READY is checked against
these expected values; returning a different valid control session is rejection.
T0=0/unassigned App are allowed only for the existing preassignment wire stages.

Consume launch latch BEFORE submission, then capture origin immediately before
the one launch through the scope's registered launcher. The launch operation is
registered before it can have effects. Its result provides retained original,
actual identity and acquisition time, not permission to choose a new origin.
The validator issues immutable `AssignedBinding` referring to the same ReadyBinding,
captured T0/frequency, exact original lease object and actual App identity. Check
its path/command against reviewed expectations and raw identity evidence first.
Do not put unknown PID/creation into the prelaunch manifest.

ASSIGN preparation consumes AssignedBinding, never independently supplied tuple
fields. Assignment time is sampled against captured T0. The control session,
handshake, guardian/App identities and application-key ownership must match the
same binding. Keys are retained through private capability owners, not exposed
as hash fingerprints or logs; control and App keys remain distinct. Wrong key
ownership or a foreign genuine handshake cannot be repaired by matching metadata.

Local references are not sent over the pipe. Each process validates the same
wire-authenticated tuple plus its own retained resources; process-local scope
tokens bind its adapters. Cross-process provenance uses the existing authenticated
transcript and validated producer resource, not object reference equality remotely.

`OriginalExitProof` may be issued only by the registered coordinator observer for
AssignedBinding's exact original lease. Native signal/exit code/creation/exit time
and independently obtained managed signal/identity/exit agreement are required;
unknown, STILL_ACTIVE, mismatch or unavailable fields do not prove exit. Each
observed time must be monotonic and <360000. Owns(this proof) alone is insufficient:
the scope validates issuer, binding, original reference and current stage.
`FinalProof` must refer to the exact exit proof accepted by this scope, the sealed
evidence bundle and unchanged post-hash proof. A different genuine exit proof,
even from the same observer, cannot be substituted after correlation.

## 4. Operations and retirement are separate channels

Replace bare async boundary Tasks with a registered `OwnedOperation<T>` concept:
operation identity, invocation identity, resource holds, result task, cancellation
owner and independent retirement task. Registration and holds exist BEFORE calling
the underlying port; the public result may fail without losing the retirement path.
Synchronous submission must return promptly to first suspension. No Task.Run wrapper
or cancellation token is advertised as forcibly interrupting an OS/runtime stall.

Every completion is delivered to the existing single state owner with its operation
identity. Resample the trusted clock before processing, verify expected stage/scope,
then use the result. Unknown operation, double submission, stale generation or
queue overflow fails closed. Result success does not imply operation retirement.

`RetirementProof` is issued by the registered operation owner only after actual
operation continuation, cancellation callbacks, waiter and cleanup have ended.
Faulted/cancelled result Tasks do not bypass this accounting. Scope registry checks
proof identity and real completion, not only public PortSettlement booleans.
Existing B settlement data may be consumed as evidence but cannot be wrapped into
stronger proof if its independent lifetime was never registered. Such a dependency
must gain the minimal owner hook or remain unsupported, not guessed successful.

ResourcesSettled begins PENDING from acquisition, never CompletedTask by default.
Release each lease/buffer/key once after its last actual user retires. Immediately
revoke effect authority on cancellation/terminal transition; erase unused key copies
then, but do not mutate a buffer/key still used by a registered callback. Its owner
erases it on retirement. Control session lifetime has an explicit owner too.

At360000 the bounded observation returns immutable UNKNOWN/FAILED if retirement
or evidence remains missing; cancels outstanding work without waiting past the cap.
The same process's cleanup-only registry retains unresolved holds and observes late
completion. This is NOT another guardian, service, retry loop or new close authority.
It can release proven-retired resources and record late-cleanup diagnostics, never
send/enqueue/launch, accept phone replies or upgrade the returned verdict. A record
settling after360000 is not in-cap finalization. If retirement never becomes proved,
resources remain quarantined and failure remains explicit; no forced disposal/kill.
Host crash/runtime suspension still precludes a hard physical cleanup guarantee.

Synchronous throwing CancelPhone cannot escape the structured result: input
authority is invalidated first inside the scope, callback fault is recorded as
failure, operation remains tracked. Cancellation request itself has one tracked
completion; repeated invalidation is idempotent, not repeated side effects.

## 5. Preserve orchestration, decouple independent progress

Keep the thirteen responsibilities: Preflight, StartGuardian, AwaitReady,
CaptureOrigin, LaunchTarget, AssignTarget, AwaitBound, ObserveOriginalExit,
PostRunHashes, FinalizeEvidence, CancelPhone, WaitNext. Their input/output contracts
change to scope-bound records and owned operations as needed, not to a collection
of unverifiable hashtables. PowerShell remains the sequence owner; managed support
validates transitions/authority, runs cancellation bookkeeping and retains cleanup.
The entry has no ambient/default/native composition. Missing dependencies reject.

All potentially blocking submissions, including launch, hashes, evidence collection
and finalization, must use the operation contract. Pure in-memory bounded validation
and origin capture may remain synchronous. Origin capture/launch order is indivisible
in the orchestration sequence; returning late does not authorize a second launch.
Separate prelaunch READY clock and postlaunch T0 clock are explicitly typed; do not
reset a generic elapsed accumulator to500 after previously observing a later time.

An invocation-bound revocation monitor is registered as scope support, not a new
target-launch authority. It consumes authenticated local events or validated
producer claim evidence, binding/control loss, caller cancellation and deadlines;
it invalidates the coordinator's own outstanding phone step even while a port is
pending. Observation failure/unknown channel state cancels input conservatively.
For remote guardian claims, consume the exact validated append-only guardian
stream through a tracked reader; no new control wire message is introduced here.
The scheduled deadline also revokes locally without depending on that read. Each
phone reply must recheck scope, step generation, binding and absolute time before
any action. No monitor completion may itself send a close request or press keys.
Transport delay is not a guarantee of instantaneous remote cancellation; before
input authorization the monitor must provide current trustworthy state, otherwise
input is denied. Native freshness and scheduling remain a later acceptance gate.
This cannot prevent a human from operating the computer or promise instantaneous
remote revocation; it denies the coordinator's authorization, not human agency.

Guardian's final control ACK has its own tracked completion, not the main close
work slot. Authentic App BOUND arms the guardian regardless of coordinator ACK
delivery. BOUND receipt still has the <=10000 binding budget. Failure to persist it
blocks a successful close evidence chain, not permission to fall back to an
unrecorded send. ACK failure/loss alone does not disarm an otherwise valid session.
At290000 attempt the single claim if remaining prerequisites are valid, even with
ACK/read pending. A consumed deadline waiter must be retired/replaced with the next
absolute deadline; never repeatedly await an already-completed timer to spin.

Persist CLAIM before dispatch. Final peer revalidation and current-time check are
required after any blocking pre-send persistence and immediately before physical
submission. Intent is not physical SEND_STARTED. Use the transport's actual start
and completion timestamps for send evidence; preserve write/flush completion times
separately in provenance. A pre-send intent receipt, if retained, must not masquerade
as physical send evidence. Physical timeliness and durable evidence compliance are
separate verdict inputs: receipt failure cannot erase a real send or certify success.

## 6. Evidence provenance and finalization

`ProducerEvidence` is issued by a scope-registered collector over exactly one
producer's validated exclusive append-only resource. It includes producer/session,
resource identity/root validation, immutable rows, sequence range, flush acknowledgements,
receipt digest and operation retirement references. JSON rows, public ReceiptOwner
flags, an arbitrary path or data supplied to FinalizeEvidence are not such a proof.
Native exclusive creation/root/no-reparse/read identity must eventually be established
by the actual resource provider; C uses fake underlying resources and real validators.
No claim of cryptographic protection from a malicious same-user writer is added.

Validate all three producers against the same binding and manifest; no duplicate,
missing, out-of-order, contradictory, foreign or unexplained extra rows. Schema
validation remains necessary but is never substituted for provenance. Bound each
collection/queue (retain <=64 rows and existing <=4096 wire frame limit); overflow
is a failure, not truncation. Snapshot rows defensively to avoid postcheck mutation.

For scheduled Passed require coordinator/guardian READY evidence, BOUND evidence
from each relevant endpoint/coordinator acknowledgement, a single guardian CLAIM,
SEND_STARTED/SEND_COMPLETE, App ACCEPTED/ENQUEUED/INVOKED, original coordinator EXIT,
and FINAL for each producer. READY belongs to its prelaunch epoch: preserve its
actual prelaunch proof and link it to assigned context, never invent postlaunch
time zero as its physical time. Per-producer rows remain ordered; cross-producer
checks follow causal proof edges, not arbitrary global sorting of equal timestamps.

Claim reason Deadline requires290000<=claim<300000. Require claim durable before
send start, full-frame complete<300000, complete-frame acceptance<300000, enqueue
before invocation, invocation<300000, exit after the causal close and <360000;
all times use the same assigned origin after launch. Acceptance may precede the
sender observing write completion; do not impose a false cross-process ordering
between acceptance and sender observation. Verify each against the physical send
and authenticated frame, and keep observation vs occurrence timestamps distinct.
Any REJECTED event contradicts a Passed result even if its Outcome says COMPLETED.

Early/ParentLost/manual/already-exited can be NotExercised only with affirmative
evidence of that path and no contradictory downstream request rows. Missing CLAIM
alone is not an early-exit certificate. Incomplete evidence is UNKNOWN, contradictory
evidence is FAILED, neither is Passed or a legitimate NotExercised shortcut.

Avoid circular FINAL requirements: first stop effect production and retire all
effect operations; then append+flush the producer FINAL; then retire the final
writer/collector and issue the external ProducerEvidence seal. FINAL does not
claim its own future flush/cleanup already happened. App FINAL is before actual
process exit; coordinator EXIT is from its original handle after exit. Coordinator
then finalizes its own stream. Cross-producer final sealing and the final correlator
must complete before360000. Missing seals never become assumed all-true owner flags.
Only the coordinator issues the final decision after unchanged full-manifest hashes,
all seals and the exact original-exit proof. Guardian alone cannot certify exit.

Remote producer seal is not a serialized trusted local object. Proposed concrete
retirement source: the coordinator's collector combines validated producer stream
ownership/final bytes with independently verified exit of that producer's original
retained process (App original lease, guardian original launch lease), then joins
its own read/flush-verification work. Exit proves remote callbacks can no longer
execute; it does NOT prove successful effects, cleanup or flush. Failed/unknown
results remain failed/unknown. Flush still requires durable evidence
from the validated resource provider. Exit alone, file EOF alone or FINAL alone
is insufficient. No reopened PID, additional kill right or new wire message.
Guardian exit is a separate retirement proof, never a substitute for target exit.

After its terminal close outcome, guardian stops producing effects, cancels/joins
remaining control/read work, appends and flushes FINAL, releases resources and
returns normally. It need not wait until360000; waiting until the cap would leave
no in-cap sealing window. App likewise must leave its final evidence on its normal
lifecycle path. Cancellation/hang/missing flush/abnormal termination prevents full
acceptance; no force-exit workaround. Coordinator keeps both original process
leases until proof collection is retired. The current C host/default composition
stays inert; future native lifecycle integration still needs separate approval.

Mock resource providers supply raw ownership, flush and process-exit facts to real
validators. A native provider unable to prove those facts blocks native acceptance;
it must not manufacture a seal. No new cross-process protocol is silently permitted.

## 7. Required future verification and design limits

This is acceptance criteria, not commands or current test results:

- Swap independently valid control/handshake/lease/observer/exit/final objects;
  alter only T0/frequency/key owner, reject; unchanged full invocation succeeds.
- Fixed manifest missing/extra/malformed fields, arbitrary six names, wrong helper,
  command trailing-space drift, hash/posthash change => no target launch/acceptance.
- READY absent/10000/10001; launch evidence at500 assigned as500; duplicate invoke,
  lost assignment and genuine ACK loss => one launch, no prompt before bound.
- Pending/faulted ACK while timer advances; authentic concurrent Early/parent/tick;
  synchronized300000/360000 bursts; one attempt, no spin and no late effect.
- Each PID/creation/CIM/path/exact-command drift before send; full299999 vs300000,
  partial send, delayed receipt; actual timestamps and durable evidence distinguished.
- Result fault before callback finishes, missing/pending/failed retirement and late
  resource release: no early disposal, one safe release, no retroactive acceptance.
- Actual outstanding coordinator phone step invalidated during pending exit/assignment,
  stale/duplicate reply, CancelPhone failure; monitor failure denies authorization.
- Genuine complete scheduled transcript => Passed; remove each milestone/seal,
  wrong owner, early Deadline, REJECTED/COMPLETED, changed exit proof, unknown cleanup
  => not Passed. Explicit legitimate early path => NotExercised, not guessed.
- Source/import/default host inertness inspection plus scoped command/native/file/
  environment traps. Instrumentation counts are limited, not universal proof.

All eight C findings remain open until those behaviors are implemented and proved.
No native OS timing/ownership/pipe/CIM/exit/durability/command-line or App UI behavior
is certified by this design or synthetic tests. Native verification remains separate.
No additional final source review is implied; this document's builder check is
design-only, not a second review of repaired source or a live safety certificate.

## 8. Author proposals, builder discretion and next gate

Author proposals for user review: staged immutable local bindings rather than
mutable tuple updates; registration-before-submission with separate retirement;
cleanup-only quarantine beyond observation cap; scope-owned input revocation;
separate producer final write from evidence sealing; synthetic-only manifest for C.
These author proposals were included in the user's design approval; they are not
authorization to implement or run them.

Builder may select names/file layout/queue implementation and exact typed signatures
within these rules, preserving thirteen responsibilities and no new launch owner.
The implementation plan must freeze manifest byte vectors, helper synthetic profile,
operation ownership matrix, producer-seal validators and precise test cases before
source execution. Native feasibility of the chosen acquisition mechanism remains
a later explicit gate; approval here cannot authorize a new wire schema or native gateway.

Next: review/confirm revised implementation/test checklist. Implementation and
simulated test execution require their next explicit
approval. App/helper build, guardian run and App launch remain forbidden throughout
this design turn. Commit/push documentation only to existing dev branch for recovery.
