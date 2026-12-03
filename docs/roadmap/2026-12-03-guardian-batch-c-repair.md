# Batch C repair — R1–R2 execution record

2026-12-03 user approved R1–R2 source/managed mock work only, current-session method,
necessary commit/push. R3–R6 not approved; original C remains unaccepted. No App/helper
build/restore/run, guardian launch, native composition, pin/security changes.

Basef82b342e; ordinary host false-admin, relevant processes0. Fresh baseline592/592
exit0,18s,session37554. Source links reviewed, Core-only ProjectReference.

## R1 evidence

Independent PowerShell reference encoder froze synthetic manifest hex/digest before
production serialization. Missing-contract RED then12 manifest GREEN. Invocation
missing-contract RED then13 GREEN; synchronous xUnit overload fixture error corrected
without claiming production RED. Closed-pipe/repeated-handshake assertions RED2,
then guarded; all Guardian210/210 GREEN. Full R1 M619/619,0fail/skip,exit0,
session50031. R1 source checkpoint a6e87670.
Manifest policy is SyntheticOnly and never live-eligible. Key/identity owner references
are not native security proof. Old coordinator/runner are not yet wired to these APIs.

## R2 evidence (source/mock scope complete)

Registered operation/context/resource tickets now separate public Result from
Retired and ResourcesSettled. Limits are64 outstanding operations and64 queued
completions, fail-closed on overflow; no default completed cleanup task. Effect
deadlines cannot exceed300000, evidence cannot exceed360000. Missing child proof
quarantines resources instead of forcing disposal. Public result fault, deadline or
cancellation alone does not retire an active callback or inner operation.

BoundedPort reserves an independent lifetime join before starting waiter/action;
actual action, waiter, cancellation, discard and source disposal finish before the
join completes. This is not derived from optional AdapterResult.Settlement. Local
pipe, peer verification and receipt adapters expose explicit Registered interfaces;
legacy overloads remain for A/B only. Foreign/unlisted resource use is rejected.
InvocationScope disposal revokes binding then defers key disposal until users retire.

Missing-contract RED cycles progressed10/15/18 focused GREEN; peer/receipt35 GREEN.
Legacy optional-settlement-as-owner assertion RED1, then Operation22/22 GREEN and
all Guardian233/233 GREEN,0fail/skip,exit0. These are fake-resource results, not
native identity, kernel cancellation or real time guarantees.

Full M session27800 ended0,642/642,0fail/skip,3m53s. Additional scope-retirement authority test was
mistakenly submitted in session94601 before27800 ended. It exited1 on MSB3027/3021:
the running testhost held the test DLL. Its assertion did NOT run, so this is not
functional RED evidence. No process was killed; no additional test submitted while
reconciling. Preserve both logs; do not relabel this run as success or erase the
execution error. After27800 ended and old process absence was checked, isolated
session61699 confirmed actual assertion RED: Session.Active remained true after
direct registry retirement. ReleaseSessions now marks its scope failed and revokes
the session before erasing keys. Final G234/234,0fail/skip,exit0,session89066.
Final full-suite verification of this additional fix: M643/643,0fail/skip,exit0,
2m12s,session56546. Final G234/234 includes23 Operation cases plus the registered
receipt regression. No source changes followed those final runs. git diff --check
passed. Managed Core/Tests compiled; App/helper were not built or restored. Existing
isolation tests evaluated only project properties/Validate* targets, not native builds.

Portable reproduction (after separately preparing dependencies): from repository
root run `dotnet test ./clients/windows/Talenro.Demo.Tests/Talenro.Demo.Tests.csproj --no-restore`.
Focused filter is `FullyQualifiedName~GuardianOperationTests`; Guardian regression
filter is `FullyQualifiedName~Guardian`. Run serially, record exit and actual counts;
if a session remains running, inspect it rather than starting another. Raw logs are
preserved locally under ignored `.superpowers/sdd/2026-12-03-guardian-batch-c-revision-checklist/`;
portable source, tests, literal JSON fixtures, reference encoder and this evidence
summary are committed. Raw logs/caches/real process records are not required to rebuild
the synthetic fixtures and are not exported to the remote repository.

## Rulings and costs

- PowerShell/manual ledger in existing worktree, no Bash/setup/install: respects host,
  with manual bookkeeping risk; raw records preserved.
- Continue existing review repair pass, no second source review; R3–R6 blockers stay open.
- Synthetic source/launcher fixture locations derive from candidate/helper roots;
  this is NOT a production path policy. Future native profile needs reviewed paths.
- Internal launch-result registration/capture-origin methods pin object provenance;
  R5's trusted registered adapter must call them, never expose issuer to UI input.
- VerifiedPeer retains connected/retained references; old unbound test constructor
  cannot authorize R1 readiness. Wrong association would authorize foreign evidence.
- Helper project links common SessionBinding and Operations for adapter dependencies;
  no coordinator authority linkage, and helper was not built.
- Registered method names avoid ambiguous default-token overloads while preserving
  existing A/B signatures. R3/R5 must require these interfaces; legacy composition
  is still unaccepted. Arbitrary delegates cannot prove absence of hidden children;
  trusted adapters must register before submission or report unsupported lifetime.
- Hold all registered resources until all users retire: conservative over-retention,
  not early per-resource release. Unproved lifetime quarantines resources even past
  the observation cap. No forced disposal, close, kill or retry.
- Scope key/session lifetime is implicitly owned; explicit disposal revokes first,
  asynchronous retirement follows. Callers must observe ResourcesSettled rather
  than interpreting Dispose return as cleanup proof. R5 composition remains gated.
- User explicitly requested ordinary dev-branch checkpoint push: no branch-choice
  menu, PR, main merge, worktree deletion or artifact replacement.

## Remaining scope and deferred minors

R1–R2 source/mock work is complete, not full C acceptance or closure of all original
review findings. R3 bound runner/independent ACK, R4 evidence provenance, R5 coordinator/
phone cancellation and R6 integrated repair handoff still need approval. Current old
runner/PowerShell interfaces are not wired to the new contracts and remain unaccepted.
One registry is issued through the internal scope factory with its explicit test
clock; R3/R5 must supply the validated origin-bound clock and registered composition,
not arbitrary caller policy/clock/delegates. No native timing/identity/cleanup claim.

Deferred minors unchanged: C allowlisted stage-specific error codes; B split
acceptor/resource test fixtures. No second final source review performed. Do not use
new sources to enable a real observation or replace prior artifact acceptance.
All exact binding/safety gates and290/300/360s requirements remain unchanged. No
force kill, application/helper/guardian launch, environment/security change, main
merge or PR. Old artifacts and raw records retained. This is a development-branch
checkpoint; continue from the latest pushed branch HEAD, not main.
