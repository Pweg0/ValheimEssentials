# Project Research Summary

**Project:** ValheimEssentials
**Domain:** Valheim BepInEx 5 mod — teleportation and essentials (chat commands, homes, /back, /rtp, TPA, multiplayer RPC)
**Researched:** 2026-03-15
**Confidence:** MEDIUM — core stack and architecture are HIGH; specific Valheim internal API names are MEDIUM due to the game's history of renaming methods between updates.

## Executive Summary

ValheimEssentials is a BepInEx 5 mod for Valheim that brings the Minecraft FTB Essentials command pattern to a Valheim friend server: named multi-home management, `/back` after teleport and death, `/tpa` request/accept between players, and `/rtp` random teleport to safe terrain. No existing Valheim mod covers this entire feature set in a single chat-command package — the closest competitors (TakeMeHome, PersonalTeleports) use hotkeys and cover only one or two features. The recommended approach is BepInEx 5.4.23.3 with HarmonyX, targeting net462, using vanilla `ZRoutedRpc` for multiplayer without any Jotunn dependency.

The architecture centers on a single Harmony Prefix on `Chat.InputText` that routes all `/`-prefixed commands through a `CommandRouter`, preventing the multiple-patch fragmentation that is the most common structural mistake in Valheim mods. Local commands (`/home`, `/back`, `/rtp`) execute client-side with direct `Player.TeleportTo()` calls. Cross-client commands (`/tpa`, `/tpaccept`) route through the server via `ZRoutedRpc` for authoritative validation. Persistence uses a world-scoped pipe-delimited flat file already scaffolded in `HomeManager.cs`.

The two highest-priority risks requiring early action before any feature work: (1) the existing `HomeManager` and `BackManager` key player data by display name (`GetPlayerName()`), which will cause data collisions and loss — this must be refactored to Steam ID keys before any command reads or writes player data; (2) Valheim has broken chat mods in past updates by renaming methods, so a method-existence guard in `Plugin.Awake()` is essential from day one. Both issues are fixable in a short foundation phase before command implementation begins.

## Key Findings

### Recommended Stack

The stack is straightforward and largely non-negotiable. BepInEx 5.4.23.3 is the only supported mod loader in the Valheim community; BepInEx 6.x is incompatible with the Unity mono runtime Valheim ships. net462 is required — targeting any higher framework version produces a DLL the game cannot load. HarmonyX ships bundled with BepInEx and should not be referenced separately via NuGet. All assembly references (`assembly_valheim.dll`, `0Harmony.dll`, `UnityEngine.dll`) must come from the local game installation, not NuGet. The project's `.csproj` is already configured correctly.

See `.planning/research/STACK.md` for full details.

**Core technologies:**
- **BepInEx 5.4.23.3**: Mod loader and plugin host — the only Valheim community-supported option; ships as BepInExPack_Valheim on Thunderstore.
- **HarmonyX (bundled)**: Runtime IL patching — the only way to intercept Valheim game methods; used by every major Valheim mod.
- **.NET Framework 4.6.2 (net462)**: Target framework — non-negotiable; Valheim's Unity mono runtime cannot load higher framework assemblies.
- **Vanilla ZRoutedRpc + ZPackage**: Cross-client multiplayer — sufficient for all TPA payloads; no Jotunn dependency needed.

**Explicit exclusions:** No Jotunn dependency (forces all players to install it; unnecessary for this scope). No JSON libraries (extra DLL deployment friction; flat file is sufficient). No `Debug.Log()` (use BepInEx `ManualLogSource` instead).

### Expected Features

No existing Valheim mod combines chat-command home management + TPA + /back + /rtp in a single package. This mod fills a genuine gap in the ecosystem.

See `.planning/research/FEATURES.md` for full details and competitor analysis.

**Must have (table stakes — v1):**
- Chat command intercept via Harmony — the root dependency for everything else.
- `/sethome <name>`, `/home <name>`, `/delhome <name>`, `/homes` — named multi-home system (HomeManager already scaffolded).
- Home persistence per world (flat file, already implemented in HomeManager.cs).
- `/back` covering both manual teleports and death — BackManager already scaffolded.
- `/tpa <player>` + `/tpaccept` with auto-expiry — requires in-memory TPA state and RPC flow.
- Chat feedback for every success/error state.

**Should have (differentiators — v1.x):**
- `/rtp` random teleport with biome/ocean/bounds safety check — scaffolded in Plugin.cs config; add after core commands confirmed.
- Death position hook for `/back` — without this, `/back` only covers manual TPs.
- Config-driven cooldowns at effectively 0 by default — already in Plugin.cs.

**Defer (v2+):**
- Warp points (shared global teleport list, admin-managed).
- `/tpahere <player>` (pull a player to you).
- Config hot-reload.
- GUI/UI panel (requires Valheim UI patching; excessive complexity for chat-command mod).
- Permission tiers / ranks (unnecessary on private friend server).

