# Phase 1: Foundation - Context

**Gathered:** 2026-03-15
**Status:** Ready for planning

<domain>
## Phase Boundary

Safe plugin entry point, chat command interception via single Harmony Prefix, Steam ID keying for all player data, and CommandRouter scaffold. No feature commands are implemented in this phase — only the infrastructure they'll plug into.

</domain>

<decisions>
## Implementation Decisions

### Cooldown configs
- Keep cooldown ConfigEntry fields in Plugin.cs but set default values to 0 (disabled)
- 0 = no cooldown; users can change via BepInEx config if they want cooldowns later
- Do NOT enforce cooldowns in command handlers — just check if value > 0

### Chat feedback style
- Language: Portuguese (PT-BR) for all user-facing messages
- Prefix: `[Essentials]` with a distinct color (e.g., orange/yellow via Unity rich text)
- Format: `[Essentials] Mensagem aqui`
- Error messages: friendly and helpful, not terse — e.g., "Você precisa dar um nome! Ex: /sethome base"

### Command format
- Commands are case insensitive: `/HOME`, `/Home`, `/home` all work
- Home names are case insensitive: "Base" and "base" are the same home (already using StringComparer.OrdinalIgnoreCase in HomeManager)
- Command prefix is configurable via BepInEx config (default: "/")

### Steam ID migration
- Switch from `player.GetPlayerName()` to Steam ID (likely `PrivilegeManager.GetNetworkUserId()` or similar — needs verification against decompiled assembly)
- No migration of old data — start fresh. Server is friends-only, easy to recreate homes
- Old save files with player-name keys are simply ignored/overwritten

### Claude's Discretion
- Exact Steam ID retrieval API (verify against decompiled assembly_valheim.dll)
- Chat.InputText exact method signature for Harmony patch
- CommandRouter internal dispatch design (switch, dictionary, etc.)
- Rich text color choice for the [Essentials] prefix
- Method-existence guard implementation approach

</decisions>

<canonical_refs>
## Canonical References

**Downstream agents MUST read these before planning or implementing.**

No external specs — requirements are fully captured in decisions above and in:

### Project context
- `.planning/PROJECT.md` — Core value, constraints, key decisions
- `.planning/REQUIREMENTS.md` — FOUND-01 through FOUND-05 requirements
- `.planning/ROADMAP.md` — Phase 1 goal and success criteria

### Research findings
- `.planning/research/STACK.md` — BepInEx 5.4.23.3 stack, Harmony patterns, Chat.InputText hook
- `.planning/research/ARCHITECTURE.md` — CommandRouter pattern, single Harmony Prefix approach
- `.planning/research/PITFALLS.md` — Player name collision bug, atomic writes, cooldown config conflict

### Existing code (to modify)
- `Plugin.cs` — BepInEx plugin entry point, config bindings, Harmony setup
- `HomeManager.cs` — Home CRUD with persistence (needs Steam ID fix, atomic write)
- `BackManager.cs` — Position tracking (needs Steam ID fix)

</canonical_refs>

<code_context>
## Existing Code Insights

### Reusable Assets
- `Plugin.cs`: Full BepInEx plugin scaffold with GUID, version, Harmony init — reuse as-is, fix configs
- `HomeManager.cs`: Complete home CRUD + file persistence — fix GetPlayerId() and Save() atomicity
- `BackManager.cs`: Position save/retrieve — fix GetPlayerName() → Steam ID
- `.csproj`: All references correctly configured (BepInEx, Harmony, assembly_valheim, Unity)

### Established Patterns
- Static manager classes (HomeManager, BackManager) — continue this pattern for TpaManager
- BepInEx ConfigEntry for settings — keep using this
- Pipe-delimited flat file for persistence — simple and working
- `StringComparer.OrdinalIgnoreCase` for home name lookup — already correct

### Integration Points
- `Harmony.CreateAndPatchAll()` in Plugin.Awake() — CommandRouter patch registers here
- `Chat.InputText` (or current equivalent) — single Harmony Prefix intercept point
- `HomeManager.Load()` needs to be called on world load (currently no caller visible)
- `BackManager.SavePosition()` must be called before every teleport (TeleportHelper wrapper in Phase 2)

</code_context>

<specifics>
## Specific Ideas

- Inspired by FTB Essentials for Minecraft — same command feel, same simplicity
- Messages in PT-BR since it's a Brazilian friend group server
- "[Essentials]" prefix chosen to match the FTB Essentials vibe

</specifics>

<deferred>
## Deferred Ideas

None — discussion stayed within phase scope

</deferred>

---

*Phase: 01-foundation*
*Context gathered: 2026-03-15*
