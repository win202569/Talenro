# Guardian Batch C Contract Repair Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans for the preserved current-session implementation method. Steps are checkboxes, not execution permission. This continues the existing single regression-driven review repair pass; do not dispatch another source review automatically.

**Goal:** Repair all eight C review findings with invocation-bound authority, independently tracked retirement, attributable evidence and deterministic managed/mock tests.

**Architecture:** Keep PowerShell sequencing and thirteen logical ports. Managed contracts validate immutable authority and own operation retirement; the guardian's close timer is independent of ACK/receipt waits. No production/native composition.

**Tech Stack:** Existing C#/.NET10, xUnit2.9.3 and PowerShell7; no new packages.

**Spec:** [approved contract revision](../specs/2026-12-03-guardian-batch-c-contract-revision-design.md).
Read [original C checklist](2026-12-02-guardian-batch-c-checklist.md) and
[review findings](../../roadmap/2026-12-02-guardian-batch-c-review-blocker.md).
This supersedes conflicting C local interfaces only; existing A/B tests and safety
requirements remain. No wire v1/v2 schema or process-right changes.

## Authority and baseline

2026-12-03: user approved design and requested this checklist only. Source remains
`f7c52b03`; latest design checkpoint `caa549c6`. Historical592/592 managed and30
mock assertions passed on the unaccepted candidate, NOT this repair. No tests run
in planning. Existing worktree `D:/Projects/Talenro/.worktrees/c12-b01-task9-coordinator`,
branch `codex/c12-b01-task9-coordinator`. Execute only after checklist confirmation
and explicit source/mock approval; approval may be limited to a named task range.

## Global Constraints

- Exact retained original process and connected pipe; native creation and CIM
  microsecond checks. Path OrdinalIgnoreCase; command Ordinal, quoted exe plus
  exactly one U+0020, no trimming, PID-only lookup or replacement original.
- Ordinary token/user/session, zero-target inventory, source/launcher/helper/six-App
  pins, roots/reparse checks retained. No auto-pins or caller-selected artifact names.
- READY <=10000ms on prelaunch clock; actual T0-to-BOUND <=10000ms. Two ACKs before
  input; captured T0 once immediately before sole launch; acquired500 means500.
- Scheduled claim >=290000ms. Full send, App acceptance/invocation <300000ms.
  Original exits, final seals and final decision <360000ms. Deadline first on wake.
- One launch/claim/request/enqueue/callback, no reconnect/retry, force termination,
  external HWND close, new rights, install, security-setting or environment changes.
- Phone reserve60000ms, latest prompt210000ms, wait<=2000ms; revoke on claim,
  cancellation, binding loss or end; stale replies cannot restore authority.
- Observation ends by360000 when scheduled; unproved cleanup returns Unknown.
  Cleanup-only quarantine may outlive observation; no late effect or verdict upgrade.
  No guaranteed physical deadlines under OS/runtime stall or crash.
- Result Task completion/cancellation is not retirement, durability or exit proof.
  Never dispose live callback resources or erase in-use buffers to meet a deadline.
- Only Core/Tests managed compilation and mock harness permitted by future approval.
  No App/helper Build/Restore/run, dotnet run, native gateway, real process launch,
  receipt files outside synthetic fixtures, service or live observation.
- Preserve old artifacts/pins/raw records; never commit secrets/caches/raw sessions.
  Existing dev branch checkpoints only; no main merge, PR, force-push or deletion.

## Review Focus

1. Genuine foreign objects with identical metadata must not certify this invocation (R1/R4).
2. Faulted public result while cancellation callback still uses a resource must not release it (R2).
3. Genuine App BOUND plus stuck/faulted final ACK must leave one timely guardian claim (R3).
4. Process exit plus plausible FINAL must not substitute for durable source/retirement evidence (R4).
5. Pending exit plus stale phone reply or throwing cancellation callback must not revive input (R5).

## Files and dependency map

Paths below relative to `clients/windows/`. All source changes are FUTURE.

