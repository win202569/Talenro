# Batch B four-item follow-up — source/mock evidence

## Final follow-up disposition — 2026-12-02

User explicitly authorized termination of ONLY the stalled managed test tree and
continuation of the existing review fix pass. Fresh CIM matched PID, parent,
creation instant and command lines; retained Process objects had matching start
times. Terminated12708(testhost),19072(vstest),6212(dotnet test) and its child
11028(conhost), confirming each exit; subsequent matching inventory empty.
Original session83641 ended exit1, not a passing test run. No other process touched.

The same one-pass review repair is now complete (no second independent review):
- CancellationOwner retains the one cancellation invocation and forwards caller
  cancellation without linking an independently cancelling source. All settlement
  callers join that same task. Late accept cleanup waits for callback retirement.
- Test-only generation ticket now binds its exact issuing table in addition to
  value/generation/identity; a foreign genuine colliding ticket is rejected.
- Final handoff checks cancellation and waiter completion after its clock sample;
  rejected results retain cleanup evidence and cannot grant a lease or retry.

Test coordination ruling: bound the new synthetic callback hold and test waits to
5s, with finally-release. This shortens previously unbounded test waits, does not
increase runner timeouts or alter simulated production290/300/360s deadlines.
Cost: an unusually slow test host can fail the fixture; it cannot convert a failure
into acceptance. No application timer, native worker or new runtime retry added.
RED: five focused cases failed. Caller-cancellation case failed on callback-release
timeout, NOT a direct observation of premature AllSettled; this also reproduces the
blocking coordination symptom. Deadline case observed premature disposal (1 vs0).
Foreign-ticket and both handoff cases observed unauthorized non-null leases.
GREEN: same five cases5/5,exit0; full managed suite575/575,0fail/skip,exit0,15s.
Full command: dotnet test ./clients/windows/Talenro.Demo.Tests/Talenro.Demo.Tests.csproj
--no-restore --logger 'console;verbosity=quiet'. Session95326 completed normally.
No App/helper build, guardian/App launch, native gateway execution or security
setting change. Exact identity and290/300/360s remain; native/live still unverified.
One Minor remains deferred: distinct acceptor/returned-resource fixtures. Prior
native-ownership/responsiveness/pipe/App/live non-judgments remain future gates.
Preserve existing worktree and multi-stage ledger: C/D are still unapproved.
The historical unfinished status below describes e9c13322, not this final fix.

Explicit user approval covers the four deferred B items only. Basef3a4ba21,
existing codex/c12-b01-task9-coordinator worktree, clean at start. No App/helper
build/restore, native gateway invocation, guardian/App launch, install or security
change. Keep exact identity and290/300/360s; C/D remain unapproved.

## Scope and verification

Ordinary host Administrator=False; assets present; matching process0.
Baseline M once session52923 exit0,548/548,0fail/skip,24s,default timeout unchanged.

1. Inclusive accept:9999/10000/10001 completion and10000/10001 start fixtures.
   RED2/5->GREEN; first invalid integer millisecond is10001, no origin renewal.
   Only handshake accept opts in;300000/360000 stay exclusive. Existing strict
   send/clock tests pass. This does not grant late READY/BOUND in later orchestration.
2. Test-only recipient table pins value+assignment+generation+identity. Original
   adoption/disposal, duplicate attempt, same-number replacement before/after
   adoption and substituted arguments run through real HandleAdoption. Not proof
   that a native gateway can obtain an OS ownership generation.
3. Per-operation Settlement task distinguishes operation/waiter/cancellation/
   cleanup completion, including observed completion time. It stays pending when
   a dependency has not actually settled; cleanup failure is explicit. Late accept
   cleanup awaits PipeLease.Settled; late receipt flush never returns a stamp.
   RED3 cleanup-evidence cases, RED1 faulted waiter, RED3 completion-time cases,
   all GREEN. Result status/value never changes when settlement later completes.
4. Partial write0/7 bytes consumes the attempt, no remainder/retry; invalid first
   connected peer prevents reaccept; late accept disposes only its returned lease,
   cleanup success/failure reported and never retries.

Coverage-only cases initially passed existing code. Negative controls temporarily
changed production argument forwarding, partial-write validation and accept-once
guard:5/9 failed as expected. All three mutations restored immediately, including
original formatting. These are mutation evidence, not invented missing-feature RED.
Final scoped before review161/161. Full suite and independent review recorded below.

Full managed suite after restoring negative controls:570/570,0fail/skip,exit0,
14s test duration. Original command output recovered read-only from this chat
after output truncation; no repeat run. Independent review pending.

## Rulings and interface obligations

- Continue PowerShell/manual ledger and existing worktree; no Bash/setup installs.
  Cost: manual records must be checked; repository report is recovery authority.
- Use integer-millisecond inclusive handshake only, wake at first invalid sample;
  no300/360 cap extension. Cost if wrong: a boundary false accept/reject.
- Add optional per-operation settlement evidence to AdapterResult; absence/pending
  is NOT settled. AllSettled is local operation/resource retirement only, NOT pipe
  ownership release after successful handoff, durable receipt/exit proof, or live
  acceptance. WithinObservationCap separately requires completed<360000.
  Cost if consumers confuse these: false finalization despite failed/late effects.
- Gateways and deadline waiters MUST return promptly to first async suspension.
  A synchronously blocked call cannot be forcibly interrupted by this wrapper.
  Controlled tests release a simulated blocked gateway/waiter after the fake clock
  reaches360000: no authorized result/new effect and no premature disposal. No
  sleep, real target, retry or force kill. Native compliance still requires later
  proof; cost if violated: missed wall-clock bound, UNKNOWN/failed acceptance.
- Keep generation table in tests and original records intact. No invented native
  generation API, rights expansion or production finalizer. Cost if model is
  mistaken for OS evidence: foreign numeric handle could be adopted/closed.
- Preserve branch/worktree and checkpoint push only, not merge/PR/cleanup. Later
  stages must use the development branch and separately obtain authorization.

## Independent review and unfinished fix pass

Read-only review of f3a4ba21..8bbd7900 found four Important issues:
1. Repeated CancelAsync on a linked source does not necessarily join an already
   running caller-triggered cancellation callback; settlement can be premature.
2. Late accept disposal precedes cancellation callback retirement.
3. Generation-model tickets do not bind their issuing table/exact entry.
4. Handoff can miss waiter failure or cancellation during the final clock read.
All four accepted for one regression-driven fix pass, not yet fixed.
Minor deferred: separate acceptor and returned resource fixtures to independently
observe which object is disposed.
Declined-to-judge ruling: native handle ownership, gateway responsiveness, real
pipe cancellation, App/helper behavior and live acceptance remain unverified;
source/mock claims only. Cost of assuming otherwise: unsafe ownership or missed
deadlines. Later stages require separate approval and native evidence.

Five regression cases added. Original focused test session83641 has not returned;
only ForeignGenuineTicketCannotAdoptCollidingRecipientEntry failure is confirmed.
No complete new test count or exit code;570/570 applies ONLY to8bbd7900, not this
unfinished regression checkpoint. No implementation fix or re-review performed.
Read-only CIM confirms original test parent6212, vstest19072, testhost12708 at the
time of observation (2026-12-02); never reuse these PIDs without fresh identity
verification. No retry, timeout increase, dump or forced termination.
Resume by reconciling/ending that exact session with explicit approval before
rerunning. Investigate controlled callback-test coordination; do not assume the
unreturned run proves a particular production deadlock. Then finish RED/GREEN for
all four findings and full managed suite; no second independent review.
Save as unfinished development checkpoint only, never acceptance/main merge.
