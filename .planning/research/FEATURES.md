# Feature Research

**Domain:** Valheim teleportation / essentials mod (BepInEx 5.x, chat commands)
**Researched:** 2026-03-15
**Confidence:** MEDIUM — Valheim-specific chat-command essentials mods are rare; most Valheim teleport mods use hotkeys or portal expansion. FTB Essentials (Minecraft) is the stated inspiration and is well-documented. The feature set below is derived from: (1) the project's own scaffold code, (2) FTB Essentials command reference, (3) survey of existing Valheim teleport mods on Nexus/Thunderstore.

---

## Feature Landscape

### Table Stakes (Users Expect These)

Features that any Minecraft-Essentials–style mod must have. Missing these means the mod does not fulfill its stated purpose.

| Feature | Why Expected | Complexity | Notes |
|---------|--------------|------------|-------|
| `/home <name>` — teleport to named home | Core of every essentials mod; FTB Essentials and Essential Commands both include it | LOW | Position lookup + `Player.TeleportTo()` |
| `/sethome <name>` — save current position as home | Required companion to `/home` | LOW | Write to HomeManager, enforce MaxHomes limit |
| `/delhome <name>` — remove a saved home | Without delete, the home list fills up and becomes unusable | LOW | Remove from HomeManager dictionary + save |
| `/homes` — list all saved homes | Players can't use homes they can't remember | LOW | Read HomeManager, format into chat reply |
| `/back` — return to last pre-teleport position | FTB Essentials hallmark feature; covers both death and TP | LOW | BackManager already scaffolded; save before every TP |
| `/tpa <player>` — send teleport request to player | Player-to-player TP is expected in any friend-server essentials mod | MEDIUM | Requires in-memory request state + expiry timer per pairing |
| `/tpaccept` — accept incoming TPA request | Required companion to `/tpa` | LOW | Look up pending request, execute teleport, clear state |
| Chat feedback for every action | Players must know if a command succeeded, failed, or is pending | LOW | `Chat.instance.AddString()` or equivalent |
| Persist homes between restarts | Data loss on restart makes `/home` unreliable | LOW | HomeManager already implemented as pipe-delimited flat file, keyed by world name |

### Differentiators (Competitive Advantage)

Features that go beyond what existing Valheim hotkey mods offer, or that make this mod stand out against the handful of chat-command mods.

| Feature | Value Proposition | Complexity | Notes |
|---------|-------------------|------------|-------|
| `/rtp` — random teleport to a valid overworld coordinate | No Valheim mod was found offering this as a chat command; Minecraft RTP is popular for exploration | MEDIUM | Must reject ocean, Deep North, and below-ground coords; use `ZoneSystem` biome check; configurable min/max range (already in Plugin.cs) |
| Multiple named homes (not just one spawn point) | Existing Valheim home mods (TakeMeHome, PersonalTeleports) only save one or two fixed points; named multi-home is a direct FTB Essentials advantage | LOW | Fully implemented in HomeManager; `MaxHomes` configurable |
| `/back` covers both death AND manual TP | Most Valheim mods with a "back" feature only restore from one trigger (PersonalTeleports does death or TP, not both) | LOW | BackManager saves before every TP; Harmony patch on death event also needed |
| TPA auto-expiry (no explicit `/tpdeny`) | Simpler UX than requiring the target to act; request silently expires after N seconds | LOW | In-memory dict with a coroutine or timestamp comparison |
| Config-driven cooldowns and home limit | Server owner can tune for their group (disable cooldowns entirely for friend server) | LOW | Already in Plugin.cs as BepInEx ConfigEntry fields; defaults are generous |
| Per-world home isolation | Homes from world A are not visible in world B | LOW | HomeManager already keys file by `ZNet.m_world.m_name` |

### Anti-Features (Commonly Requested, Often Problematic)

| Feature | Why Requested | Why Problematic | Alternative |
|---------|---------------|-----------------|-------------|
| Warmup timers before teleport | Balance mechanic common in public servers | Friction kills the "no waiting" core value for a friend server; adds a coroutine that must survive player damage/movement interruption | Keep as config option defaulting to 0 (disabled) |
| Cooldowns on every command | Prevent abuse on large public servers | On a private friend server they are annoying and add no value; implementing them correctly (survive logout) requires persistence | Config defaults already set to 0 or near-zero; let admins opt in |
| `/tpdeny` command | Players expect explicit reject option | Auto-expiry already covers the "I don't want to accept" case; adding `/tpdeny` adds code surface with no real gain for small servers | TPA request expires automatically after timeout |
| GUI / UI panel for homes | More visual than chat | Requires Valheim UI patching (complex, breaks with game updates); chat is already the established interaction model | Chat commands only |
| Permission tiers / ranks | Useful for public servers with griefers | Adds significant complexity (permission registry, admin commands, persistence); unnecessary when all friends are trusted equals | All players equal; no permission layer |
| Warp points (shared global teleports) | Admins want shared locations | Doubles the scope (warp CRUD for admins vs homes for all); can be added in a v2 if demand exists | `/home` with a shared naming convention suffices for now |
| Console command variants | Some players prefer F5 console | Chat-only keeps the interaction model simple and consistent; console commands are a separate Harmony patch surface that can drift out of sync | Chat commands only, as stated in PROJECT.md |

---

## Feature Dependencies