| Files | Responsibility / task |
|---|---|
| `CloseGuardian.Shared/GuardianManifest.cs` new | R1 canonical fixed manifest and pre/post validation |
| `CloseGuardian.Shared/GuardianInvocation.cs` new | R1 scope, ready/assigned identity and launch latch |
| `CloseGuardian.Shared/GuardianSessionBinding.cs` new | R1 role-local session/key binding view without coordinator authority |
| `CloseGuardian.Shared/GuardianOperations.cs` new | R2 registered operation lifetime and quarantine |
| `CloseGuardian.Shared/GuardianEvidence.cs` new | R4 producer collection, seals and correlation |
| `CloseGuardian.Shared/GuardianCoordinatorPorts.cs` new | R5 exact typed request/port surface, not owner loop |
| `CloseGuardian.Shared/GuardianInputAuthority.cs` new | R5 revocation monitor and numbered step authority |
| `CloseGuardian.Shared/GuardianHandshake.cs` | R1 private session/key-owner binding, existing wire unchanged |
| `CloseGuardian.Shared/GuardianAdapterContracts.cs` | R2 minimal independent operation-registration contract |
| `CloseGuardian.Windows/LocalPipe.cs`, `PeerIdentity.cs`, `GuardianReceipts.cs` | R2 owner hooks; R3 physical stamps; R4 receipt ownership/flush evidence |
| `CloseGuardian.Shared/GuardianCoordinator.cs` | R4 original App/guardian exit validators; remove rows-only final authority |
| `CloseGuardian.Shared/GuardianEffectRunner.cs`, `GuardianState.cs` | R3 timer/ACK, evidence-gated effects, safe retirement |
| `Talenro.CloseGuardian/GuardianHost.cs`, `Talenro.CloseGuardian.csproj` | R3/R6 explicit links and lifetime delegation only |
| `tests/guardian-coordinator.psm1`, `.tests.ps1` | R5 existing sequencing with typed contracts, synthetic integration |
| `Talenro.Demo.Tests/GuardianCoordinatorHarness.cs` | R1–R5 real validators over synthetic facts, no forged proofs |
| `Talenro.Demo.Tests/GuardianManifestTests.cs`, `GuardianInvocationTests.cs`, `GuardianOperationTests.cs`, `GuardianEvidenceTests.cs`, `GuardianInputAuthorityTests.cs` new | Corresponding focused regressions |
| Existing `GuardianEffectRunnerTests.cs`, `GuardianCoordinatorTests.cs`, `GuardianHostTests.cs`, `GuardianOutboundPreparationTests.cs` | Extend/replace deficient cases without removing valid gates |
| `Talenro.Demo.Tests/Talenro.Demo.Tests.csproj` | Explicit source links, Core-only ProjectReference |

R1 -> R2 -> R3; R1/R2 -> R4; R1/R2/R3/R4 -> R5 -> R6. No native implementation
files, App lifecycle/XAML changes or executable bootstrap in this plan. Coordinator
authority files must NOT be linked into helper. SessionBinding is the mandatory
common view; it must not reference InvocationScope, AssignedBinding or exit issuers.
Only coordinator Invocation/Evidence code references those coordinator types.

## Shared contract sheet — proposed, not present APIs

All proof types sealed with internal issuance, no public setters/record-copy or
serialization restoration; raw reading records are data, never proof. Methods return
existing `AdapterResult<T>` unless noted. Fixed error codes only, no secret ToString.
Collections defensively copied. Exact type identity, not FullName/duck typing.

### R1 binding types

- `ReviewedManifest.Parse(ManifestInput input, string reviewedDigest) -> AdapterResult<ReviewedManifest>`.
  `ManifestInput` contains the fields in the canonical appendix below, not verified flags.
- `InvocationScope.Create(ReviewedManifest manifest, Guid runId, ProcessIdentity coordinator) -> AdapterResult<InvocationScope>`;
  `TryEnter() -> bool` consumes invocation once; `TryConsumeLaunch() -> bool` consumes launch once.
- `RegisterReady(ProcessLease guardian, PipeLease controlPipe, GuardianControlSession control, VerifiedPeer peer, ReadOnlyMemory<byte> readyFrame, long readyAgeMs) -> AdapterResult<ReadyBinding>`.
  Validate against scope expectations; scope registers control/key owner before receiving READY.
- `BindLaunch(ReadyBinding ready, LaunchOrigin origin, LaunchResult launch) -> AdapterResult<AssignedBinding>`.
  `LaunchOrigin(long Ticks,long Frequency)`; `LaunchResult(ProcessLease Original, IdentityEvidence Identity,long AcquiredMs)`.
  Origin must be the exact captured object registered before launch, not equal replacement.
