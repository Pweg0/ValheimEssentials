# Roadmap: ValheimEssentials

## Overview

ValheimEssentials goes from a project with partially-scaffolded but buggy C# files to a fully working BepInEx mod. Phase 1 eliminates the data corruption bug baked into the existing code and establishes safe foundations. Phase 2 delivers all local commands (homes + /back) that need no networking. Phase 3 adds the cross-client TPA system via ZRoutedRpc. Phase 4 completes the feature set with /rtp random teleport and death-position tracking. Each phase delivers something a player can actually use before the next begins.

## Phases

**Phase Numbering:**
- Integer phases (1, 2, 3): Planned milestone work
- Decimal phases (2.1, 2.2): Urgent insertions (marked with INSERTED)

Decimal phases appear between their surrounding integers in numeric order.

- [x] **Phase 1: Foundation** - Safe plugin entry point, Steam ID keying, and single CommandRouter scaffold (completed 2026-03-15)
- [x] **Phase 2: Local Commands** - Homes system and /back fully working with persistence (completed 2026-03-15)
- [x] **Phase 3: TPA** - Cross-client teleport requests via ZRoutedRpc with auto-expiry (completed 2026-03-15)
- [ ] **Phase 4: RTP and Death Hook** - Random teleport with safe coordinate validation and death position tracking

## Phase Details

### Phase 1: Foundation
**Goal**: The mod loads cleanly, intercepts chat commands through a single dispatch point, and stores all player data by Steam ID — no data bugs can be inherited by any feature built on top
**Depends on**: Nothing (first phase)
**Requirements**: FOUND-01, FOUND-02, FOUND-03, FOUND-04, FOUND-05
**Success Criteria** (what must be TRUE):
  1. The mod loads in-game and BepInEx log shows the plugin GUID and version without errors
  2. Typing any /command in chat does not appear as a chat message — it is intercepted and routed
  3. Typing an unknown command produces a "Unknown command" feedback message in chat
  4. HomeManager and BackManager use Steam ID as the dictionary key, confirmed by code inspection
  5. A method-existence guard in Plugin.Awake() logs a prominent error if the Harmony target method is missing
**Plans:** 2/2 plans complete

Plans:
- [x] 01-01-PLAN.md — Fix existing code: cooldown defaults, Steam ID keying, atomic saves, method guard
- [x] 01-02-PLAN.md — Create CommandRouter (chat interception) and FeedbackHelper (PT-BR messages)

### Phase 2: Local Commands
**Goal**: Players can fully manage named homes and return to their last position — all working and persisting across server restarts
**Depends on**: Phase 1
**Requirements**: HOME-01, HOME-02, HOME-03, HOME-04, HOME-05, BACK-01, BACK-02
**Success Criteria** (what must be TRUE):
  1. Player can type /sethome base and the position is saved; /homes lists "base"; server restart preserves it
  2. Player can type /home base and teleport to the saved position from anywhere in the world
  3. Player can type /delhome base and the home is removed from /homes output
  4. After any teleport, player can type /back and return to the position they were at before the teleport
  5. Home data file uses atomic write (temp + rename) — a crash mid-write does not corrupt the save file
**Plans:** 1/1 plans complete

Plans:
- [x] 02-01-PLAN.md — Create TeleportHelper wrapper and wire all 5 commands into CommandRouter

### Phase 3: TPA
**Goal**: Players can request teleport to another online player, who can accept, and the teleport executes across clients via server-authoritative RPC
**Depends on**: Phase 2
**Requirements**: TPA-01, TPA-02, TPA-03, TPA-04
**Success Criteria** (what must be TRUE):
  1. Player A types /tpa PlayerB and PlayerB sees a request message in chat
  2. PlayerB types /tpaccept and Player A teleports to PlayerB's location
  3. If PlayerB does not type /tpaccept within the timeout, the request disappears with no memory leak
  4. TPA works on a dedicated server (not just P2P) — both players are teleported correctly via ZRoutedRpc
**Plans:** 2/2 plans complete

Plans:
- [x] 03-01-PLAN.md — Create TpaManager (request state + expiry) and RpcChannels (6 ZRoutedRpc handlers)
- [x] 03-02-PLAN.md — Wire /tpa and /tpaccept into CommandRouter and register RPCs in ZNet_Start_Patch

### Phase 4: RTP and Death Hook
**Goal**: Players can teleport to a random safe world location, and /back works after death in addition to manual teleports
**Depends on**: Phase 3
**Requirements**: RTP-01, RTP-02, RTP-03, BACK-03
**Success Criteria** (what must be TRUE):
  1. Player types /rtp and lands on solid ground — not in the ocean, not underground, not outside world bounds
  2. /rtp uses distantTeleport: true so it never causes a black screen in unloaded zones
  3. If no safe coordinate is found after retry cap, player receives a failure message and is not teleported
  4. When a player dies, /back takes them to their death location (not their last manual teleport)
**Plans:** 1/2 plans executed

Plans:
- [ ] 04-01-PLAN.md — BackManager PositionType refactor, death hook, and context-aware /back messages
- [ ] 04-02-PLAN.md — RtpManager with terrain validation and /rtp command wiring

## Progress

**Execution Order:**
Phases execute in numeric order: 1 → 2 → 3 → 4

| Phase | Plans Complete | Status | Completed |
|-------|----------------|--------|-----------|
| 1. Foundation | 2/2 | Complete   | 2026-03-15 |
| 2. Local Commands | 1/1 | Complete   | 2026-03-15 |
| 3. TPA | 2/2 | Complete   | 2026-03-15 |
| 4. RTP and Death Hook | 1/2 | In Progress|  |
