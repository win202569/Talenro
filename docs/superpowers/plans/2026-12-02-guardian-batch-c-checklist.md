# Guardian batch C orchestration Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans for the preserved current-session execution method. Steps are checkboxes, not authorization. One independent source review at the end, one regression-driven Important fix pass; no automatic re-review.

**Goal:** Connect the tested A/B contracts into a serialized, injected guardian runner and sole-launch coordinator, proving source/mock behavior without running either process.

**Architecture:** One owner changes state; asynchronous ports only return completion events. Deadline progress must not await a reader, writer, receipt flush or phone reply. The helper has no target-launch port; coordinator alone owns launch and original-exit proof. Production native composition remains unavailable until a separately approved gate.

**Tech Stack:** Existing .NET10/C#, xUnit2.9.3, PowerShell; no new packages.

**Spec:** [approved cooperative design](../specs/2026-11-16-windows-cooperative-close-guardian-design.md), [phase2 contracts Task4](2026-11-16-windows-guardian-phase2-adapter-contracts.md), [batch boundaries](2026-11-16-windows-guardian-phase2-execution-checklist.md).

## Authority and starting evidence

Planning only. User has NOT approved C implementation, tests, restore/build or any
launch. Source base6e1bcd96aa796a63d9fd1a21ee3e2b53ca99f52e. Historical managed575/575
and focused5/5 are from B repair, not a new C baseline. Existing worktree/branch:
`D:/Projects/Talenro/.worktrees/c12-b01-task9-coordinator`,
`codex/c12-b01-task9-coordinator`. No main merge, PR or worktree removal.
See [B repair evidence and residual limits](../../roadmap/2026-12-02-guardian-b-followup.md).

## Global Constraints

- Exact original process/native creation/CIM microsecond identity; path comparison
  OrdinalIgnoreCase, command line Ordinal, including quoted exe plus one U+0020.
- Preserve ordinary token, launcher/source/path/reparse and zero-target gates;
  separately approve/pin helper artifacts and all SIX new App artifacts. No auto-pins.
- READY response <=10000ms before launch; actual T0-to-BOUND <=10000ms. No test input
  before both binding acknowledgements. Lost coordinator acknowledgement never disarms.
- Target290000ms; send completion, app acceptance and own-close invocation <300000ms;
  original exit and finalization <360000ms. Observer wait <=2000ms, never renew T0.
- One claim/request/enqueue/callback; no reconnect/retry, kill, external HWND close,
  Environment.Exit, process termination right, security-policy modification or install.
- Phone reserve60000ms, last new prompt210000ms; Cancel on claim, cancellation,
  binding loss or termination. Stale confirmations never revive authority.
- Preserve old binaries, raw receipts, source pins and historical acceptance.
- C approval will cover managed Core/Tests compilation and mock PowerShell tests
  only. No App/helper project Build/Restore/run, native call, service or installation.
- Pending/missing Settlement is not proof; AllSettled is not successful effect,
  live lease release, durable receipt, original exit or final acceptance.
  WithinObservationCap additionally requires observed completion <360000.
- Injected submissions must return promptly to first suspension. An OS/runtime
  stall cannot be forcibly bounded; unresolved work remains UNKNOWN, not success.

## Files and interface map

Paths relative to `clients/windows/`. All listed creates/modifies are FUTURE.

| File | Responsibility |
|---|---|
| `CloseGuardian.Shared/GuardianEffectRunner.cs` (new) | Serialized state/effect owner and small injected runner contracts |
| `Talenro.CloseGuardian/GuardianHost.cs` (new) | Delegates to runner; no launch authority |
| `Talenro.CloseGuardian/Program.cs` (new) | Inert, fail-closed entry; no native/default composition in C |
| `Talenro.CloseGuardian/Talenro.CloseGuardian.csproj` (new) | Helper source project declaration only; not built/restored |
| `tests/guardian-coordinator.psm1` (new) | Sole coordinator wrapper; injected ports, inert import |
| `tests/guardian-coordinator.tests.ps1` (new) | No-start fake-port tests and forbidden-call traps |
| `Talenro.Demo.Tests/GuardianEffectRunnerTests.cs` (new) | Runner races, binding, evidence and settlement |
| `Talenro.Demo.Tests/GuardianHostTests.cs` (new) | Injected host delegation and missing-composition rejection |
| `Talenro.Demo.Tests/Talenro.Demo.Tests.csproj` | Explicit Compile links for runner/host only; no App/helper ProjectReference |