### Architecture Approach

The architecture follows the single-entry-point command router pattern: one Harmony Prefix on `Chat.InputText` dispatches all commands. Static manager classes (`HomeManager`, `BackManager`, `TpaManager`) hold data with no Harmony coupling. All teleports route through a shared `TeleportHelper.ExecuteTeleport()` wrapper that always saves to `BackManager` first. TPA state lives exclusively server-side; clients are reactive. Persistence loads on `ZNet.Start` and saves on every mutation (to be hardened with atomic writes).

See `.planning/research/ARCHITECTURE.md` for full component diagram, data flow diagrams, and build order.

**Major components:**
1. `Plugin.cs` (exists) — BepInEx entry point, Harmony bootstrap, config binding.
2. `CommandRouter.cs` (to build) — Single Harmony Prefix on `Chat.InputText`; dispatches all commands; returns false to suppress vanilla chat.
3. `HomeManager.cs` (exists, needs fix) — Flat-file persistence for named homes per world; fix player ID key before use.
4. `BackManager.cs` (exists, needs fix) — In-memory last-position tracking; fix player ID key before use.
5. `TpaManager.cs` (to build) — Server-side pending TPA request state with expiry.
6. `RpcChannels.cs` (to build) — ZRoutedRpc handler registration and TPA cross-client flow.
7. `FeedbackHelper.cs` (to build) — Utility for sending colored chat messages to local player.
8. `Commands/` subfolder (to build) — One handler per command group (RtpCommand, HomeCommand, BackCommand, TpaCommand).

**Key architectural rules:**
- Never create per-command Harmony patches on `Chat.InputText` — all dispatch must go through one `CommandRouter`.
- Always call `BackManager.SavePosition()` before every `TeleportTo()` — centralize in `TeleportHelper`.
- TPA state is server-authoritative; clients hold no TPA state.

### Critical Pitfalls

See `.planning/research/PITFALLS.md` for full details including recovery costs and verification checklists.

1. **Player data keyed by display name** (CRITICAL — exists in current code) — `HomeManager` and `BackManager` use `GetPlayerName()` as dictionary key; two players with the same character name share data; renaming a character orphans all homes. Fix: use Steam ID retrieved via `ZNet` peer connection as the persistence key. Must fix before any command development.
2. **Harmony patches silently breaking after game updates** (CRITICAL) — Valheim renames methods (`Chat.InputText` has moved before); broken patches log a warning and do nothing. Fix: add a method-existence reflection guard in `Plugin.Awake()` that logs a prominent error if the target method is missing.
3. **Teleporting to unloaded zones in `/rtp`** (HIGH) — Random coordinates may land in unloaded chunks, causing black screen or crash. Fix: always use `distantTeleport: true` in `Player.TeleportTo()`; validate coordinates are within world bounds before attempting.
4. **TPA name collision and ambiguous lookup** (MEDIUM) — Case-sensitive exact-match on player names will break; two players with similar names will cause wrong routing. Fix: case-insensitive prefix-match; error on ambiguity; store TPA state by Steam ID, not name.
5. **Atomic file writes for HomeManager** (MEDIUM) — `File.WriteAllLines` mid-crash produces an empty/corrupt file. Fix: write to a temp file first, then `File.Replace(tempPath, finalPath, backupPath)`.

## Implications for Roadmap

Research strongly suggests a 4-phase structure driven by the dependency graph in ARCHITECTURE.md and the "fix before building" urgency of the player-ID pitfall.

### Phase 1: Foundation and Data Layer
**Rationale:** The player-keying bug exists in currently-checked-in code (`HomeManager`, `BackManager`). Every feature built on top of that bug inherits the bug. This phase eliminates it before any command work begins. Also establishes the method-existence guard and the single `CommandRouter` scaffold, so nothing can be built on a fragile foundation.
**Delivers:** A correct, safe plugin entry point; `HomeManager` and `BackManager` refactored to Steam ID keys; `CommandRouter` Harmony patch scaffold (routing table exists, command handlers not yet wired); `FeedbackHelper` utility; method-existence guard in `Plugin.Awake()`.
**Addresses features from FEATURES.md:** Chat command intercept (foundational), chat feedback.
**Avoids pitfalls:** Player data keyed by name, Harmony patch breaks silently after update, `UnpatchAll()` without ID.
**Research flag:** Standard patterns — skip phase research.

