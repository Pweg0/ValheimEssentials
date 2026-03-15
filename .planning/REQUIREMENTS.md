# Requirements: ValheimEssentials

**Defined:** 2026-03-15
**Core Value:** Players can quickly teleport around the world using simple chat commands — no friction, no waiting.

## v1 Requirements

Requirements for initial release. Each maps to roadmap phases.

### Foundation

- [x] **FOUND-01**: Mod loads as BepInEx 5.x plugin with correct metadata
- [x] **FOUND-02**: Chat commands intercepted via Harmony patch on chat input method
- [x] **FOUND-03**: Player data keyed by Steam ID (not player name) for all persistence
- [x] **FOUND-04**: All commands provide chat feedback messages (success, error, usage)
- [x] **FOUND-05**: Home data persists to disk with atomic writes (temp file + rename)

### Homes

- [x] **HOME-01**: User can save current position as a named home with /sethome <name>
- [x] **HOME-02**: User can teleport to a saved home with /home <name>
- [x] **HOME-03**: User can delete a saved home with /delhome <name>
- [x] **HOME-04**: User can list all saved homes with /homes
- [x] **HOME-05**: Homes persist between server restarts (saved per-world)

### Back

- [x] **BACK-01**: User can return to last position before any teleport with /back
- [x] **BACK-02**: Last position is saved automatically before every teleport (home, rtp, tpa)
- [x] **BACK-03**: Last position is saved on player death

### RTP

- [x] **RTP-01**: User can teleport to a random valid world coordinate with /rtp
- [x] **RTP-02**: Random position avoids ocean and uses safe terrain height
- [x] **RTP-03**: Uses distantTeleport flag to handle unloaded zones properly

### TPA

- [x] **TPA-01**: User can request teleport to another player with /tpa <player>
- [x] **TPA-02**: Target player can accept with /tpaccept
- [x] **TPA-03**: Unanswered TPA requests expire automatically after a timeout
- [x] **TPA-04**: TPA works across clients via server-routed RPC (ZRoutedRpc)

## v2 Requirements

### Quality of Life

- **QOL-01**: Configurable max number of homes per player
- **QOL-02**: Configurable TPA expiry timeout
- **QOL-03**: Configurable RTP radius range

## Out of Scope

| Feature | Reason |
|---------|--------|
| Warmup timers | Private friend server, no balance needed |
| Cooldowns | Private friend server, no balance needed |
| Permission system / ranks | All players are equal on friend server |
| GUI / UI panels | Chat commands only, keeps it simple |
| Console commands (F5) | Chat is more natural for players |
| /tpdeny command | Requests auto-expire, simpler UX |
| Jotunn dependency | Unnecessary for this scope, adds install burden |

## Traceability

Which phases cover which requirements. Updated during roadmap creation.

| Requirement | Phase | Status |
|-------------|-------|--------|
| FOUND-01 | Phase 1 | Complete |
| FOUND-02 | Phase 1 | Complete |
| FOUND-03 | Phase 1 | Complete |
| FOUND-04 | Phase 1 | Complete |
| FOUND-05 | Phase 1 | Complete |
| HOME-01 | Phase 2 | Complete |
| HOME-02 | Phase 2 | Complete |
| HOME-03 | Phase 2 | Complete |
| HOME-04 | Phase 2 | Complete |
| HOME-05 | Phase 2 | Complete |
| BACK-01 | Phase 2 | Complete |
| BACK-02 | Phase 2 | Complete |
| BACK-03 | Phase 4 | Complete |
| RTP-01 | Phase 4 | Complete |
| RTP-02 | Phase 4 | Complete |
| RTP-03 | Phase 4 | Complete |
| TPA-01 | Phase 3 | Complete |
| TPA-02 | Phase 3 | Complete |
| TPA-03 | Phase 3 | Complete |
| TPA-04 | Phase 3 | Complete |

**Coverage:**
- v1 requirements: 20 total
- Mapped to phases: 20
- Unmapped: 0 ✓

---
*Requirements defined: 2026-03-15*
*Last updated: 2026-03-15 after roadmap creation*