Existing A/B files are not blanket edit scope. A required contract correction
needs a failing regression and recorded justification; architecture/rights/schema
changes require fresh approval. Receipt/clock/peer contracts physically reside in
Windows source but are already linked into managed tests; do not duplicate them.

### Proposed C interface decisions

Retain `GuardianEffectRunner.RunAsync(CancellationToken ct) -> Task<AdapterStatus>`
and `GuardianHost.RunAsync(CancellationToken ct) -> Task<AdapterStatus>`.
Both use constructor-injected dependencies, never environment-derived factories.
`GuardianHost(GuardianEffectRunner runner)` only delegates. Runner construction:
`GuardianEffectRunner(GuardianRunnerPorts ports)`.

Define `GuardianRunnerPorts` in the runner file as a sealed dependency record:
`GuardianPolicy Policy`, `ProcessIdentity Guardian`, `ProcessIdentity App`,
`ProcessLease OriginalApp`, `PipeLease AppPipe`, `IPeerIdentity Identity`,
`IFrameTransport Transport`, `IReceiptSink Receipts`, `IGuardianClock Clock`,
`IDeadlineWaiter Deadlines`, `GuardianControlSession Control`,
`GuardianHandshake Handshake`, `GuardianPhoneSteps Phone`,
`ReadOnlyMemory<byte> ApplicationKey`,
`Func<CancellationToken,Task<AdapterResult<byte[]>>> ReadControl`,
`Func<CancellationToken,Task<AdapterResult<AdapterValue<bool>>>> ObserveParentLoss`.
This runner starts after assignment/adoption; host/coordinator bootstrap ordering
is tested separately. Constructor rejects absent dependencies/mismatched policy or
identity; it does not accept public Verified/Bound/ExitVerified booleans as authority.
The guardian never manufactures OriginalExit: coordinator owns that evidence.
Copy the32-byte application key into runner-owned storage, never log it, clear it
at terminal transition; immutable outbound bytes remain owned until transport
settlement. Use the completed BoundSession challenges/counters to encode app-v1
CLOSE_NORMAL, not control-v2 or a fresh session with reset counters.

`Invoke-GuardianCoordinator -Ports <hashtable> -Policy <hashtable>` remains the
PowerShell surface. Required injected members: `Preflight`, `StartGuardian`,
`AwaitReady`, `CaptureOrigin`, `LaunchTarget`, `AssignTarget`, `AwaitBound`,
`ObserveOriginalExit`, `PostRunHashes`, `FinalizeEvidence`, `CancelPhone`, `WaitNext`.
Each returns one structured object (not pipeline noise); asynchronous members
return Task, never block the owner. Missing/extra members or malformed results
reject before launch. Policy contains reviewed inputs, not verification flags.
Only verified retained-handle/session results issued by the trusted injected
composition can advance launch/binding; raw hashtable booleans cannot do so.
The test composition uses fixed fake identities and real A/B validators. Production
composition is deliberately absent; module import defines functions only.

Result object fields: `Status` (NotStarted/Rejected/Unknown/Completed), `RunId`,
`LaunchAttempted`, `PromptsAllowed`, `OriginalExitVerified`, `Finalized`,
`ScheduledCoverage` (NotExercised/Failed/Passed), `ErrorCode` (fixed allowlist).
Completed is not equivalent to Passed. No keys, raw frames, challenges, remote
handle values or exception dumps in output. No command-line policy/hash override.

## Review Focus

1. Completion bursts at300000/360000: deadline takes precedence over stale effects (C1/C2).
2. Cancellation callback still uses a returned resource: do not dispose or finalize early (C2).
3. Genuine control ACK loss after app BOUND: guardian stays armed, coordinator cannot prompt/relaunch (C3).
4. Delayed launch evidence or forged success flags: preserve500ms and reject untrusted authority (C3).
5. Import/default helper setup or stale phone reply: zero real calls and no renewed input authority (C3/C4).

## Preflight after separate C execution approval

