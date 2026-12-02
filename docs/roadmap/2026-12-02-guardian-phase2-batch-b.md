# Guardian phase2 batch B — adapter source/mock checkpoint

User explicitly approved B (Tasks2/3), not C/D, native builds or live operation.
Base4e12de6eb044b191d54e73a93803a3c7a7b7d620; same development worktree/branch.
No App/helper project edits/build/restore, real native calls, guardian/App launch,
installation, UAC/security change, retries or changed290/300/360s policy.

## Verification and independent review

Ordinary host Administrator=False; existing managed assets; matching process0.
Baseline M once: session29088,497/497,0fail/skip,exit0. Default timeout unchanged.
TDD: nested handle text RED1; identity/ownership stubs RED4; clock RED5;
transport RED5 (after fixing missing declaration, not counting compile error);
bounded peer/receipt RED3. Corresponding scoped tests then green. Guardian122/122.
Pre-review full suite session63080 exit0,531/531,0fail/skip,15s.
Independent read-only review covered4e12de6e..4ba838fa. No native tests or edits
were performed by the reviewer. Eight Important findings entered one regression
fix pass; two originally Minor findings were promoted by effect (Unknown must
not become Failed; raw gateway exception text must not escape).
Regression group RED14/15, then GREEN; raw-error RED1->GREEN; additional final
clock-read cancellation RED1->GREEN. Final scoped139/139,0fail/skip.
Intermediate full547/547 (session32033) passed before the final cancellation case;
final full548/548,0fail/skip,exit0,14s (session12478). No second review was run.

### Review fixes

1. Link caller cancellation before waiter registration; reject a completed waiter,
   recheck deadline and token before submission, including cancellation inside
   the final clock sample. A genuinely submitted operation still owns its buffers.
2. One effective send deadline, capped at300000, is used at physical start,
   completion and wrapper publication; late physical submission count is zero.
3. Session failure and read/write result publication share a lock; a pending
   operation completing after terminal failure yields no authorized value.
4. Remove public synchronous VerifiedPeer issuance. Wrong peer/creation/token/
   exact-command cases now traverse the connected probe, deadline and once gate.
5. Transfer is bound to independent expected App/guardian identities. Another
   legitimate guardian cannot substitute. Retained facts do not invent a pipe PID.
6. Fixed producer/event matrix: observer-only EXIT, App-only UI events, guardian
   request/send events. Completed EXIT requires dead retained identity shape;
   FAILED/UNKNOWN cannot claim an exit code or verified exit. Schema-valid rows
   are not native exit proof; actual signal/code acquisition remains C/native.
7. Check frame count before copying, limiting owned transport allocation to4096.
8. Null resources are rejected before lease issuance; bad accept consumes attempt.
9. Expose IHandleTransfer and preserve Unknown on uncertain duplication, no retry.
10. Remove raw inner exceptions from public pipe-settlement errors.

### Deferred minors / coverage limits

- Accept is conservative at exactly10000ms (rejects); planned handshake boundary
  is inclusive. Must reconcile before native integration; no deadline is widened.
- Adoption fake does not model handle-table ownership generations. It proves only
  that rejection without a lease does not dispose anything, not native provenance.
- Gateways/waiter must return promptly to their first async suspension; a blocked
  synchronous submission is not covered by task cancellation. Unknown does not
  prove late accept/receipt cleanup or all operations settled. More explicit
  settlement evidence/contract tests remain before native integration.
- Dedicated partial-write/no-retry, first-invalid-peer/no-reaccept and late-accept
  disposition regressions remain. Existing partial-read/duplicate-accept/late-write
  tests must not be described as equivalent coverage.
Static source scan finds no P/Invoke, process launch/kill or raw CloseHandle calls.
These are injected-gateway implementations, NOT native resource validation.

## Delivery and rulings

- Reference AdapterValue<T> boxes preserve valid scalar zero versus missing=null;
  retain A result compatibility. Cost: future C must use the wrapper signatures.
- Redact ControlProgress's numeric token even through nested AdapterResult text;
  A's two deferred integration items (redaction/scalar representation) addressed.
- Task2 bounded peer verification shares Task3 deadline/resource-lifetime plumbing;
  build/test these together before one checkpoint instead of a misleading separate
  Task2 completion. Cost: broader review diff; scoped and full suites both required.
- Gateways are explicit, no default OS composition or finalizers. ProcessLease and
  PipeLease constructors remain internal. Fake disposal cannot reach a native call.
  Adoption gateway must establish original assignment ownership BEFORE returning an
  owning lease; unverified numeric failure must never wrap/close the foreign value.
  Cost: native implementation remains a mandatory later proof, not satisfied here.
- Receipt events/outcomes use fixed allowlists and per-event evidence restrictions;
  writer must prove exclusive/append-only validated root ownership. No secrets/raw
  frames/remote-handle fields exist. Actual file ACL/path/flush proof remains native.
- Continue PowerShell bookkeeping, no Bash helpers/install. Keep plan scratch/raw
  records for remaining batches; committed report is portable recovery authority.
- Checkpoint push only: no main merge/PR or worktree cleanup.

## Remaining gates and final rulings

One independent batch review and one regression-fix pass completed; verification
is managed/source-only, not a new native acceptance claim.
Native peer/token/CIM/pins, handle adoption provenance, marshalling, pipe ACL/local
flags, cancellation settlement and durable flush remain NOT_VERIFIED. No actual
Windows gateway or runnable helper is composed. Later runner must use PrepareSend,
truthful Sent completion and current-time Bound handoff, cancel phone authority,
and correlate receipts; these belong to C/D and are not granted by B approval.
Ordinary App artifacts and all old raw observations/pins are unchanged.
Batch B source/mock handoff is complete; four deferred items above must be tracked
before native integration. B is not a native gateway compatibility approval.

The review explicitly declined three groups; all remain mandatory future gates:

1. Native identity/transfer: connected PID, retained object/access, token/user/
   session/elevation, native/CIM creation, source/artifact/launcher/path/reparse,
   DuplicateHandle marshalling and assignment ownership. Ruling: no native trust
   from mock snapshots; cost if ignored is wrong-process/foreign-handle authority.
2. Native I/O/time/persistence: local/first-instance/ACL flags, overlapped lifetime,
   kernel cancellation settlement, SDK compatibility, real clock/suspension and
   durable exclusive files/flush. Ruling: retain NOT_VERIFIED; cost if ignored is
   late effects, freed pending memory, or false durable/deadline evidence.
3. C/D/live: launch/T0/ACK orchestration, independent timer, phone cancellation,
   UI/modal/window lifecycle, original exit acquisition/correlation, secret erasure,
   dormant/isolation/build/pins and real runs. Ruling: B does not authorize these;
   cost if ignored is stale input/close authority or falsely accepted artifacts.
