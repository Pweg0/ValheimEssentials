---
phase: 04-rtp-and-death-hook
plan: 02
subsystem: commands
tags: [rtp, teleport, terrain, ZoneSystem, BepInEx, valheim, csharp]

# Dependency graph
requires:
  - phase: 04-01
    provides: TeleportHelper.Teleport with distantTeleport:true, BackManager.PositionType.Teleport, PositionType-aware /back in CommandRouter

provides:
  - RtpManager static class with FindSafePosition, RandomRingPoint, IsSafeLandPosition
  - /rtp command in CommandRouter.Dispatch (case "rtp")
  - RtpMinRange default updated to 1000, RtpMaxRange default updated to 5000

affects:
  - future cooldown enforcement for /rtp
  - any phase adding biome exclusion to RTP

# Tech tracking
tech-stack:
  added: []
  patterns:
    - "Ocean rejection via groundY < 30f water-level threshold (reliable, avoids biome API uncertainty)"
    - "Ring-area random point generation: random angle in radians * random radius"
    - "Retry loop pattern with configurable maxAttempts default of 30"

key-files:
  created:
    - RtpManager.cs
  modified:
    - CommandRouter.cs
    - Plugin.cs

key-decisions:
  - "Use groundY < 30f for ocean detection instead of Heightmap.FindBiome — avoids MEDIUM confidence API paths, simpler and reliable"
  - "RTP config defaults updated to 1000/5000 (was 500/3000) — better exploration range for new worlds"
  - "No coordinates shown in success message — clean UX, player discovers location on arrival"

patterns-established:
  - "Safe position finder: null-guard ZoneSystem.instance, retry loop up to maxAttempts, return null on exhaustion"
  - "All RTP teleports go through TeleportHelper — /rtp case never calls Player.TeleportTo directly"

requirements-completed: [RTP-01, RTP-02, RTP-03]

# Metrics
duration: 8min
completed: 2026-03-15
---

# Phase 4 Plan 02: RTP Command Summary

**Random teleport command using ZoneSystem.GetSolidHeight terrain validation with ocean rejection (groundY < 30f), 30-retry loop, and configurable 1000-5000 unit ring range**

## Performance

- **Duration:** ~8 min
- **Started:** 2026-03-15T21:30:00Z
- **Completed:** 2026-03-15T21:38:00Z
- **Tasks:** 2
- **Files modified:** 3

## Accomplishments
- Created RtpManager.cs with three-method safe-position finding pattern
- Wired /rtp command in CommandRouter.Dispatch with PT-BR feedback messages
- Updated Plugin.cs RTP config defaults from 500/3000 to 1000/5000 with migration comment

## Task Commits

Each task was committed atomically:

1. **Task 1: Create RtpManager with safe position finder** - `1f3c90b` (feat)
2. **Task 2: Wire /rtp command and update config defaults** - `79e1ab8` (feat)

**Plan metadata:** _(docs commit follows)_

## Files Created/Modified
- `RtpManager.cs` - Static class with FindSafePosition (public), RandomRingPoint and IsSafeLandPosition (private); uses ZoneSystem.GetSolidHeight + groundY < 30f ocean check
- `CommandRouter.cs` - Added case "rtp" before default case; reads config, calls RtpManager, teleports or sends failure message
- `Plugin.cs` - RtpMinRange default 500->1000, RtpMaxRange default 3000->5000; added migration comment for existing users

## Decisions Made
- **Ocean check via groundY < 30f only:** Research noted GetSolidHeight as HIGH confidence; biome-based exclusion (FindBiome/GetBiome) flagged as MEDIUM confidence. Simple threshold is safe and avoids API uncertainty.
- **No coordinates in success message:** User preference established in plan — clean UX, player discovers on arrival.
- **Config defaults 1000/5000:** Better exploration ring for typical Valheim world sizes.

## Deviations from Plan

None - plan executed exactly as written.

## Issues Encountered

None. The pre-existing MSB3277 netstandard version conflict warning appears on all builds and is not caused by this plan's changes.

## User Setup Required

None - no external service configuration required.

**Note for existing users:** BepInEx only writes config file defaults on first run. Players who already have a `com.jojo.valheimessentials.cfg` file will see the old defaults (500/3000) and must either delete the file or edit MinRange/MaxRange manually to get the new 1000/5000 values.

## Next Phase Readiness
- /rtp is fully operational and integrates cleanly with TeleportHelper (saves back position, distantTeleport:true)
- Phase 4 is now complete — both death hook (04-01) and RTP (04-02) are done
- Cooldown enforcement for /rtp can be added in a future phase using Plugin.RtpCooldownSeconds (already defined in Plugin.cs)

---
*Phase: 04-rtp-and-death-hook*
*Completed: 2026-03-15*
