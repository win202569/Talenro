# Guardian phase2 batch A — pure protocol checkpoint

User asked to continue the recommended batch A on2026-12-02. Base267c115a.
Scope: pure control-v2 codec, directional handshake/session state and managed
simulations. No App/helper project changes, native handle/pipe calls, restore,
App/helper build or launch. B/C/D are NOT authorized by this checkpoint.

## Verification

Read-only ordinary host preflight: Administrator=False, existing test assets,
zero matching dotnet/testhost/App/helper processes. Worktree clean, existing
codex/c12-b01-task9-coordinator linked branch, not a submodule.
Baseline once: `dotnet test ./clients/windows/Talenro.Demo.Tests/Talenro.Demo.Tests.csproj --no-restore`
session9181 exit0,467 passed/0 failed/0 skipped; default timeout unchanged.

Control codec6 tests RED->GREEN; handshake9 tests RED->GREEN; independent READY
wire vector built separately with PowerShell BitConverter/UTF8/HMAC, stored as
literal, not generated using ControlProtocol.Encode. Existing app-v1 vector stays.
Observer-loss fixture RED1 (Deadline vs ParentLost) then corrected; pre290 Early
and ParentLost now preserve real state-selected wire reason and NOT_EXERCISED
scheduled coverage. This closes phase1's deferred fixture-coverage item.

Pre-review scoped Guardian tests76/76, full485/485 (session58363), exit0,0 skips.
Independent read-only review covered267c115a..c25c6583. Three Important findings
were reproduced and fixed in one TDD pass; two Minor findings are deferred below.
Final scoped88/88; full497/497 (session40468), exit0,0 skips,17s reported test time.
Final command is M with console verbosity=quiet only; no timeout/policy change.
`git diff --check` clean. Fixes verified by regression tests, not a second review.

## Independent review disposition

1. Assigned tuple retained prelaunch T0=0. RED2->GREEN2: assigned control and
   application handshake now require positive T0. READY sentinel remains zero.
2. Bound handoff omitted current time. RED4/5->GREEN5: immutable CompletedMs plus
   current elapsedMs must be monotonic, not before completion, and<=10000ms.
   Cases10000/10001/360000/500/999 cover boundary, expiry and backward handoff.
   The truncated first RED tool output was not evidence; scoped RED was observed
   again (exit1,4fail/1pass) before the implementation. Baseline was not rerun.
3. ACK evidence checked after physical sending. RED4/5->GREEN5: PrepareSend checks
   exact tuple, stage, directional sequence, time and adoption/binding BEFORE
   releasing bytes. One pending exact packet, one completion; no unprepared,
   duplicate, changed or backward completion. Two-ended mock verifies ACK2/3
   cannot be issued before required evidence. Sent still means physical completion.

Deferred minors (must resolve before native integration depends on these APIs):
- ControlProgress's generated ToString exposes its numeric handle, including via
  nested AdapterResult. No logging occurs in A; do not log this result. Add redaction
  and a regression before B receipts/logging use it.
- AdapterResult<T> is class-constrained although future ports return scalar values.
  Before B, refine scalar-result representation without conflating absent evidence
  with a valid zero. Current A consumers are reference types only.

## Delivered boundary

ControlEnvelopeV2 and ControlProtocol enforce canonical fields,4096 bound,
strict UTF8/HMAC/domain/version/direction and stage-specific absence. Separate
control/application keys required by caller; cross-codec rejection tested even
with the same test key. ControlEnvelopeV2 and BoundSession have redacted ToString;
this does NOT cover ControlProgress (see deferred minor).
Handshake validates local full-send and remote receive progression, pins identity/
policy/challenges, and returns immutable BoundSession only after binding completes.
Control session provides one launch claim, one adoption intent, requires adoption
evidence before ACK2, and app bound evidence before guardian ACK3. Missing control
ACK3 keeps guardian armed but gives coordinator no prompt or relaunch authority.

## Implementation rulings and risk

- Use PowerShell/apply_patch instead of Bash-only ledger helpers; manual ledger
  verification replaces shell automation, no tools installed.
- Handle values are positive signed64 tokens only; reject pseudo-handle values.
  This is not OS ownership/access proof; native validation still belongs to B.
- Add Sent alongside planned Receive to track local full-send completion, not
  intent. A native adapter reporting intent as completion would invalidate evidence.
- RecordAdoption/RecordAppBound separate pure state from native effects. A performs
  no adoption; batch B must obtain real evidence before passing these event seams.
- Review only this batch's267c115a..checkpoint diff; legacy/native/UI behavior is
  outside this change and cannot gain acceptance from this mock suite.

## Recovery

Read [execution checklist](../superpowers/plans/2026-11-16-windows-guardian-phase2-execution-checklist.md)
and [contracts](../superpowers/plans/2026-11-16-windows-guardian-phase2-adapter-contracts.md).
Source links exist only in Tests. Lease implementations and unrelated future port
declarations intentionally deferred to B; no native finalizer or resource created.
Next gate after review/fixes: separate batch B approval. Preserve all old artifacts,
pins/receipts and290/300/360s deadlines. No native compatibility/live result claimed.

## Final rulings and remaining evidence boundaries

The independent reviewer declined native/live judgments. Each remains a later gate,
not an implied pass from the497 managed tests:

1. Native token/CIM/hash/path provenance and local self-identity: keep NOT_VERIFIED
   until real adapter verification; cost if treated as passed is binding the wrong process.
2. Fresh independent keys and connected-instance authentication: caller obligation
   deferred to B/C; cost is replay/cross-channel trust if generation is wrong.
3. Duplicate-handle access, ownership, reuse and cleanup: defer to B; cost is leaking
   a handle or closing an unrelated reused handle. Pure tokens establish no ownership.
4. Real monotonic conversion and actual send completion: defer to B; A checks supplied
   elapsed values only. Cost is a false deadline/completion claim if adapters lie.
5. Real pipe cancellation, buffer lifetime and durable receipts: defer to B; cost is
   a late write or incomplete evidence despite a completed managed waiter.
6. Runner scheduling, phone cancellation, relaunch and real lost ACK: defer to C;
   cost is stale authority or missed close timing. A loss tests are mocks only.
7. App activation, inherited environment, project imports and original UI window:
   defer to D; cost is unintended activation or closing the wrong window.
8. Native/helper/App compilation, binary pins, live close/exit and acceptance:
   separate future approvals; cost is shipping an untested native artifact.

Ruling: retain this multi-batch plan's scratch ledger and all original records
because B/C/D remain pending; portable recovery relies on this committed report,
not ignored scratch. Cost is stale scratch unless future work uses committed status.
Ruling: standing repository instruction selects checkpoint push, not merge/PR or
worktree deletion; preserve the branch/worktree for B. Cost is development-only
availability: another computer must fetch this branch, not assume main contains it.