- [ ] Read AGENTS, this plan, both specifications and B final disposition; check
  branch, clean/owned diff, upstream and ordinary-token host. Any other relevant
  test session must be reconciled first; no automatic termination/retry.
- [ ] Inspect project links/test harness: no App/helper reference, static native
  initialization, real launch, production module import side effects or new restore.
- [ ] Run M once below as fresh baseline; record actual count/exit/session. Missing
  assets, testhost infrastructure failure or unreturned session stops execution.
- [ ] Record interface preflight: A session PrepareSend precedes transport;
  Sent consumes full completion time; B receipt stamp gates dependent effects;
  B cancellation settlement is not an authorization token. No raw bool shortcut.

## C1 — serialized runner and independent deadlines

Files: runner and runner tests, Tests csproj links.
Consumes existing GuardianState.Advance, GuardianControlSession and GuardianHandshake;
produces the proposed runner/ports interface above, no real composition.

- [ ] Add `TimerProgressesWhileControlReadNeverCompletes`: bound fake session,
  pending read, tick289999 => claims0; tick290000 => claims1; read still pending.
- [ ] Add `ConcurrentEarlyParentLossAndTickClaimOnce`: release events together;
  claims1 and eventual send<=1; wire reason equals the actual winning claim.
- [ ] Add `DeadlineWinsOverCompletionBurst`: pending operation completes at300000
  and360000; Assert.Equal(0, additionalSends); no later completion revives state.
- [ ] Run G: expected intended missing-contract/behavior failure, not host failure.
- [ ] Implement RunAsync: single owner with bounded pending operations, independent
  absolute-deadline waiter, no await of individual I/O on owner. Each wake samples
  clock before completion processing; terminal state rejects future effects.
  Queue overflow => terminal failure, no drop-and-continue. Do not put a blocking
  gateway on Task.Run and call that a guaranteed deadline.
- [ ] G then M: exit0, explicit counts,0 unexpected skips; commit explicit files.

## C2 — claim, send, retirement and evidence

Files: runner/runner tests. Consumes IPeerIdentity.VerifyAsync, IReceiptSink.AppendAsync,
IFrameTransport.SendOnceAsync, AdapterResult.Settlement; produces state-driven effects.

- [ ] `BlockedClaimFlushNeverSends`: release flush after300000 => sends0, no retry.
  `ClaimStampBeforeDeadlineButResumeLate`: stamp299999, owner300000 => sends0.
- [ ] `ReverifyBeforePhysicalSend`: PID/native creation/CIM/command trailing-space
  change between claim and send => sends0, while unchanged bound instance sends1.
- [ ] `FullSendBoundary`: complete299999 timely;300000 not timely; partial/failed
  send consumes attempt; ACK success never repairs partial send or missing receipt.
- [ ] `LateCleanupCannotAuthorize`: held callback/resource across360000 =>
  Finalized=false, Unknown, disposals0 until real retirement; then disposal1,
  no send/retry and no retroactive finalized-within-cap result.
- [ ] `MissingSettlementBlocksFinalization`: missing/pending/cleanup-failed/late
  settlement rejects finalization; timely settlement alone never proves exit.
- [ ] Run G for RED, implement only these guards and tracked ownership. Cancel
  phone before claim/fault/termination; invalidate effects at300000; at360000
  return Unknown if cleanup unproved, retain resources for safe late retirement.
- [ ] G then M GREEN; explicitly commit source/tests and evidence record.

## C3 — coordinator launch, binding and phone cancellation

Files: coordinator module/tests; runner tests for cross-session ACK-loss case.
Consumes the injected coordinator members above and real A/B control validators;
produces structured provisional/final evidence, never a caller-set Verified flag.

- [ ] `MissingReadyLaunchesNothing`, `Ready10000Accepted10001Rejected`;
  rejected preflight/hash/ordinary-token/exact-command/path gate => launch0.
- [ ] `DelayedLaunchEvidencePreservesOrigin`: CaptureOrigin once before sole
  LaunchTarget; acquired at500 => assigned elapsed500, never0. Duplicate invoke
  within same session or lost assignment delivery => launch<=1, no reassignment.
- [ ] `Bound10001BlocksPrompts`, `LostBoundAckKeepsGuardianArmed`: app bound via
  authentic transcript; dropped final control ACK => prompts0, launch1; guardian
  still claims at290000. Coordinator cannot synthesize app BOUND.
