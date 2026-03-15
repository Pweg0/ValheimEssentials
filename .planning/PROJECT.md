# ValheimEssentials

## What This Is

A Valheim mod that adds teleportation commands inspired by FTB Essentials (Minecraft). Players type commands in the in-game chat to teleport — random teleport, named homes, back to last position, and player-to-player teleport requests. Built for a private server with friends, so no warmup timers or cooldowns.

## Core Value

Players can quickly teleport around the world using simple chat commands — no friction, no waiting.

## Requirements

### Validated

(None yet — ship to validate)

### Active

- [ ] Random teleport (/rtp) to any valid world coordinate
- [ ] Multiple named homes per player (/sethome <name>, /home <name>, /delhome <name>, /homes)
- [ ] Homes persist between server restarts (saved to file)
- [ ] Back to last position before death or teleport (/back)
- [ ] TPA requests (/tpa <player>, /tpaccept) — no /tpdeny, requests expire automatically
- [ ] All commands via in-game chat (not console)
- [ ] BepInEx 5.x mod loader
- [ ] Chat feedback messages for all actions (success, errors, pending requests)

### Out of Scope

- Warmup timers — unnecessary for friend server
- Cooldowns — unnecessary for friend server
- Permission system / ranks — all players are equal
- GUI / UI panels — chat commands only
- Console commands — chat only

## Context

- Valheim modding uses BepInEx 5.x as the standard mod loader
- Commands are intercepted from the in-game chat system
- Player data (homes, last position) needs to be serialized to disk
- The mod runs server-side but needs client-side chat hook for command input
- Inspired by FTB Essentials for Minecraft — same command patterns adapted to Valheim
- Project already has initial C# files: Plugin.cs, BackManager.cs, HomeManager.cs, ValheimEssentials.csproj

## Constraints

- **Platform**: Valheim (Unity/C#) with BepInEx 5.x
- **Networking**: Must work in multiplayer (dedicated or peer-to-peer)
- **Persistence**: Player data saved per-world to survive restarts

## Key Decisions

| Decision | Rationale | Outcome |
|----------|-----------|---------|
| BepInEx 5.x | Standard Valheim mod loader, most documentation and community support | — Pending |
| Chat commands (not console) | More natural for players, like Minecraft | — Pending |
| No cooldowns/warmup | Private friend server, no need for balance mechanics | — Pending |
| Multiple named homes | More flexibility than single home | — Pending |
| /back tracks both death and TP | Most useful — covers all "I want to go back" scenarios | — Pending |
| TPA auto-expires (no /tpdeny) | Simpler UX, request just times out if ignored | — Pending |

---
*Last updated: 2026-03-15 after initialization*
