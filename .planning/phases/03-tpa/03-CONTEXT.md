# Phase 3: TPA - Context

**Gathered:** 2026-03-15
**Status:** Ready for planning

<domain>
## Phase Boundary

Cross-client teleport requests: /tpa <player> sends a request, /tpaccept accepts. Requests auto-expire after timeout. Uses ZRoutedRpc for server-routed communication between clients. TpaManager tracks pending requests.

</domain>

<decisions>
## Implementation Decisions

### TPA messages (PT-BR)
- /tpa sent (to requester): `[Essentials] Pedido de TP enviado para <PlayerB>!`
- /tpa received (to target): `[Essentials] <PlayerA> quer se teleportar para você! Use /tpaccept`
- /tpaccept (to requester): `[Essentials] Teleportado para <PlayerB>!`
- /tpaccept (to target): `[Essentials] <PlayerA> foi teleportado para você!`
- /tpa expired (to requester): `[Essentials] Pedido de TP para <PlayerB> expirou`
- /tpa expired (to target): `[Essentials] Pedido de TP de <PlayerA> expirou`
- Both players are notified on all state changes (sent, accepted, expired)

### Expiry timeout
- Fixed at 60 seconds (not configurable for now — v2 candidate)
- Both requester and target are notified when request expires

### TPA edge cases
- Multiple pending requests: BLOCKED — "Você já tem um pedido pendente!" (wait for expiry)
- Target offline/not found: "Jogador não encontrado ou offline"
- Self-TPA: BLOCKED — "Você não pode se teleportar para si mesmo!"
- /tpaccept with no pending request: friendly error message

### Player name matching
- Partial match: /tpa Jo finds "JoJo" if unique match
- Multiple matches: "Múltiplos jogadores encontrados: JoJo, João. Seja mais específico!"
- Case insensitive matching (consistent with all other commands)

### Claude's Discretion
- ZRoutedRpc channel naming and registration
- TpaManager internal data structure (dictionary of pending requests)
- Coroutine vs timer approach for expiry
- Server-side vs client-side request validation
- How to find online players list for matching

</decisions>

<canonical_refs>
## Canonical References

**Downstream agents MUST read these before planning or implementing.**

No external specs — requirements fully captured in decisions above and in:

### Project context
- `.planning/PROJECT.md` — Core value, constraints
- `.planning/REQUIREMENTS.md` — TPA-01 through TPA-04
- `.planning/ROADMAP.md` — Phase 3 goal and success criteria

### Prior phase context
- `.planning/phases/01-foundation/01-CONTEXT.md` — PT-BR, [Essentials] prefix, case insensitive
- `.planning/phases/02-local-commands/02-CONTEXT.md` — TeleportHelper wrapper pattern, message style

### Research findings
- `.planning/research/STACK.md` — ZRoutedRpc patterns, ZPackage serialization
- `.planning/research/ARCHITECTURE.md` — TPA server-routing flow, RPC registration
- `.planning/research/PITFALLS.md` — RPC registration on both client/server, peer ID lookup

### Existing code (to extend)
- `CommandRouter.cs` — Add cases for "tpa" and "tpaccept"
- `TeleportHelper.cs` — Use for teleporting requester to target
- `FeedbackHelper.cs` — Send() and SendError() for PT-BR messages
- `Plugin.cs` — Register RPC handlers in Awake()

</canonical_refs>

<code_context>
## Existing Code Insights

### Reusable Assets
- `TeleportHelper.Teleport()` — handles BackManager.SavePosition + distantTeleport:true
- `FeedbackHelper.Send/SendError()` — PT-BR messages with [Essentials] prefix
- `CommandRouter.Dispatch()` switch — add "tpa" and "tpaccept" cases
- `Player.GetPlayerID().ToString()` — stable player identity

### Established Patterns
- Static manager classes (HomeManager, BackManager) → TpaManager follows same pattern
- CommandRouter.Dispatch() switch for all commands
- FeedbackHelper for all user-facing messages
- Player null guard at start of every case

### Integration Points
- `CommandRouter.Dispatch()` — add case "tpa" and case "tpaccept"
- `ZRoutedRpc.instance` — register RPC handlers for cross-client communication
- `ZNet.GetPeers()` or `Player.GetAllPlayers()` — find online players for name matching
- `ZNet_Start_Patch.Postfix()` — possibly register RPC handlers here alongside HomeManager.Load()

</code_context>

<specifics>
## Specific Ideas

- Flow matches FTB Essentials: /tpa sends, /tpaccept accepts, auto-expires — no /tpdeny
- Partial name matching is a QoL feature — less typing for friends who know each other's names
- 60 second timeout is comfortable — enough time to read the message and react

</specifics>

<deferred>
## Deferred Ideas

- Configurable TPA timeout (v2 — QOL-02 in REQUIREMENTS.md)

</deferred>

---

*Phase: 03-tpa*
*Context gathered: 2026-03-15*