```
[HomeManager persistence]
    └──required by──> /sethome
    └──required by──> /home
    └──required by──> /delhome
    └──required by──> /homes

[BackManager (in-memory)]
    └──required by──> /back
    └──populated by──> Every TP command (/home, /rtp, /tpa accept)
    └──populated by──> Death event (Harmony patch on OnDeath or similar)

[Chat command intercept (Harmony patch on Chat.OnNewChatMessage)]
    └──required by──> ALL commands (/home, /sethome, /delhome, /homes, /back, /rtp, /tpa, /tpaccept)

[In-memory TPA request state]
    └──required by──> /tpaccept
    └──populated by──> /tpa
    └──cleared by──> expiry timer OR /tpaccept

[ZNet player list]
    └──required by──> /tpa  (must resolve target name to Player object or ZDOID)
```

### Dependency Notes

- **Chat intercept is the root dependency**: Nothing else works until a Harmony patch on `Chat.OnNewChatMessage` (or equivalent) routes `/`-prefixed messages to command handlers instead of broadcasting them.
- **BackManager must be called before every teleport**: If BackManager is called after the position changes, `/back` will teleport in place. Order of operations matters.
- **Death hook expands `/back` value**: Without patching OnDeath, `/back` only covers manual teleports. Patching both gives the behavior users expect from FTB Essentials.
- **HomeManager.Load() timing**: Must be called after `ZNet.instance` is ready so the world name is known. Patching `FejdStartup` or a `ZNet.Awake` postfix is the usual hook point.
- **TPA requires target to be online**: `/tpa <name>` must verify the named player is in `ZNet.instance.GetPlayerList()` before queuing a request.

---

## MVP Definition

### Launch With (v1)

Minimum feature set for the mod to be useful on a friend server.

- [ ] Chat command intercept — foundation for everything
- [ ] `/sethome <name>` + `/home <name>` + `/delhome <name>` + `/homes` — named multi-home system
- [ ] Home persistence per world (HomeManager flat file) — already scaffolded
- [ ] `/back` with BackManager — covers manual TPs and death
- [ ] Chat feedback for all success/error states
- [ ] `/tpa <player>` + `/tpaccept` with auto-expiry

Note: `/rtp` is scaffolded in Plugin.cs config but is a differentiator, not table stakes. Can ship in v1 if the safe-location check is straightforward.

### Add After Validation (v1.x)

- [ ] `/rtp` with biome safety check — once core commands are confirmed working
- [ ] Death position hook for `/back` — if players report `/back` not working after deaths

### Future Consideration (v2+)

- [ ] Warp points (shared global teleport list, admin-managed) — only if requested
- [ ] `/tpahere <player>` (pull player to you) — if demand exists
- [ ] Config hot-reload — useful but not blocking

---

## Feature Prioritization Matrix

| Feature | User Value | Implementation Cost | Priority |
|---------|------------|---------------------|----------|
| Chat command intercept | HIGH | LOW | P1 |
| `/sethome` / `/home` / `/delhome` / `/homes` | HIGH | LOW | P1 |
| Home persistence | HIGH | LOW (already built) | P1 |
| `/back` (TP history) | HIGH | LOW (already built) | P1 |
| `/tpa` + `/tpaccept` | HIGH | MEDIUM | P1 |
| Chat feedback messages | HIGH | LOW | P1 |
| `/rtp` | MEDIUM | MEDIUM | P2 |
| Death position hook for `/back` | MEDIUM | LOW | P2 |
| Config-driven cooldowns | MEDIUM | LOW (already built) | P2 |
| Warp points | LOW | MEDIUM | P3 |
| `/tpahere` | LOW | MEDIUM | P3 |

**Priority key:**
- P1: Must have for launch
- P2: Should have, add when possible
- P3: Nice to have, future consideration

---

## Competitor Feature Analysis

Most Valheim teleport mods use hotkeys or expand the built-in portal system, not chat commands. The closest comparable is FTB Essentials (Minecraft). There is no direct Valheim competitor doing exactly this.

| Feature | TakeMeHome (Valheim) | PersonalTeleports (Valheim) | FTB Essentials (Minecraft) | ValheimEssentials (this mod) |
|---------|----------------------|-----------------------------|----------------------------|------------------------------|
| Named multi-home | No (spawn only) | No (spawn + death) | Yes | Yes |
| `/back` | Yes (one level) | Yes (spawn return) | Yes (multi-level) | Yes (one level, both TP+death) |
| `/tpa` request system | No | No | Yes | Yes |
| Random teleport | No | No | Yes (`/rtp`) | Yes (`/rtp`) |
| Chat commands | No (hotkeys only) | No (hotkeys only) | Yes | Yes |
| Persistence | Yes (config file) | Yes | Yes | Yes (flat file per world) |
| Cooldowns | Via config | Via config | Via config | Via config (default 0) |
| Permission system | No | No | Yes (ranks) | No (intentional) |

**Key gap this mod fills:** No existing Valheim mod combines chat-command home management + TPA + /back + /rtp in one package. The Minecraft Essentials UX pattern simply does not exist in the Valheim mod ecosystem.

---

## Sources

- FTB Essentials command reference: https://docs.feed-the-beast.com/mod-docs/mods/suite/Essentials/Commands/
- TakeMeHome (Thunderstore): https://thunderstore.io/c/valheim/p/Fang86/TakeMeHome/
- PersonalTeleports (Thunderstore): https://thunderstore.io/c/valheim/p/DeadMoroz/PersonalTeleports/
- SkToolbox (Thunderstore): https://thunderstore.io/c/valheim/p/Skrip/SkToolbox/
- Jotunn config/persistence docs: https://valheim-modding.github.io/Jotunn/tutorials/config.html
- Zones / ZoneSystem modding: https://valheim-modding.github.io/Jotunn/tutorials/zones.html
- Project scaffold: Plugin.cs, HomeManager.cs, BackManager.cs (already present in repo)

---
*Feature research for: Valheim teleportation/essentials mod (chat commands)*
*Researched: 2026-03-15*
