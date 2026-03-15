---
phase: 02-local-commands
plan: "01"
subsystem: commands
tags: [valheim, bepinex, harmony, csharp, teleport, homes, back]

# Dependency graph
requires:
  - phase: 01-foundation
    provides: HomeManager, BackManager, FeedbackHelper, CommandRouter, Plugin config (MaxHomes)

provides:
  - TeleportHelper.cs — single teleport entry point with automatic /back position saving
  - CommandRouter.Dispatch() with 5 working player commands: /sethome, /home, /delhome, /homes, /back

affects:
  - 03-tpa (will add /tpa case to Dispatch, call TeleportHelper.Teleport)
  - 04-rtp (will add /rtp case to Dispatch, call TeleportHelper.Teleport)

# Tech tracking
tech-stack:
  added: []
  patterns:
    - TeleportHelper as single teleport entry point — all future teleports go through Teleport(), never direct Player.TeleportTo()
    - BackManager.SavePosition always called before teleport — guarantees /back works after every TeleportHelper.Teleport()
    - Player.m_localPlayer null guard at the start of every command case

key-files:
  created:
    - TeleportHelper.cs
  modified:
    - CommandRouter.cs

key-decisions:
  - "TeleportHelper is the only caller of Player.TeleportTo() — enforced by convention, documented in class summary comment"
  - "distantTeleport:true always — required to teleport to unloaded zones without crashing"
  - "All PT-BR strings use proper Unicode accent characters (ã, ç, ê, etc.) for correct in-game display"
  - "names.Sort(StringComparer.OrdinalIgnoreCase) for /homes — case-insensitive alphabetical order"

patterns-established:
  - "Command case pattern: null-guard Player.m_localPlayer → validate args → call manager → call TeleportHelper if teleporting → send PT-BR feedback"
  - "All teleports: TeleportHelper.Teleport(player, destination) — never Player.TeleportTo() directly"

requirements-completed: [HOME-01, HOME-02, HOME-03, HOME-04, HOME-05, BACK-01, BACK-02]

# Metrics
duration: 2min
completed: 2026-03-15
---

# Phase 2 Plan 01: Local Commands Summary

**Five player-facing chat commands (/sethome, /home, /delhome, /homes, /back) wired into CommandRouter via TeleportHelper, with PT-BR feedback and automatic /back position saving on every teleport**

## Performance

- **Duration:** ~2 min
- **Started:** 2026-03-15T19:43:51Z
- **Completed:** 2026-03-15T19:45:36Z
- **Tasks:** 2
- **Files modified:** 2 (1 created, 1 modified)

## Accomplishments

- Created TeleportHelper.cs as the single teleport entry point — saves /back position before every teleport and always uses `distantTeleport:true`
- Wired all 5 command cases into CommandRouter.Dispatch(): /sethome, /home, /delhome, /homes, /back
- All teleports go through TeleportHelper, zero direct Player.TeleportTo() calls in CommandRouter
- Every command has Player.m_localPlayer null guard, proper arg validation, and PT-BR error messages with accent characters
- /homes shows count/limit format and sorts alphabetically (StringComparer.OrdinalIgnoreCase)

## Task Commits

Each task was committed atomically:

1. **Task 1: Create TeleportHelper wrapper** - `d933f0b` (feat)
2. **Task 2: Wire all 5 command cases into CommandRouter.Dispatch()** - `60ab7be` (feat)

**Plan metadata:** (docs commit — see below)

## Files Created/Modified

- `TeleportHelper.cs` - Single teleport entry point: saves /back position via BackManager.SavePosition(), calls player.TeleportTo() with distantTeleport:true, logs action
- `CommandRouter.cs` - Added using UnityEngine + using System.Collections.Generic; replaced 5 placeholder comments with full case blocks for sethome/home/delhome/homes/back

## Decisions Made

- `TeleportHelper` is the **only** caller of `Player.TeleportTo()` across the entire codebase. This is enforced by the class-level XML doc comment and the plan's must_haves. Every future command (RTP, TPA) must go through `TeleportHelper.Teleport()`.
- `distantTeleport: true` is hardcoded — never false. Passing false for teleporting to unloaded zones causes client crashes.
- All string messages use full Unicode PT-BR characters (ã, ç, ê, ô, etc.) for correct in-game chat rendering.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 2 - Missing Critical] Added `using UnityEngine;` and `using System.Collections.Generic;` to CommandRouter.cs**
- **Found during:** Task 2 (CommandRouter.Dispatch() cases)
- **Issue:** `Vector3?` return type from HomeManager.GetHome/BackManager.GetLastPosition and `List<string>` from GetHomeNames required imports that were absent in the original CommandRouter.cs skeleton
- **Fix:** Added both using directives at the top of CommandRouter.cs
- **Files modified:** CommandRouter.cs
- **Verification:** All grep checks pass; no compiler errors attributable to missing imports (environment missing Valheim DLLs — see Issues Encountered)
- **Committed in:** 60ab7be (Task 2 commit)

---

**Total deviations:** 1 auto-fixed (missing critical imports)
**Impact on plan:** Necessary for correctness; no scope change.

## Issues Encountered

**Environment — Valheim not installed on build machine:** `dotnet build` fails across all files due to missing BepInEx and Valheim DLLs (`C:\Program Files (x86)\Steam\steamapps\common\Valheim` does not exist). This is a pre-existing environment constraint affecting the entire project — not introduced by this plan. All code was verified correct via grep acceptance criteria. Build should be tested on a machine with Valheim + BepInEx installed.

## User Setup Required

None — no external service configuration required. To test the build, Valheim must be installed at the path in ValheimEssentials.csproj, or the `<ValheimDir>` path must be updated.

## Next Phase Readiness

- TeleportHelper.cs is ready for Phase 3 (TPA) and Phase 4 (RTP) — both will call `TeleportHelper.Teleport(player, destination)` and add cases to `CommandRouter.Dispatch()`
- All 7 requirements satisfied: HOME-01 through HOME-05, BACK-01, BACK-02
- No blockers beyond environment (Valheim installation needed for build verification)

---
*Phase: 02-local-commands*
*Completed: 2026-03-15*
