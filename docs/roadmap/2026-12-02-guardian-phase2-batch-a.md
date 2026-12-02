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

Scoped Guardian tests76/76, full suite485/485 (session58363), exit0,0 skips.
`git diff --check` clean. Independent review pending at this source checkpoint.

## Delivered boundary

ControlEnvelopeV2 and ControlProtocol enforce canonical fields,4096 bound,
strict UTF8/HMAC/domain/version/direction and stage-specific absence. Separate
control/application keys required by caller; cross-codec rejection tested even
with the same test key. No key/challenge/handle is emitted by summary ToString.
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
