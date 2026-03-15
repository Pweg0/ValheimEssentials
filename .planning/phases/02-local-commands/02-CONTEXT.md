# Phase 2: Local Commands - Context

**Gathered:** 2026-03-15
**Status:** Ready for planning

<domain>
## Phase Boundary

Wire HomeManager and BackManager into CommandRouter. Create TeleportHelper wrapper that saves /back position before every teleport. Implement /sethome, /home, /delhome, /homes, and /back commands with PT-BR feedback messages. All local (no networking).

</domain>

<decisions>
## Implementation Decisions

### Home messages (PT-BR)
- /sethome success: `[Essentials] Home 'base' salvo!` (simple, no coordinates)
- /sethome limit reached: `[Essentials] Limite de homes atingido! (5/5). Delete um com /delhome <nome>`
- /home success: `[Essentials] Teleportado para 'base'!`
- /home not found: friendly message suggesting /homes to see list
- /delhome success: `[Essentials] Home 'base' deletado!`
- /delhome not found: friendly message
- Missing argument errors: friendly with example — e.g., "Você precisa dar um nome! Ex: /sethome base"

### Home list format
- /homes with homes: `[Essentials] Homes (3/5): base, mina, farm` — names + count/limit
- /homes empty: `[Essentials] Você não tem homes salvos. Use /sethome <nome> pra criar um!`

### /back behavior
- /back success: `[Essentials] Teleportado para a posição anterior!`
- /back no position: `[Essentials] Nenhuma posição anterior salva. Use um teleporte primeiro!`
- /back position is saved before every teleport (/home, /rtp, /tpa) via TeleportHelper wrapper

### Teleport wrapper (TeleportHelper)
- Always use `distantTeleport: true` for all teleports — safer, avoids zone loading bugs
- TeleportHelper.Teleport(player, position) must call BackManager.SavePosition(player) FIRST, then Player.TeleportTo()
- All commands use TeleportHelper, never call Player.TeleportTo() directly

### Claude's Discretion
- TeleportHelper internal implementation details
- Exact rotation parameter for TeleportTo
- Whether to log teleport events to BepInEx log
- CommandRouter.Dispatch() case ordering

</decisions>

<canonical_refs>
## Canonical References

**Downstream agents MUST read these before planning or implementing.**

No external specs — requirements fully captured in decisions above and in:

### Project context
- `.planning/PROJECT.md` — Core value, constraints
- `.planning/REQUIREMENTS.md` — HOME-01 through HOME-05, BACK-01, BACK-02
- `.planning/ROADMAP.md` — Phase 2 goal and success criteria

### Prior phase context
- `.planning/phases/01-foundation/01-CONTEXT.md` — PT-BR, [Essentials] prefix, case insensitive, friendly errors

### Research findings
- `.planning/research/STACK.md` — BepInEx patterns, Player.TeleportTo API
- `.planning/research/ARCHITECTURE.md` — TeleportHelper wrapper pattern
- `.planning/research/PITFALLS.md` — distantTeleport flag requirement

### Existing code (to modify/extend)
- `CommandRouter.cs` — Add cases to Dispatch() for home/sethome/delhome/homes/back
- `HomeManager.cs` — Already has SetHome, RemoveHome, GetHome, GetHomeNames, Save, Load
- `BackManager.cs` — Already has SavePosition, GetLastPosition
- `FeedbackHelper.cs` — Send() and SendError() for chat messages

</canonical_refs>

<code_context>
## Existing Code Insights

### Reusable Assets
- `HomeManager`: Full CRUD already built (SetHome, RemoveHome, GetHome, GetHomeNames) — just wire to commands
- `BackManager`: SavePosition/GetLastPosition already built — just wire to /back and TeleportHelper
- `FeedbackHelper`: Send() and SendError() ready for PT-BR messages
- `CommandRouter.Dispatch()`: switch statement with placeholder comments for Phase 2 commands

### Established Patterns
- Static manager classes with player ID keying (GetPlayerID().ToString())
- FeedbackHelper.Send() for success, FeedbackHelper.SendError() for errors
- Case insensitive commands via ToLowerInvariant() in CommandRouter
- StringComparer.OrdinalIgnoreCase for home name lookups

### Integration Points
- `CommandRouter.Dispatch()` switch — add case "home", "sethome", "delhome", "homes", "back"
- `Player.m_localPlayer` — get current player for all commands
- `Player.TeleportTo(pos, rot, distantTeleport)` — wrapped by new TeleportHelper
- `Plugin.MaxHomes.Value` — already used in HomeManager.SetHome for limit check

</code_context>

<specifics>
## Specific Ideas

- Messages follow FTB Essentials feel — short, clear, action-oriented
- /homes shows count/limit so player always knows how many slots they have left
- TeleportHelper is the single entry point for ALL teleportation — future phases (TPA, RTP) also use it

</specifics>

<deferred>
## Deferred Ideas

None — discussion stayed within phase scope

</deferred>

---

*Phase: 02-local-commands*
*Context gathered: 2026-03-15*