- `AssignedBinding` holds scope/ready identity, immutable `GuardianPolicy`, original App
  reference, guardian original reference, App/guardian identities and acquisition age.
  `ReadyBinding` holds scope/guardian/control references and separate prelaunch proof.
- `AssignedBinding.Session` exposes `GuardianSessionBinding`: role-local opaque
  token, GuardianPolicy, expected role/identities and private capability-owner
  references only. Guardian obtains its local instance from validated assignment/
  handshake, not deserialization of a coordinator reference. No launch or exit APIs.
- Private session factories bind both handshake/control to the registered capability
  owner; add `MatchesBinding(GuardianSessionBinding binding) -> bool` as internal validation,
  no caller-set key-match boolean. Shared runner binding view has no launch/exit issuer.

### R2 ownership types

- `OperationRegistry.Register<T>(OperationKind kind, ResourceUseSet resources, long deadlineMs) -> OperationRegistration<T>` before submission.
- `OperationRegistration<T>.Submit(Func<OperationContext,Task<AdapterResult<T>>> submit) -> OwnedOperation<T>` only once.
- `OperationContext` has registered identity, cancellation token, origin-bound clock
  and `Track(Task continuation, RetirementPart part)`; all resource-using children
  and cancellation callbacks registered before they can run. Closing registration
  forbids new users; attempted late registration fails rather than escaping tracking.
- `OwnedOperation<T>` exposes `Result:Task<AdapterResult<T>>`, `Retired:Task<RetirementProof>`
  and `RequestCancellation() -> Task` (same task each time). Constructor internal.
- `RetirementPart` exactly Operation, Waiter, Cancellation, Cleanup. Registry tracks
  actual completion/fault and per-resource users. `RetirementProof` distinguishes
  quiescent vs successful cleanup and observed completion time; error != success.
- `ResourceUseSet` contains registered lease/key/buffer holds; no arbitrary numeric
  handles. `OperationRegistry.Revoke() -> void` denies effects synchronously;
  `RetireAsync() -> Task<RetirementSummary>` joins owned users then releases once.
  `RetirementSummary` reports quiescence/cleanup/time, not successful close.
- Registry has separate Effect and Evidence phases, allocated at scope creation.
  Freeze Effect registration before producer FINAL; evidence/final-writer operations
  are registered in the reserved Evidence phase. Seal Evidence only after its last
  writer/collector retires. Global Revoke denies new effects, not already-registered
  cleanup; neither phase can reopen after sealing or after360000 for acceptance.
- `BoundedPort` receives an explicit registered `OperationContext` on the C path;
  it registers its inner operation/waiter/cancel/discard before public result can
  return. Preserve old A/B overloads for existing tests, but C rejects unregistered
  dependencies. Do not infer independent retirement from optional result.Settlement.

### R4 evidence types

- `OriginalExitFacts` separates native and managed PID/creation/signal/exit-code/
  exit-time fields; existing combined PID/creation is insufficient for agreement.
- `CoordinatorOriginalExit` constructed only by scope from AssignedBinding and
  registered `IOriginalExitReader`; `ObserveAsync(OperationContext context) -> Task<AdapterResult<OriginalExitProof>>`.
  Guardian-retirement observer has same raw validation but issues `ProducerExitProof`,
  never target `OriginalExitProof`. Both use their originally retained leases.
- `ReceiptResourceFacts` contains provider's actual opaque resource identity,
  producer, root/path/ancestor facts, exclusive-create/append readings and bytes;
  `FlushFacts` ties completed append operation, sequence and byte digest to that resource.
- `ProducerCollector.CollectAsync(AssignedBinding binding, PeerRole role, OperationContext context) -> Task<AdapterResult<ProducerEvidence>>`.
  Constructor registers exactly one `IProducerEvidenceSource`, reading raw resource,
  row/flush facts; remote seal also requires registered producer exit proof.
  Local coordinator seal requires registry retirement and final writer settlement.
- `IProducerEvidenceSource.ReadAsync(OperationContext context) -> Task<ReceiptSnapshot>`;
  `ReceiptSnapshot(ReceiptResourceFacts Resource,IReadOnlyList<ReceiptRow> Rows,IReadOnlyList<FlushFacts> Flushes)`.
  Resource identity is provider-owned token registered before reads, not a supplied
  filename; flush facts reference registered append identities and exact committed
  row-byte digests. Every row must be covered. Missing ownership/flush facts reject.
  Remote source acquisition remains a later native gate; C fakes use real collector
  validation, not direct ProducerEvidence construction.