- [ ] `EveryTerminalPathCancelsPhone`: claim/cancel/fault/binding loss/end each
  invalidates outstanding step. Prompt210000 allowed,210001 denied; confirmation
  after60000 denied; late/duplicate/wrong-step reply => additional actions0.
- [ ] `ExitRequiresOriginalHandleProof`: PID absence/ACK/UI receipt alone each
  gives OriginalExitVerified=false. Verified original exit359999 can qualify;
  exit360000 cannot. Early/ParentLost/manual/exited-before-claim => NotExercised
  for scheduled coverage. Contradictory receipts/hash changes => no Passed.
- [ ] Run P for RED; implement module functions with no top-level action, no
  default real ports or parent environment writes. WaitNext<=2000ms, absolute
  time origin, phone never gates timer, each downstream effect requires evidence.
- [ ] P, G, M GREEN; explicit checkpoint, no actual process launch.

## C4 — helper source boundary and final source handoff

Files: helper project/Program/GuardianHost, GuardianHostTests, Tests csproj links.
Consumes runner.RunAsync; produces host.RunAsync only, never a target launcher.

- [ ] `HostDelegatesOnceWithoutLaunchPort`: fake runner dependencies, normal host
  call drives same runner; duplicate RunAsync rejected. No reflection/default factory.
- [ ] `MissingProductionCompositionFailsClosed`: source entry rejects absent
  composition without reading ambient bootstrap, creating pipe/timer, native call
  or starting child. Link testable host logic, NOT Program entry into Tests.
- [ ] P tests trap Start-Process, process kill, CIM, native/build/restore, environment
  mutation and filesystem receipt writes before import; import and missing ports
  cause zero calls. Inspect harness traps before running it; no package install.
- [ ] G/P RED, implement host and inert entry; helper project uses explicit links,
  no launch targets, no App reference, no auto native initialization. C does not
  deliver a runnable native helper: that composition/build is a later gate.
- [ ] G/P/M GREEN. Inspect diff for forbidden authority and source-only boundary.
- [ ] Independent read-only C source review; one RED/GREEN Important fix pass,
  final full managed/mock verification; document all deferred minors/non-judgments.
- [ ] Update roadmap/recovery, explicitly commit/push dev branch and verify remote
  SHA. Keep old artifacts/pins/raw records. Stop: D/native build/live not approved.

## Command sheet — future commands, NOT executed while writing this plan

Run serially in the existing worktree and verified ordinary host. Use already
verified absolute PowerShell path if `pwsh` is unavailable; never install/guess it.

```powershell
# M: only Core/Tests compilation
dotnet test ./clients/windows/Talenro.Demo.Tests/Talenro.Demo.Tests.csproj --no-restore
# G: selected linked managed logic
dotnet test ./clients/windows/Talenro.Demo.Tests/Talenro.Demo.Tests.csproj --no-restore --filter 'FullyQualifiedName~Guardian'
# P: only after the new harness exists and forbidden-call traps are inspected
pwsh -NoProfile -File ./clients/windows/tests/guardian-coordinator.tests.ps1
git diff --check
```

GREEN requires exit0, explicit discovered/pass counts,0 failures/unexpected skips,
and real-native/launch/build invocation0. A missing harness is a blocker, not
permission to substitute a production entry. No RunApproved, dotnet run, helper
project build/restore or App build. Unexpected hangs stop for read-only checks;
process termination requires new specific authorization, not reuse of B approval.

## Self-review and next approval

Coverage: independent owner/timer C1; receipt/identity/send/cleanup C2; READY/T0/
BOUND/phone/original-exit C3; helper/no-start boundary C4. Review Focus mapped to
named regressions. Current class/method names were checked against A/B source;
new signatures are explicitly proposals, not claims of existing APIs.
Known limitation: native production composition/ownership/nonblocking behavior,
helper project compatibility, App callback/activation and real evidence remain
NOT_VERIFIED. B's minor separate-acceptor fixture suggestion stays deferred.
No schema/rights/deadline relaxation proposed. Preserve current-session execution
plus one independent final review. Ask the user to confirm this checklist before
implementation; approval of this document alone does not authorize a live run.
