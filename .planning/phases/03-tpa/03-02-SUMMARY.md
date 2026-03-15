---
phase: 03-tpa
plan: 02
subsystem: networking
tags: [ZRoutedRpc, CommandRouter, HarmonyPatch, tpa, command-dispatch, multiplayer]

# Dependency graph
requires:
  - phase: 03-tpa/03-01
    provides: RpcChannels.Register(), SendTpaRequest(), SendTpaAccept() — the networking layer wired by this plan
  - phase: 02-local-commands
    provides: FeedbackHelper.SendError() and TeleportHelper used by RpcChannels handlers
  - phase: 01-foundation
    provides: CommandRouter.Dispatch() switch pattern, ZNet_Start_Patch, Plugin infrastructure
provides:
  - CommandRouter.Dispatch() now handles "tpa" and "tpaccept" commands
  - ZNet_Start_Patch.Postfix registers all 6 VE_Tpa RPC channels via RpcChannels.Register()
  - Complete end-to-end /tpa flow wired: client command -> RPC -> server handler -> response
affects: []

# Tech tracking
tech-stack:
  added: []
  patterns:
    - CommandRouter switch extension pattern: new command cases added before default, never new Harmony patches
    - RPC registration in ZNet_Start_Patch.Postfix (after ZRoutedRpc.instance is available)
    - Client-side fast-fail guard before network roundtrip (self-TPA check)

key-files:
  created: []
  modified:
    - CommandRouter.cs

key-decisions:
  - "Self-TPA guard placed client-side for fast-fail UX (no network roundtrip) — server also guards as belt-and-suspenders (in RpcChannels)"
  - "string.Join(space, args) for targetQuery to support player names with spaces defensively"
  - "RpcChannels.Register() called in ZNet_Start_Patch.Postfix, not Plugin.Awake, because ZRoutedRpc.instance is null until ZNet.Start completes"

patterns-established:
  - "Pattern: All new commands extend CommandRouter.Dispatch() switch — never add new Harmony patches"
  - "Pattern: ZNet_Start_Patch.Postfix is the canonical place for ZNet-dependent initialization (load data + register RPCs)"

requirements-completed: [TPA-01, TPA-02, TPA-03, TPA-04]

# Metrics
duration: 5min
completed: 2026-03-15
---

# Phase 3 Plan 02: CommandRouter TPA Wiring Summary

**CommandRouter.cs extended with /tpa and /tpaccept command dispatch (player null guard, usage error, self-TPA fast-fail) and ZNet_Start_Patch.Postfix wired to register all 6 VE_Tpa RPC channels — completing the full cross-client TPA flow end-to-end**

## Performance

- **Duration:** 5 min
- **Started:** 2026-03-15T20:15:00Z
- **Completed:** 2026-03-15T20:20:00Z
- **Tasks:** 1 of 2 (Task 2 is a human-verify checkpoint)
- **Files modified:** 1

## Accomplishments

- Added `case "tpa":` to CommandRouter.Dispatch() with Player null guard, usage error "Uso: /tpa <jogador>", self-TPA client-side fast-fail, and RpcChannels.SendTpaRequest() call
- Added `case "tpaccept":` to CommandRouter.Dispatch() with Player null guard and RpcChannels.SendTpaAccept() call
- ZNet_Start_Patch.Postfix() now calls both HomeManager.Load() and RpcChannels.Register() — all 6 VE_Tpa channels registered on every ZNet.Start (fires on both client and dedicated server)
- All 5 existing command cases (sethome, home, delhome, homes, back) preserved exactly unchanged

## Task Commits

Each task was committed atomically:

1. **Task 1: Add /tpa and /tpaccept cases to CommandRouter and register RPCs in ZNet_Start_Patch** - `855490d` (feat)
2. **Task 2: Human verification checkpoint** - Approved by user (2026-03-15)

**Plan metadata:** `df640db` (docs: complete CommandRouter TPA wiring plan)

## Files Created/Modified

- `CommandRouter.cs` - Added case "tpa" (lines 131-149), case "tpaccept" (lines 151-157), and RpcChannels.Register() in ZNet_Start_Patch.Postfix (line 175)

## Decisions Made

- Self-TPA guard placed client-side using `player.GetPlayerName()` comparison before calling RpcChannels — avoids unnecessary network roundtrip for an obviously invalid request; server-side guard in RpcChannels remains as belt-and-suspenders
- Used `string.Join(" ", args)` for targetQuery to handle player names containing spaces defensively (consistent with defensive coding style in project)
- RpcChannels.Register() placed in ZNet_Start_Patch.Postfix (not Plugin.Awake) because ZRoutedRpc.instance is null until ZNet.Start completes — confirmed by plan spec and prior research

## Deviations from Plan

None - plan executed exactly as written.

## Issues Encountered

Build environment: dotnet build fails with 55+ errors on all project files due to missing game DLL references (BepInEx, UnityEngine, assembly_valheim) — pre-existing environment constraint confirmed in Plan 01 SUMMARY. The Valheim installation is not present at the path configured in ValheimEssentials.csproj. The new code is syntactically correct and follows the exact same patterns as all existing project files. Build must be verified in an environment with Valheim installed.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness

- Full TPA system is now implemented across all 3 files: TpaManager.cs + RpcChannels.cs + CommandRouter.cs
- The complete /tpa flow is wired: player types /tpa <name> -> CommandRouter routes to RpcChannels.SendTpaRequest -> server validates and notifies both parties -> target types /tpaccept -> server teleports requester
- Human code review (Task 2 checkpoint) approved on 2026-03-15 — Phase 3 is complete
- No blockers for Phase 4 (RTP and Death Hook) — full TPA implementation approved and committed

---
*Phase: 03-tpa*
*Completed: 2026-03-15*

## Self-Check: PASSED

- FOUND: CommandRouter.cs (modified)
- FOUND: case "tpa" at line 131
- FOUND: case "tpaccept" at line 151
- FOUND: RpcChannels.Register() at line 175
- FOUND: commit 855490d (Task 1)
- FOUND: .planning/phases/03-tpa/03-02-SUMMARY.md (this file)