- `EvidenceBundle` is internal-issued immutable snapshot of three ProducerEvidence
  objects plus ReadyBinding, exact OriginalExitProof and post-manifest proof.
- `CoordinatorCorrelator.Finalize(AssignedBinding binding, EvidenceBundle evidence, long nowMs) -> AdapterResult<CoordinatorFinalProof>`.
  No public raw-row or all-true-owner fallback. Scope pins the exact accepted exit
  object; final proof references it, bundle and same scope. Status Unknown/Failed
  distinct from close coverage; existing CloseVerdict.NotExercised only when justified.

### R5 port boundary

PowerShell entry becomes `Invoke-GuardianCoordinator -Scope <InvocationScope> -Ports <GuardianCoordinatorPorts>`;
no Policy override. Missing/legacy hashtable arguments reject without side effects.
Port adapter factory validates exact delegates/composition before TryEnter; never
passes a bare Task through as OwnedOperation. Every asynchronous port consumes its
registered `OperationContext`; immutable request carries the appropriate binding.

| Responsibility | Inputs besides OperationContext | Result payload |
|---|---|---|
| Preflight | ReviewedManifest | PreflightReadings (raw complete field observations) |
| StartGuardian | validated scope preflight | GuardianLaunch (retained guardian/control connection) |
| AwaitReady | GuardianLaunch | byte[] authenticated READY frame |
| CaptureOrigin | ReadyBinding | LaunchOrigin, synchronous trusted counter read |
| LaunchTarget | ReadyBinding, registered LaunchOrigin | LaunchResult |
| AssignTarget | AssignedBinding | PreparedControlSend (session-owned bytes plus actual SendReceipt) |
| AwaitBound | AssignedBinding, expected sequence2 or3 | byte[] ACK |
| ObserveOriginalExit | AssignedBinding | OriginalExitProof via registered observer |
| PostRunHashes | ReviewedManifest | raw complete manifest observations, validator issues PostManifestProof |
| FinalizeEvidence | AssignedBinding, exact exit, PostManifestProof | CoordinatorFinalProof via registered collectors/correlator |
| CancelPhone | revoked scope | cancellation completion only, never authority |
| WaitNext | typed prelaunch/postlaunch clock, int maxMs<=2000 | WakeSnapshot (age and completed registered operation IDs) |

`GuardianCoordinatorPorts` typed class stores these thirteen responsibilities;
port delegates may be backed by PowerShell scriptblocks but conversion checks exact
input/result types. CaptureOrigin and bounded in-memory validation are synchronous;
WaitNext waits only on already registered tasks/deadline with cancellation. It may
not block on an individual port result. All other potentially blocking work uses
OwnedOperation. StartGuardian is a synthetic delegate in C, NOT Process.Start.

`GuardianInputAuthority` owns existing GuardianPhoneSteps, scope and registered
`RevocationMonitor`; `TryPrompt(int step,long nowMs) -> bool`,
`Confirm(int step,long nowMs) -> bool`, `Revoke(InputStopReason reason) -> void`.
Monitor inputs are authenticated local cancellation/binding events, validated
guardian claim stream and local deadline. Unknown/faulted freshness denies input;
no new heartbeat/claim wire message. No computer input is generated by these APIs.

## Canonical manifest / fixture decisions (R1)

Version1 canonical bytes: ordered fields, each `uint32 UTF8-name-length LE`, name,
`byte tag`, payload. Tag1=string (uint32 byte length + strict UTF8), tag2=int64 LE,
tag3=map (uint32 count + ordinal-sorted pairs of length-prefixed strict UTF8 strings).
Reject unknown/repeated fields, invalid UTF8, NUL, overflow, tails and case-colliding
path keys. Hash SHA256 over all bytes, lowercase hex; no normalization of strings.