### Phase 2: Local Commands (Homes and Back)
**Rationale:** Home CRUD and `/back` are the highest-value features with zero networking complexity. They depend only on `HomeManager`, `BackManager`, and `FeedbackHelper` — all of which will be in a clean state after Phase 1. Build and fully test these in isolation before introducing any RPC complexity.
**Delivers:** `/sethome`, `/home`, `/delhome`, `/homes` fully working with persistence; `/back` covering manual teleports; `TeleportHelper.ExecuteTeleport()` wrapper ensuring `BackManager` is always called first; atomic file write for `HomeManager`.
**Uses from STACK.md:** `Player.TeleportTo()` with `distantTeleport: true`; BepInEx `Paths.ConfigPath`; world-scoped flat-file persistence.
**Implements from ARCHITECTURE.md:** `HomeCommand.cs`, `BackCommand.cs`, `HomeManager` persistence hardening.
**Avoids pitfalls:** File corruption on crash (atomic write), teleporting without saving back position (TeleportHelper).
**Research flag:** Standard patterns — skip phase research.

### Phase 3: Cross-Client TPA
**Rationale:** TPA requires the RPC architecture, which is the most complex part of this mod. Introducing it only after local commands are proven reduces debugging surface. This phase builds `TpaManager`, `RpcChannels`, and `TpaCommand`, implementing the full server-validated TPA flow.
**Delivers:** `/tpa <player>` with case-insensitive player lookup and ambiguity error handling; `/tpaccept` routing the requester to the target via `VE_TpaExecute` RPC; TPA request auto-expiry (no stale memory accumulation); confirmation messages to both parties.
**Uses from STACK.md:** `ZRoutedRpc.instance.Register`, `ZPackage`, server-side peer enumeration via `ZNet.instance.GetPeerConnections()`.
**Implements from ARCHITECTURE.md:** `TpaManager.cs`, `RpcChannels.cs`, `TpaCommand.cs`, ZRoutedRpc registration in `Game.Start` Prefix patch.
**Avoids pitfalls:** Client-side-only TPA (uses server-validated relay), TPA name collision, TPA memory leak from missing expiry.
**Research flag:** Needs deeper research during planning — ZRoutedRpc registration timing and P2P vs. dedicated server behavior differences should be validated with a minimal test before building the full flow.

### Phase 4: /rtp and Death Hook
**Rationale:** `/rtp` is a differentiator, not table stakes. It has its own coordinate validation complexity (`ZoneSystem`, biome checks, world bounds, retry cap). The death hook expands `/back` scope. Both are additive — they do not block Phase 1-3 features and can be validated independently.
**Delivers:** `/rtp` with configurable min/max range, biome/ocean safety validation, world-bounds guard, retry cap with failure message, and `distantTeleport: true`; Harmony death hook that saves position to `BackManager` before respawn.
**Uses from STACK.md:** `ZoneSystem.instance.GetSolidHeight()`, `Physics.Raycast` for Y resolution, `ZoneSystem.instance.IsZoneLoaded()`.
**Implements from ARCHITECTURE.md:** `RtpCommand.cs`, `RtpHandler` coordinate generation and validation.
**Avoids pitfalls:** Teleport to unloaded zone (distantTeleport: true + bounds check), `/rtp` infinite loop on ocean-heavy worlds (retry cap).
**Research flag:** Needs phase research — `ZoneSystem` biome check API and safe coordinate validation patterns are not fully documented; verify against decompiled assembly before implementation.

### Phase Ordering Rationale

- Phase 1 before everything: the player-ID bug is a data corruption issue that cannot be deferred; fixing it after features are built requires migrating save files.
- Phase 2 before Phase 3: local commands have no networking complexity; building and testing them first provides confidence in the command dispatch pipeline before adding RPC complexity.
- Phase 3 before Phase 4: TPA is higher priority (P1) than `/rtp` (P2) and the RPC infrastructure built in Phase 3 is self-contained; `/rtp` needs only `ZoneSystem` access and is fully independent.
- Phase 4 last: `/rtp` coordinate validation and the death hook are additive features with isolated complexity; they do not block the core essentials experience.

### Research Flags

Phases needing deeper research during planning:
- **Phase 3 (TPA/RPC):** ZRoutedRpc registration timing on dedicated server vs. P2P; verify `Game.Start` is the correct hook point; test a minimal RPC round-trip before building the full TPA flow.
- **Phase 4 (/rtp):** `ZoneSystem.GetGroundHeight()` vs. `GetSolidHeight()` API; biome exclusion flag names; coordinate boundary values for default world size; verify against current decompiled assembly.

Phases with standard patterns (skip research-phase):
- **Phase 1 (Foundation):** BepInEx plugin structure, Harmony Prefix pattern, and BepInEx config binding are all well-documented with multiple high-confidence references.
- **Phase 2 (Local Commands):** `Player.TeleportTo()`, flat-file persistence, and `HomeManager` / `BackManager` patterns are already scaffolded and verified against existing code.

## Confidence Assessment

