---
phase: 03-tpa
plan: 01
subsystem: networking
tags: [ZRoutedRpc, ZPackage, coroutine, tpa, state-machine, multiplayer]

# Dependency graph
requires:
  - phase: 02-local-commands
    provides: TeleportHelper.Teleport() and FeedbackHelper.Send/SendError used by RpcChannels client handlers
  - phase: 01-foundation
    provides: Plugin.Instance (MonoBehaviour for StartCoroutine), Plugin.Log, namespace/project structure
provides:
  - TpaManager static class with pending request dictionary and ExpireAfterDelay coroutine
  - RpcChannels static class with Register() and all 6 VE_Tpa channel handlers
  - SendTpaRequest/SendTpaAccept client-side helpers ready for CommandRouter wiring
affects: [03-tpa/03-02, CommandRouter.cs ZNet_Start_Patch]

# Tech tracking
tech-stack:
  added: []
  patterns:
    - ZRoutedRpc with ZPackage for cross-client server-routed RPC
    - Unity coroutine via Plugin.Instance.StartCoroutine for main-thread-safe expiry scheduling
    - Server-side player lookup via ZNet.instance.GetPeers() (never Player.GetAllPlayers())
    - ZDO-authoritative position read via ZDOMan.instance.GetZDO(peer.m_characterID).GetPosition()
    - Type-byte prefix in ZPackage for multiplexing VE_TpaNotify message types

key-files:
  created:
    - TpaManager.cs
    - RpcChannels.cs
  modified: []

key-decisions:
  - "ZNetPeer.m_uid used as TpaManager dictionary key (session-stable, sufficient for duplicate guard without cross-session identity)"
  - "Single VE_TpaNotify channel with type byte (0=error, 1=sent, 2=incoming, 3=accepted) rather than separate confirm/notify channels"
  - "Linear scan in TryConsumeByTarget is O(n) — acceptable for 2-10 player private servers"
  - "Expiry coroutine lives in TpaManager (pure state logic) but coroutine is started from RpcChannels (networking layer)"

patterns-established:
  - "Pattern: ZRoutedRpc handlers use (long sender, ZPackage pkg) signature — sender is the calling peer UID"
  - "Pattern: All server-side send helpers use SendNotifyError() private method for consistent error RPC format"
  - "Pattern: Never trust client-provided position — always read from ZDO at accept time"

requirements-completed: [TPA-01, TPA-02, TPA-03, TPA-04]

# Metrics
duration: 2min
completed: 2026-03-15
---

# Phase 3 Plan 01: TPA Engine Summary

**TpaManager (pending request state machine + expiry coroutine) and RpcChannels (6 ZRoutedRpc channels with server-side validation and PT-BR client feedback) delivering the complete cross-client TPA networking layer**

## Performance

- **Duration:** 2 min
- **Started:** 2026-03-15T20:09:51Z
- **Completed:** 2026-03-15T20:11:51Z
- **Tasks:** 2
- **Files modified:** 2

## Accomplishments

- TpaManager.cs: PendingRequest struct, Dictionary<long, PendingRequest> keyed by requester peer UID, 6 public methods (TryAddRequest, HasPendingFromRequester, TryConsumeByTarget, TryGetPending, Remove, Clear) and ExpireAfterDelay IEnumerator coroutine that notifies both parties via VE_TpaExpireRequester/VE_TpaExpireTarget after 60 seconds
- RpcChannels.cs: Register() wiring 6 VE_Tpa ZRoutedRpc channels, server-side request handler with partial case-insensitive player lookup (ZNet.instance.GetPeers()), self-TPA guard, duplicate guard, and expiry coroutine launch
- RpcChannels.cs: Server-side accept handler reading target position from ZDO (ZDOMan.instance.GetZDO), null-checking all peers for disconnect safety, then sending VE_TpaExecute to requester
- RpcChannels.cs: 4 client-side handlers (TpaNotify type-dispatch, TpaExecute calling TeleportHelper, TpaExpireRequester/Target with PT-BR messages)

## Task Commits

Each task was committed atomically:

1. **Task 1: Create TpaManager with pending request state and expiry coroutine** - `98c40a2` (feat)
2. **Task 2: Create RpcChannels with ZRoutedRpc registration and all 6 handler methods** - `2fafb95` (feat)

**Plan metadata:** (docs commit below)

## Files Created/Modified

- `TpaManager.cs` - Pending TPA request state machine: PendingRequest struct, dictionary keyed by requester peer UID, 6 public CRUD methods, ExpireAfterDelay coroutine
- `RpcChannels.cs` - ZRoutedRpc networking layer: Register() for 6 channels, server-side request/accept handlers with full validation, 4 client-side notification handlers

## Decisions Made

- Used ZNetPeer.m_uid as dictionary key (not GetPlayerID()) — m_uid is session-stable and accessible server-side without ZDO lookup; sufficient for duplicate-request detection within a session
- Single VE_TpaNotify channel with type byte multiplexing rather than multiple channels — simpler handler, unambiguous payloads, consistent with plan spec
- TryConsumeByTarget uses linear scan O(n) — explicitly acceptable for 2-10 player private servers per research
- ExpireAfterDelay is a public static IEnumerator on TpaManager (not RpcChannels) so the state layer owns expiry logic; RpcChannels only calls StartCoroutine

## Deviations from Plan

None - plan executed exactly as written.

## Issues Encountered

Build environment: The `dotnet build` command fails with 55+ errors on all project files due to missing game DLL references (BepInEx, UnityEngine, assembly_valheim) — this is a pre-existing environment constraint confirmed by stashing new files and reproducing the same errors. The game assemblies are only available when the project is built inside the Valheim game directory. The new code is syntactically correct and follows the same patterns as all existing project files.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness

- TpaManager.cs and RpcChannels.cs are complete and ready for Plan 02 wiring
- Plan 02 must: add `RpcChannels.Register()` call to `ZNet_Start_Patch.Postfix()` in CommandRouter.cs, and add `case "tpa"` and `case "tpaccept"` to `CommandRouter.Dispatch()`
- No blockers for Plan 02 execution

---
*Phase: 03-tpa*
*Completed: 2026-03-15*

## Self-Check: PASSED

- FOUND: TpaManager.cs
- FOUND: RpcChannels.cs
- FOUND: .planning/phases/03-tpa/03-01-SUMMARY.md
- FOUND: commit 98c40a2 (Task 1)
- FOUND: commit 2fafb95 (Task 2)