Fixed order/type: Schema/2, Mode/1, SourceCommit/1, Sources/3, Launcher/3,
HelperProfile/1, HelperArtifacts/3, AppArtifacts/3, CandidateRoot/1, HelperRoot/1,
ReceiptRoot/1, AppCommand/1, HelperCommand/1, UserSid/1, SessionId/2,
ReadyMs/2, BoundMs/2, ClaimMs/2, RequestMs/2, ObservationMs/2, PhoneMs/2, PromptMs/2, WaitMs/2.
Integer values: Schema1, SessionId1,10000,10000,290000,300000,360000,60000,210000,2000.
`Launcher` keys exactly CommandName,CommandType,ImplementingType,PowerShellVersion,
Edition,AssemblyName,AssemblyVersion,FileVersion,Sha256. Sources is a nonempty
reviewed list (not an ambient directory); all hashes exactly64 lowercase hex.
AppArtifacts exact six names in spec. Roots fully qualified, no relative escape;
derived file paths remain under their named roots and all ancestors checked.

Synthetic fixture: Mode=`SyntheticOnly`; SourceCommit=40 ASCII '1'; Sources contains
`fixture-source.cs`=>64 '2'; helper profile=`mock-framework-dependent-v1`, four fixed
entries `Talenro.CloseGuardian.exe`, `.dll`, `.deps.json`, `.runtimeconfig.json` each
64 '3'; six App entries each64 '4'; root paths `C:\fixture\app`, `C:\fixture\helper`,
`C:\fixture\receipts`. Commands are exact quoted corresponding .exe plus U+0020.
SID=`S-1-5-21-1-2-3-1001`. Launcher values: CommandName=
`Microsoft.PowerShell.Management\Start-Process`, CommandType=`Cmdlet`,
ImplementingType=`Microsoft.PowerShell.Commands.StartProcessCommand`,
PowerShellVersion=`7.6.9`, Edition=`Core`,
AssemblyName=`Microsoft.PowerShell.Commands.Management.dll`,
AssemblyVersion=`7.6.0.500`, FileVersion=`7.6.9.500`, Sha256=64 '5'.
This is not a production output declaration or a native pin set; live eligibility
always false. Future helper packaging/pins require separate reviewed manifest.

Freeze these literal encoding vectors in tests, not generated expected values:
string payload `"A" ` => `0400000022412220`; int64 290000 => `d06c040000000000`;
field Schema/tag2/value1 => `06000000536368656d61020100000000000000`.
Before writing serializer implementation, assemble and check the complete fixture
bytes/digest with an independent test-only reference encoder using the fixed field
list above; commit its literal bytes/digest as the golden fixture. Production encoder
must never compute its own test expectation. This is an explicit R1 test-preparation
step, not runtime regeneration of reviewed input or permission to generate live pins.

## Preflight — after source/mock execution approval only

- [ ] Read AGENTS/spec/this plan and original review. Verify clean/owned diff,
  expected branch/origin and ordinary-token execution host. Reconcile existing test
  sessions read-only; no automatic termination or reuse of old B kill approval.
- [ ] Inspect Tests links (Core-only reference), helper inert entry and fake ports;
  no App/helper build path or static native initialization. Do not invoke native
  code just to establish test isolation.
- [ ] Record interface preflight: R1 bindings -> R2 registered ownership -> R3 runner;
  R4 raw evidence cannot become R5 proof by type-name matching. Verify no helper
  dependency on coordinator issuer. Any required wire/rights expansion stops.
- [ ] Run M once as fresh baseline. Expected exit0, actual discovered/pass counts,
  no failures/unexpected skips. Missing assets/host failures/unreturned session:
  stop and inspect; no install, restore, timeout increase or automatic rerun.

## R1 — fixed manifest and invocation ownership

Files: new Manifest/Invocation/SessionBinding sources and tests; Handshake binding hooks;
Tests explicit links, harness fixture and `Fixtures/guardian-manifest-v1.json` new.
Consumes existing GuardianPolicy, ProcessLease, VerifiedPeer/control validators;
produces R1 types above. No caller supplies a trusted Ready/Assigned constructor.

- [ ] Prepare independent literal golden bytes/digest as appendix requires; add tests:
  `CanonicalManifestGolden` (`Assert.Equal(goldenBytes, Encode(input))`);
  `ManifestRejectsMissingExtraOrMalformed` (`LaunchCount==0` for each required field);
  `ExactCommandWhitespace` (`TrimmedCommand rejected`, unchanged accepted).
- [ ] Run F Manifest for RED: expected missing contract or wrong canonical/assertion,
  not missing assets/tool. Implement only schema/copy/digest/preflight comparison.