| Area | Confidence | Notes |
|------|------------|-------|
| Stack | HIGH | BepInEx 5.4.23.3 + net462 + HarmonyX confirmed via official Thunderstore pack and multiple community guides; project `.csproj` already correct. |
| Features | MEDIUM | Feature set derived from existing scaffold code, FTB Essentials docs (HIGH confidence), and competitor survey (MEDIUM). No direct Valheim chat-command essentials mod exists to validate against. |
| Architecture | HIGH | Component boundaries, RPC patterns, and data flow verified against official Jotunn docs, M4cs RPC guide, and existing project files. |
| Pitfalls | MEDIUM | Critical pitfalls (player ID key, Harmony method names) confirmed directly from existing source code and official wiki. ZoneSystem edge cases are inferred from community sources, not official docs. |

**Overall confidence:** MEDIUM — The core approach is solid and well-validated. The MEDIUM rating reflects two areas of uncertainty: Valheim's internal API names (which have historically changed without notice) and the `ZoneSystem` coordinate validation API used for `/rtp`.

### Gaps to Address

- **Steam ID retrieval API:** The exact code path to retrieve a stable Steam ID from a `Player` or `ZNet` peer at runtime should be verified by decompiling the current `assembly_valheim.dll` before the Phase 1 refactor. The pattern in PITFALLS.md (via `ZSteamSocket`) is MEDIUM confidence.
- **`Chat.InputText` current signature:** Must be confirmed by decompiling the current game assembly before writing the Harmony patch. The method has moved before and the community last confirmed it as `Chat.InputText` in 2022–2023 — verify it has not moved in current Valheim builds.
- **ZRoutedRpc registration timing on dedicated server:** The `Game.Start` Prefix patch is the documented approach, but dedicated server vs. P2P differences should be validated with a minimal RPC test before building the full TPA flow.
- **`ZoneSystem` coordinate validation API for `/rtp`:** `GetSolidHeight()` vs. `GetGroundHeight()`, biome exclusion flag names, and world boundary values should be verified against current decompiled assembly — not assumed from older community guides.

## Sources

### Primary (HIGH confidence)
- [BepInExPack_Valheim on Thunderstore](https://thunderstore.io/c/valheim/p/denikson/BepInExPack_Valheim/) — confirmed BepInEx 5.4.23.3 version
- [Valheim-Modding/Wiki Best Practices](https://github.com/Valheim-Modding/Wiki/wiki/Best-Practices) — logging, patching safety, UnpatchAll warning
- [Valheim-Modding/Wiki RPC Reference Sheet](https://github.com/Valheim-Modding/Wiki/wiki/RPC-System-Reference-Sheet) — ZRoutedRpc API, ZPackage types
- [Jotunn RPCs documentation](https://valheim-modding.github.io/Jotunn/tutorials/rpcs.html) — official RPC patterns, confirms Jotunn is overkill for small payloads
- [RandyKnapp ValheimMods Getting Started](https://github.com/RandyKnapp/ValheimMods/blob/main/ValheimModding-GettingStarted.md) — project setup, assembly references, net462 confirmation
- Existing project files: `Plugin.cs`, `BackManager.cs`, `HomeManager.cs` — direct inspection of current state and existing pitfalls

### Secondary (MEDIUM confidence)
- [M4cs/Valheim-Server-RPC-Guide](https://github.com/M4cs/Valheim-Server-RPC-Guide/blob/master/README.md) — ZRoutedRpc patterns, ZPackage, server validation pattern
- [ItsKaa/VChat issue #15](https://github.com/ItsKaa/VChat/issues/15) — evidence of Chat method renaming in past patches
- [FTB Essentials command reference](https://docs.feed-the-beast.com/mod-docs/mods/suite/Essentials/Commands/) — feature set basis and command naming conventions
- [TakeMeHome on Thunderstore](https://thunderstore.io/c/valheim/p/Fang86/TakeMeHome/) — competitor feature comparison
- [PersonalTeleports on Thunderstore](https://thunderstore.io/c/valheim/p/DeadMoroz/PersonalTeleports/) — competitor feature comparison
- [ZNet SteamID access pattern](https://umod.org/community/valheim/31426-get-all-playersids-connected) — Steam ID retrieval from ZNet peer
- [BepInEx Troubleshooting Docs](https://docs.bepinex.dev/articles/user_guide/troubleshooting.html) — general BepInEx pitfalls

### Tertiary (LOW confidence)
- [Measurity/ModTemplateValheim](https://github.com/Measurity/ModTemplateValheim) — MSBuild publicizer pattern (inferred from README)
- [ItsKaa/VChat](https://github.com/ItsKaa/VChat) — chat mod architecture reference (structure inferred from README, not source)
- [Valheim Spawn Zone validation](https://valheim.fandom.com/wiki/Spawn_zones) — zone validity checks relevant to `/rtp`; needs verification against current assembly

---
*Research completed: 2026-03-15*
*Ready for roadmap: yes*
