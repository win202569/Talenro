# Guardian phase2 batch B — adapter source/mock checkpoint

User explicitly approved B (Tasks2/3), not C/D, native builds or live operation.
Base4e12de6eb044b191d54e73a93803a3c7a7b7d620; same development worktree/branch.
No App/helper project edits/build/restore, real native calls, guardian/App launch,
installation, UAC/security change, retries or changed290/300/360s policy.

## Evidence so far — independent review pending

Ordinary host Administrator=False; existing managed assets; matching process0.
Baseline M once: session29088,497/497,0fail/skip,exit0. Default timeout unchanged.
TDD: nested handle text RED1; identity/ownership stubs RED4; clock RED5;
transport RED5 (after fixing missing declaration, not counting compile error);
bounded peer/receipt RED3. Corresponding scoped tests then green. Guardian122/122.
Pre-review full suite session63080 exit0,531/531,0fail/skip,15s.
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

## Remaining gates

Independent read-only batch review then one Important/Critical regression-fix pass.
Native peer/token/CIM/pins, handle adoption provenance, marshalling, pipe ACL/local
flags, cancellation settlement and durable flush remain NOT_VERIFIED. No actual
Windows gateway or runnable helper is composed. Later runner must use PrepareSend,
truthful Sent completion and current-time Bound handoff, cancel phone authority,
and correlate receipts; these belong to C/D and are not granted by B approval.
Ordinary App artifacts and all old raw observations/pins are unchanged.