- [ ] Run F Manifest: expected all discovered cases pass. Add genuine independently
  valid foreign READY/control/lease/key-owner fixtures; assert rejected even when
  metadata equal. `ChangedCapturedOriginRejected`, `TryEnterTwice`,
  `LaunchLatchConsumedBeforeThrow` assert0 extra launches; same scope positive accepted.
- [ ] Run F Invocation RED; implement staged bindings/session ownership; run F
  Invocation + G + M GREEN. Clock handoff test asserts AcquiredMs=500 and assigned
  policy T0 equals captured ticks, not receipt time. Record counts and explicit files.
- [ ] Commit scoped R1 source/tests/golden fixture and evidence only. Do not activate
  the new contract in production or mark whole C accepted.

## R2 — registered operation and cleanup ownership

Files: Operations, AdapterContracts, LocalPipe/PeerIdentity/GuardianReceipts owner
hooks; GuardianOperationTests and existing A/B transport/identity regression tests.
Consumes scope identity/R1 resource references; produces OwnedOperation/Retirement
contracts. Keep original adapters' success semantics; independent owner added.

- [ ] Write `PublicFaultDoesNotRetireCallback`: fault Result while tracked callback
  holds resource; assert `Retired.IsCompleted==false`, disposal0 at360000; release
  callback=>disposal1, returned observation staysUnknown. Also pending result,
  cancellation fault, failed cleanup, missing child registration and late settlement.
- [ ] Run F Operation RED; implement registration-before-submit and shared cancellation
  task; track actual inner B operation/waiter/discard even when public result faults.
- [ ] Add `InUseKeyNotZeroedBeforeRetirement`, `DuplicateCancelJoinsSameTask`,
  `ForeignRetirementRejected`, `NoDefaultCompletedResources`, `QueueOverflowFailsClosed`;
  assert key/lease release once, no close authority, registry bounds64 outstanding
  operations/64 queued completions, overflow rejects rather than dropping events.
- [ ] Run F Operation RED then GREEN; G and M GREEN. Synthetic blocking tests use
  signaled barriers, finally-release and a test-only5s failure escape, not sleeps;
  do not enlarge application/runner deadlines or VSTest host timeout.
- [ ] Commit explicit R2 files and results. If a B gateway cannot expose independent
  lifetime, report that boundary unsupported; never accept result.Settlement as a
  fabricated owner ticket. Keep affected integration disabled until resolved.

## R3 — bound runner, independent ACK and send evidence

Files: EffectRunner, GuardianState, Handshake, runner/outbound/host tests, host
delegation and explicit helper source links only. Consumes R1 binding view/R2
operations. Preserve `RunAsync(CancellationToken)->Task<AdapterStatus>` and separate
ResourcesSettled; no exit issuer in helper. No build of helper project.

- [ ] Add authentic handshake with pending/faulted/lost control ACK at App BOUND.
  Assert at289999 claims0, after processed290000 wake claims1, sends<=1; control
  prompts0. Barrier proves owner processed each wake; count waiter subscriptions
  and assert no repeated completed-deadline spin. Run F EffectRunner RED.
- [ ] Implement separate ACK task ownership; BOUND persistence deadline10001
  (inclusive10000). Every ready effect resamples clock. Independent tick can consume
  claim once but cannot bypass pending/failed mandatory receipt or identity checks.
- [ ] Add authenticated Early/control message concurrent with parent loss and tick;
  assert winning reason equals wire reason, claim1/send<=1. Burst tests hold owner
  completion until clock300000 or360000, wait processed barrier, assert no new send.
- [ ] Add identity-drift theories for PID/native creation/CIM creation/path/command
  trailing space at claim and physical send. Unchanged instance sends once; each
  drift sends0. Pending CLAIM flush released at300000 sends0; stamped299999 but
  owner wake300000 sends0. Run focused cases RED before guard implementation.
- [ ] Bind session/key owner and implement physical start/completion stamps, separate
  receipt durability; test completion299999/300000/partial/receipt failure. Claim
  persistence is prerequisite; SEND_STARTED describes actual transport event, not
  pre-send intent. Record event rows in actual order with separate flush proof.
