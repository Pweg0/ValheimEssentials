---
phase: 04-rtp-and-death-hook
plan: 01
subsystem: gameplay
tags: [harmony, back-command, death-hook, position-tracking, valheim-mod]

# Dependency graph
requires:
  - phase: 02-local-commands
    provides: BackManager.SavePosition and TeleportHelper.Teleport foundation
  - phase: 01-foundation
    provides: CommandRouter Dispatch() pattern and FeedbackHelper
provides:
  - BackManager.PositionType enum (Teleport/Death) enabling context-aware position tracking
  - Character_OnDeath_Patch Harmony postfix saving local player death positions
  - /back shows death-specific PT-BR message vs teleport-specific PT-BR message
affects: [future-commands, rtp-phase]

# Tech tracking
tech-stack:
  added: []
  patterns:
    - "Harmony postfix on Character.OnDeath with double guard (as Player + m_localPlayer) to filter only local player deaths"
    - "Default parameter pattern for backward-compatible API extension: SavePosition(player, type = PositionType.Teleport)"
    - "Out parameter overload for GetLastPosition to return position type without breaking existing callers"

key-files:
  created: []
  modified:
    - BackManager.cs
    - CommandRouter.cs

key-decisions:
  - "PositionType enum nested inside BackManager as public — callers reference BackManager.PositionType without extra using imports"
  - "Original GetLastPosition(Player) overload kept by delegating to new overload with out _ discard — zero breaking changes"
  - "Character_OnDeath_Patch uses string literal 'OnDeath' per Valheim v0.221.12 requirement (not nameof)"
  - "Death position saved at moment of death (before respawn teleport) so /back brings player to correct corpse location"

patterns-established:
  - "Double guard pattern for Character patches: (as Player + null) && (player != m_localPlayer) prevents monster/NPC pollution"
  - "Context-aware message branching on PositionType after every /back teleport"

requirements-completed: [BACK-03]

# Metrics
duration: 8min
completed: 2026-03-15
---

# Phase 4 Plan 01: Death Hook and /back Context Messages Summary

**Harmony postfix on Character.OnDeath saves local player death position with PositionType.Death, enabling /back to show context-aware PT-BR messages distinguishing death returns from teleport returns**

## Performance

- **Duration:** 8 min
- **Started:** 2026-03-15T21:00:00Z
- **Completed:** 2026-03-15T21:08:00Z
- **Tasks:** 2
- **Files modified:** 3 (BackManager.cs, CommandRouter.cs, RpcChannels.cs)

## Accomplishments

- BackManager now tracks whether a saved position came from a death or a teleport via PositionType enum
- Character_OnDeath_Patch fires only for local player deaths (double guard: as Player + m_localPlayer)
- /back shows "Teleportado para o local da sua morte!" after death and "Teleportado para a posicao anterior!" after teleport
- All existing callers (TeleportHelper, /home, /tpa) continue to work unchanged via default parameter

## Task Commits

Each task was committed atomically:

1. **Task 1: Refactor BackManager to track PositionType** - `6addd14` (feat)
2. **Task 2: Add death hook and update /back handler** - `2c094fd` (feat)

**Plan metadata:** _(to be committed with docs commit)_

## Files Created/Modified

- `BackManager.cs` - Added PositionType enum, LastTypes dictionary, updated SavePosition signature, added GetLastPosition overload with out parameter, updated Clear()
- `CommandRouter.cs` - Added Character_OnDeath_Patch class, updated case "back" to use out-param overload with context-aware messages

## Decisions Made

- PositionType nested as public enum inside BackManager — callers write `BackManager.PositionType.Death` without extra using imports
- Kept original `GetLastPosition(Player)` by delegating to new overload with `out _` discard — zero breaking changes to existing callers
- Used string literal `"OnDeath"` in HarmonyPatch attribute per Valheim v0.221.12 requirement noted in plan

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 1 - Bug] Fixed ZNet.instance.GetUID() static method called on instance in RpcChannels.cs**
- **Found during:** Task 1 (first build attempt)
- **Issue:** `ZNet.GetUID()` is a static method. Three callsites used `ZNet.instance.GetUID()` which is CS0176 error — caused the entire project to fail to build
- **Fix:** Changed all three occurrences to `ZNet.GetUID()` (static call)
- **Files modified:** `RpcChannels.cs`
- **Verification:** `dotnet build` succeeds with 0 errors after fix
- **Committed in:** `6addd14` (Task 1 commit, alongside BackManager changes)

---

**Total deviations:** 1 auto-fixed (1 pre-existing bug blocking compilation)
**Impact on plan:** Fix was mandatory — project could not compile at all without it. No scope creep.

## Issues Encountered

None beyond the pre-existing RpcChannels.cs compilation error (documented above).

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness

- Death hook and context-aware /back fully implemented
- BackManager.PositionType infrastructure available for any future position-type needs
- Build clean with 0 errors
- Phase 4 Plan 01 complete — ready for Plan 02 (RTP random teleport) if planned

---
*Phase: 04-rtp-and-death-hook*
*Completed: 2026-03-15*
