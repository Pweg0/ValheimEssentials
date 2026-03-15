# Phase 4: RTP and Death Hook - Context

**Gathered:** 2026-03-15
**Status:** Ready for planning

<domain>
## Phase Boundary

Random teleport (/rtp) to a safe random world coordinate, and death hook that saves position for /back. BackManager needs to track whether the saved position is from a death or a teleport so /back can show the appropriate message.

</domain>

<decisions>
## Implementation Decisions

### RTP messages (PT-BR)
- /rtp success: `[Essentials] Teleportado para uma posição aleatória!` (no coordinates)
- /rtp failure (no safe position): `[Essentials] Não foi possível encontrar uma posição segura. Tente novamente!`

### RTP safety
- Must avoid ocean — only teleport to land (solid ground)
- Max 30 attempts to find a safe position before giving up with failure message
- Uses `distantTeleport: true` via TeleportHelper (already established)

### RTP range
- Change defaults: RtpMinRange = 1000, RtpMaxRange = 5000 (user wants further range)
- Still configurable via BepInEx config

### /back on death
- On death: show message `[Essentials] Posição de morte salva. Use /back para voltar!`
- /back after death: `[Essentials] Teleportado para o local da sua morte!` (specific message)
- /back after teleport: `[Essentials] Teleportado para a posição anterior!` (existing message, unchanged)
- BackManager needs to track the type of saved position (death vs teleport) to show the correct message
- Death hook via Harmony Postfix on player death event

### Claude's Discretion
- Exact Harmony patch target for death event (Character.OnDeath or Player-specific)
- BackManager internal refactor to store position type (enum or bool)
- ZoneSystem API for terrain height validation
- How to generate random coordinates within the ring (min-max range)
- Retry logic implementation details

</decisions>

<canonical_refs>
## Canonical References

**Downstream agents MUST read these before planning or implementing.**

No external specs — requirements fully captured in decisions above and in:

### Project context
- `.planning/PROJECT.md` — Core value, constraints
- `.planning/REQUIREMENTS.md` — RTP-01 through RTP-03, BACK-03
- `.planning/ROADMAP.md` — Phase 4 goal and success criteria

### Prior phase context
- `.planning/phases/01-foundation/01-CONTEXT.md` — PT-BR, [Essentials] prefix, case insensitive
- `.planning/phases/02-local-commands/02-CONTEXT.md` — TeleportHelper wrapper, distantTeleport:true always

### Research findings
- `.planning/research/STACK.md` — ZoneSystem terrain APIs
- `.planning/research/PITFALLS.md` — distantTeleport flag, zone loading issues

### Existing code (to modify/extend)
- `CommandRouter.cs` — Add case "rtp", death hook Harmony patch
- `BackManager.cs` — Refactor to track position type (death vs teleport)
- `TeleportHelper.cs` — Used for RTP teleport
- `Plugin.cs` — RtpMinRange, RtpMaxRange configs (update defaults)
- `FeedbackHelper.cs` — Send() for messages

</canonical_refs>

<code_context>
## Existing Code Insights

### Reusable Assets
- `TeleportHelper.Teleport()` — handles BackManager.SavePosition + distantTeleport:true
- `FeedbackHelper.Send/SendError()` — PT-BR messages with [Essentials] prefix
- `CommandRouter.Dispatch()` — add case "rtp"
- `Plugin.RtpMinRange/RtpMaxRange` — already defined as ConfigEntry, just update defaults
- `BackManager.SavePosition/GetLastPosition` — needs refactor to include position type

### Established Patterns
- Static manager classes (HomeManager, BackManager, TpaManager)
- FeedbackHelper for all user-facing messages
- Harmony patches in CommandRouter.cs for game hooks
- All teleports through TeleportHelper

### Integration Points
- `CommandRouter.Dispatch()` — add case "rtp"
- `BackManager` — refactor to store PositionType enum (Death vs Teleport)
- `TeleportHelper.Teleport()` — already calls BackManager.SavePosition (mark as Teleport type)
- New Harmony Postfix on death event — calls BackManager.SavePosition with Death type
- `Plugin.cs` — update RtpMinRange default to 1000, RtpMaxRange default to 5000

</code_context>

<specifics>
## Specific Ideas

- /back message changes based on HOW the position was saved (death vs teleport) — like FTB Essentials
- Death notification encourages using /back — useful when you die far from base
- RTP range increased because the user's friend group plays on larger maps

</specifics>

<deferred>
## Deferred Ideas

None — discussion stayed within phase scope

</deferred>

---

*Phase: 04-rtp-and-death-hook*
*Context gathered: 2026-03-15*