- [ ] Test successful terminal lifecycle retires effects, writes FINAL, then retires
  final writer before normal Run return; pending cleanup at360000 yieldsUnknown and
  quarantine. ACK failure cannot undo arming; receipt/identity failure blocks send.
  After the sole request, register one App ACK read on the existing pipe and validate
  existing v1 App->Guardian seq4 against the same BoundSession. A valid ACK permits
  terminal bookkeeping only after full send/evidence checks; it never proves App
  invocation/exit or repairs a partial send. Missing ACK remains unresolved until
  deadline/cancellation, thenUnknown; no reread/retry. This is distinct from final
  control ACK delivery and introduces no frame type or new close owner.
- [ ] G + M GREEN, explicit commit. Program remains inert exit2; no default factories,
  process-start methods, App wiring or attempt to demonstrate actual process exit.

## R4 — original exit and provenance-bearing correlation

Files: Evidence, Coordinator, GuardianReceipts provider/collector interfaces;
GuardianEvidenceTests/GuardianCoordinatorTests and raw-source harness fakes.
Consumes R1/R2; produces sealed bundle/final proof, not raw row acceptance.

- [ ] Add `ForeignOriginalProofCannotFinalize`, `DifferentGenuineExitProofRejected`,
  `NativeManagedIdentityMustAgree`; assert missing native/managed identity/signal/
  exit fields => OriginalExitVerified false,359999 allowed,360000 rejected.
  Guardian exit must never satisfy target exit. Run F Coordinator RED.
- [ ] Implement scope-only observer issuance and independent native/managed facts;
  bind exact retained original/issuer/accepted proof. Run F Coordinator GREEN.
- [ ] Add `CompleteScheduledBundlePasses` from real validators with synthetic resource
  facts, not direct proof constructors: READY prelaunch9000, acquired500, BOUND1000,
  claim290000 flushed290001, send290002..290003, acceptance290003, enqueue290004,
  invoke290005, App FINAL290006/exit290007, guardian FINAL290008/exit290009,
  coordinator EXIT observed290010/FINAL290011, seals/posthash/final290020.
  Each row context/identity/reason/owner is exact; flush and retirement actual fake
  tasks complete before seals. Assert Passed and exact accepted exit reference.
- [ ] Theory remove each required milestone/seal, swap resource owner, mutate rows
  after collection, fake FINAL/EOF, unknown flush, guardian exit at360000, claim289999,
  REJECTED+COMPLETED, missing claim with downstream send => neverPassed. Missing
  evidence=>Unknown; contradiction=>Failed. Run F Evidence RED.
- [ ] Implement collectors/correlator and postmanifest proof. Preserve all three
  streams' source identity, causal order and <=64 total rows (not64 per producer).
  No fixed receipt-owner true flags. Remote exit proves quiescence only; unsuccessful
  effects/cleanup/flush cannot become success. Local final writer seals itself only
  after flush/retirement, not recursively before writing its FINAL.
- [ ] Add legitimate Early, ParentLost, manual/already-exited positiveNotExercised
  fixtures with affirmative evidence; missing CLAIM alone staysUnknown/Failed.
  READY proof retains prelaunch epoch; receipt projection cannot invent event time0.
- [ ] F Evidence + G + M GREEN; commit explicit files. Production provider acquisition
  remains gated; impossible-to-prove raw native facts are NOT accepted via mocks.

## R5 — PowerShell integration and input revocation

Files: CoordinatorPorts/InputAuthority, module/harness, PS tests and managed input
tests. Consumes R1–R4 types. No second coordinator owner loop in C#.

- [ ] Add managed input tests with prompt at1000, pending exit, revocation at1100:
  `Assert.False(Confirm(0,1101))` and no action. Repeat claim, cancellation, binding
  loss, unknown/faulted monitor and terminal transition. Prompt210000 accepted,
 210001 rejected;60000 boundary valid,60001 invalid; stale generation/step rejected.
- [ ] Run F InputAuthority RED; implement scope-owned revocation first, callback
  notification second. Throwing CancelPhone cannot escape fixed result or restore
  input. Do not equate absence of a claim row with fresh permission.
- [ ] Inspect revised fake harness then run P RED for typed entry: legacy flags-only/
  type-name/hashtable objects reject; valid synthetic composition completes. Replace
  old fixture ignoring origin/control with adapters that consume actual inputs.
- [ ] Implement typed port conversion and single PowerShell event owner. WaitNext
  awaits registered events/absolute deadlines, never pending port.GetResult. Check
  scope/stage/clock each completion. At cap freeze output and retain cleanup registry.
- [ ] Add P cases READY missing/10000/10001, assigned elapsed500, missing/late binding,
  duplicate invocation, thrown/lost assignment, foreign objects, changed postpins,
  pending assignment/exit/result fault/cancel failure and late cleanup. Assert launch
  count<=1, scope invalidated on every terminal path, no early prompt, no stale action.
- [ ] Source-inspect inert import/default helper; scoped traps cover launch/kill/CIM/
  build plus fixture receipt-writer/environment providers. Do not claim named-command
  traps intercept module-qualified/direct .NET/PInvoke universally. No production
  imports/factories; do not execute forbidden commands to test the trap.
- [ ] F InputAuthority + P + G + M GREEN. Commit explicit source/tests/evidence;
  helper/App remain unbuilt and unrun. C still not native/live acceptance.

## R6 — closure of existing review pass and portable handoff

- [ ] Map all8 findings to actual RED/GREEN tests, including original C missing cases.
  Reject completion if any finding only has a comment, fake success or unrun test.
- [ ] Run G, P and M serially on final source; record command/session/count/exit and
  no unexpected skips. No blanket re-run on infrastructure failure. Diff check and
  source/project inspection confirm no new wire/rights/default native calls.
- [ ] Self-check repaired range against original review and approved revision; this
  closes existing repair pass, not a second independent source review. Record any
  remaining blocker honestly; no completion by counting green tests alone.
- [ ] Update `docs/roadmap/2026-12-03-guardian-batch-c-repair.md` (new execution record),
  original review/implementation records, current-status and repository-recovery.
  Include rulings, open minors, source-only/native limits and exact recovery SHA.
- [ ] Stage explicit necessary files; ordinary commit/push existing dev branch;
  verify local SHA equals ls-remote and report dirty/unpushed state if any. Keep
  old artifacts/raw evidence/worktree; do not merge main or remove scratch records.

## Future command sheet — NOT executed during planning

Run serially in this worktree and verified ordinary host; use existing verified
absolute pwsh path if unavailable, never install. M/G build only Core/Tests.

```powershell
# M
dotnet test ./clients/windows/Talenro.Demo.Tests/Talenro.Demo.Tests.csproj --no-restore
# G
dotnet test ./clients/windows/Talenro.Demo.Tests/Talenro.Demo.Tests.csproj --no-restore --filter 'FullyQualifiedName~Guardian'
# F: replace ClassName with the exact test class named in the task
dotnet test ./clients/windows/Talenro.Demo.Tests/Talenro.Demo.Tests.csproj --no-restore --filter 'FullyQualifiedName~GuardianManifestTests'
# P: revised, inspected fake-only harness; existing managed Tests assembly required
pwsh -NoProfile -File ./clients/windows/tests/guardian-coordinator.tests.ps1
git diff --check
```

For every RED step: expected the named behavior assertion/missing new contract,
not a testhost/restore/tool failure. GREEN: exit0, explicit nonzero discovered/pass
counts,0 failures/unexpected skips. Preserve full output locally, commit sanitized
summary/portable fixtures only. Unexpected hang: stop for read-only inspection;
no force kill, increased timeout or unauthorized repeat. No RunApproved or App/helper
project command in this sheet. Tests that require real native behavior remain gated.

## Self-review and handoff

Spec3 binding/manifest =>R1; spec4 lifetime =>R2; spec5 timer/ACK =>R3, orchestration/
phone =>R5; spec6 evidence =>R4; spec7 coverage and gates =>R6. Shared contract names
and consumers checked against existing A/B source; proposed types explicitly new.
Canonical vectors, ownership roles, producer exit/flush distinction and negative
proof substitution are specified, not delegated to success booleans. No runtime
pin generation. Source-only safety holes remain blockers, not deferred native work.

One planned scoping detail: operation/queue capacity64 is a local bound, not a wire
change; receipt total64 retains existing correlator cap. Helper's synthetic artifact
profile is fixture-only; native packaging is not inferred. Full golden fixture is
prepared before serializer code using independent literal expected bytes/digest.
No source was changed or test executed while writing this checklist. Preserve
current-session implementation and existing one review-fix pass. Ask user to
confirm checklist and authorize source/mock execution (all tasks or named range).
