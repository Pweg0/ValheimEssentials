# Pitfalls Research

**Domain:** Valheim BepInEx mod — teleportation/essentials (chat commands, homes, /back, /rtp, TPA)
**Researched:** 2026-03-15
**Confidence:** MEDIUM (Valheim modding docs are sparse; findings combine official wiki, community sources, and code analysis of existing files)

---

## Critical Pitfalls

### Pitfall 1: Keying Player Data by Display Name Instead of Steam ID

**What goes wrong:**
`BackManager` and `HomeManager` both key their dictionaries on `player.GetPlayerName()`. If two friends choose the same character name, their homes and back-positions will collide — one player overwrites the other's data silently. The same player renaming their character in the main menu will orphan all their saved homes.

**Why it happens:**
`GetPlayerName()` is the most visible identifier on a `Player` object and feels natural to use. The actual stable, unique identifier — the Steam ID — requires going through the `ZNet` peer list, which is less obvious.

**How to avoid:**
Key persistent data on the Steam ID. Retrieve it via:
```csharp
string steamId = ((ZSteamSocket)ZNet.instance.GetPeer(peer.m_uid).m_socket)
    .GetPeerID().m_SteamID.ToString();
```
For the local player on a client/host, use `ZNet.instance.GetUID().ToString()` as fallback. Store the human-readable name alongside the ID for display purposes only — never as a dictionary key.

**Warning signs:**
- Two players have identical character names on the same server
- A player renames their character and loses all homes
- TPA requests route to the wrong person

**Phase to address:**
Foundation / data layer phase — fix this before writing any command that reads or writes player data. Changing the key format later requires a data migration.

---

### Pitfall 2: Calling `UnpatchAll()` Without a Harmony ID

**What goes wrong:**
`Plugin.cs` already stores a Harmony instance and calls `_harmony?.UnpatchSelf()`, which is correct. The danger is if, during debugging or refactoring, someone replaces this with `Harmony.UnpatchAll()` (no argument) or `_harmony.UnpatchAll(null)`. This silently removes every Harmony patch from every loaded mod, not just this one.

**Why it happens:**
The parameterless overload is easy to call by accident. The Valheim modding best-practices wiki explicitly flags this as a community-wide recurring mistake.

**How to avoid:**
Always use `_harmony.UnpatchSelf()` (instance method) or `Harmony.UnpatchAll(PluginGuid)` (static with explicit ID). Never use `Harmony.UnpatchAll()` with no argument or null. The current `Plugin.cs` is already correct — treat it as read-only regarding this method.

**Warning signs:**
- After a session ends, other mods stop working for the remainder of the session
- Logs from other mods disappear after ValheimEssentials shuts down
- Crash reports from other mod authors referencing your mod

**Phase to address:**
Foundation — already partially addressed in existing Plugin.cs. Add a code comment to protect it.

---

### Pitfall 3: Teleporting on the Client Side Without RPC for Multiplayer

**What goes wrong:**
On a dedicated server, `Player.localPlayer` on the server process is `null` — the server has no local player. If the teleport command is processed entirely client-side (calling `Player.localPlayer.TeleportTo(pos, rot, distantTeleport)` directly from the chat patch), it works in single-player and hosted games but silently does nothing or throws a NullReferenceException on a dedicated server setup where the chat event fires server-side.

Valheim uses a client-authoritative position model — clients own their physics — but commands typed in chat on a dedicated server fire on the server process. The teleport call must reach the correct client.

**Why it happens:**
It works during local testing (single player, host + play), so the flaw is only discovered when deployed to a dedicated server.

**How to avoid:**
Determine where the chat hook fires. If patching `Chat.InputText` or the equivalent, the patch fires on the client — in that case, `Player.m_localPlayer` is available and the direct teleport call is correct. If patching a server-side receive method (e.g., `ZRoutedRpc`), use an RPC to route execution back to the owning client:
```csharp
ZRoutedRpc.instance.InvokeRoutedRPC(targetPeerID, "VE_TeleportTo", pkg);
```
Always guard with `if (Player.m_localPlayer == null) return;` before calling `TeleportTo`.

**Warning signs:**
- Commands work fine with "Start server" (host mode) but fail on a dedicated server
- `NullReferenceException` on `Player.m_localPlayer` in logs
- Teleport fires for the host but not for guests

**Phase to address:**
Command implementation phase — decide the authority model before writing any command handler.

---

### Pitfall 4: Teleporting to an Unloaded Zone (Instant Crash or Silent Freeze)

**What goes wrong:**
`/rtp` generates a random coordinate that may be in a zone (chunk) that has never been loaded. Calling `Player.TeleportTo()` to an unloaded zone can hang the client, produce a black screen, or crash the game with an NRE deep in terrain generation.

**Why it happens:**
The game streams world content by zone. Unlike Minecraft-style chunk loading that loads synchronously on demand, Valheim's zone loading is asynchronous. A teleport command has no built-in loading gate.

**How to avoid:**
Before teleporting, verify the zone is loaded or trigger a load. Options:
- Check `ZoneSystem.instance.IsZoneLoaded(ZoneSystem.instance.GetZone(targetPos))` and defer teleport until true.
- Use `Player.TeleportTo` with `distantTeleport: true` — the game shows the loading screen and waits for the zone. This is the standard Valheim approach and handles the wait internally.
- Avoid generating RTP coordinates inside the world border's dead zone (`> 10,000` units from center on default worlds).

**Warning signs:**
- Player screen turns black after `/rtp` and never recovers
- `ZoneSystem` null reference errors in logs after teleport
- Only happens when teleporting to distant/unexplored areas

**Phase to address:**
`/rtp` implementation. Use `distantTeleport: true` from day one. Add coordinate boundary validation before attempting teleport.

---

### Pitfall 5: Saving Homes to Disk on Every Write (Performance + Corruption)

**What goes wrong:**
`HomeManager.Save()` is called synchronously on the main thread every time a home is set or deleted. With multiple players on a server, rapid `/sethome` calls will block the main thread for file I/O on every call. More critically, if the game crashes mid-write (power loss, process kill), `File.WriteAllLines` will produce a truncated or empty file, destroying all homes.

**Why it happens:**
`File.WriteAllLines` is the simplest persistence approach and works fine for small files. The risk is low for a private server, but write corruption is possible and I/O on the main thread is bad practice.

**How to avoid:**
- Write to a temp file first, then `File.Replace(tempPath, finalPath, backupPath)` — atomic on most file systems.
- Alternatively, only save when the world saves (hook `ZNet.Save` or `Game.SavePlayerProfile`), not on every mutation.
- For the scope of a private friend server, the simplest acceptable fix is write-to-temp-then-rename.

**Warning signs:**
- `homes_worldname.txt` is 0 bytes after a crash
- Home data disappears after unexpected server shutdown
- Log shows file IO errors during heavy play

**Phase to address:**
Persistence phase when implementing HomeManager save logic.

---

### Pitfall 6: Using Player Display Name as TPA Target Lookup

**What goes wrong:**
`/tpa <player>` must match a player by name. If the match is case-sensitive substring or exact-match only, players will be frustrated by typos. Worse, if two players share a similar name, the wrong person receives the TPA request. Without a unique ID anchor, the request can never be guaranteed to reach the intended recipient.

**Why it happens:**
Player names are the only human-visible identifier. There is no `/tpa <steamid>` ergonomics. The collision problem is subtle and only surfaces with edge-case names.

**How to avoid:**
- Do case-insensitive, prefix-match lookup on the online player list.
- If multiple matches, reply with an error listing the ambiguous names.
- Once matched, store the request indexed by Steam ID or peer UID, not by name — the name is just for initial lookup.

**Warning signs:**
- TPA request does not arrive when player name has different casing
- TPA fires for the wrong player on a server with similar names
- NullReferenceException when `/tpa` target logs out immediately after request

**Phase to address:**
TPA feature implementation.

---

### Pitfall 7: Harmony Patches Breaking After Valheim Updates

**What goes wrong:**
Valheim updates frequently rename or refactor methods in `Chat`, `Player`, `ZNet`, and related classes. A Harmony patch targeting a method that no longer exists will log a warning (`Target method not found`) and silently do nothing — commands stop working with no obvious error message to players.

**Why it happens:**
Valheim is an actively updated game (Iron Gate has maintained regular patches). The game's assemblies are not considered a stable API. Method signatures and names change between updates without notice.

**How to avoid:**
- Target methods by attribute `[HarmonyPatch(typeof(Chat), "InputText")]` — if the method disappears, BepInEx logs a clear warning.
- Add a guard in `Awake` that tests whether key target methods exist via reflection and logs a prominent error if not:
  ```csharp
  if (typeof(Chat).GetMethod("InputText") == null)
      Log.LogError("ValheimEssentials: Chat.InputText not found — update required!");
  ```
- Monitor the Valheim patch notes for each update before enabling the mod on a live server.
- Pin the BepInEx version in `ValheimEssentials.csproj` and test after every Valheim update.

**Warning signs:**
- After a Valheim update, all commands stop working
- BepInEx log shows `Could not find method` or `Undefined target method`
- No errors on startup, but commands produce no response

**Phase to address:**
Foundation phase — add method-existence guard to `Plugin.Awake()`. Revisit after every Valheim update.

---

### Pitfall 8: `BackManager` is In-Memory Only — Lost on Server Restart or Crash

**What goes wrong:**
`BackManager` uses a static in-memory dictionary that is cleared on `Clear()`. If the server restarts between a player's teleport and their `/back` call, the last position is gone. If a player logs out and back in, their last position is also gone (because `BackManager.Clear()` is presumably called on disconnect or server reload).

**Why it happens:**
For `/back`, persistence seems less critical than for homes. But the most common use case is: player dies, game loads tombstone screen, player respawns and immediately types `/back` — if the death hook fires, saves to memory, and the server crashes before `/back` is used, the data is lost. The scenario is rare but plausible.

**How to avoid:**
For a private friend server, in-memory is acceptable for the short-term session back position. Document this limitation clearly. If persistence is desired: save back positions alongside homes in the same file, keyed by Steam ID with a special reserved key (e.g., `__back__`).

**Warning signs:**
- `/back` returns "No previous position found" immediately after a server restart
- Back position lost after player reconnects

**Phase to address:**
`/back` implementation — document the in-memory limitation. Optionally extend `HomeManager` to persist back position.

---

## Technical Debt Patterns

| Shortcut | Immediate Benefit | Long-term Cost | When Acceptable |
|----------|-------------------|----------------|-----------------|
| Key player data by display name (`GetPlayerName`) | Simple, readable | Name collisions and data loss on rename | Never — always use Steam ID |
| Save homes on every mutation synchronously | Simple to implement | File corruption on crash, main-thread I/O | Only for prototype; fix before first multiplayer use |
| No TPA request cleanup coroutine | Fewer moving parts | Stale requests accumulate in memory if expiry is not implemented | Never — implement expiry on day one |
| Skip method-existence guards on Harmony patches | Less boilerplate | Silent breakage after game updates | Never — 5 lines of reflection in Awake is cheap |
| BackManager in-memory only | Zero persistence code | Back position lost on crash/restart | Acceptable for private server if documented |

---

## Integration Gotchas

| Integration | Common Mistake | Correct Approach |
|-------------|----------------|------------------|
| Valheim Chat patch | Patching a server-side receive method assuming it fires on client | Patch `Chat.InputText` on the client; all command logic then has access to `Player.m_localPlayer` |
| `ZNet.instance` access | Calling it in `Awake()` before the world loads | Access only after world load events; gate with `ZNet.instance != null` |
| `ZNet.m_world?.m_name` | Can be null or `"unknown"` before world fully loads | Call `GetSavePath()` only after `ZNet.instance` is ready, not in constructor/Awake |
| `File.WriteAllLines` | Non-atomic write that can produce empty file on crash | Write to temp file, then `File.Replace` for atomicity |
| `Player.m_localPlayer` | NullReferenceException on dedicated server processes | Guard every access with `if (Player.m_localPlayer == null) return;` |
| BepInEx `Config.Bind` cooldown values | Plugin.cs defines cooldowns in config but PROJECT.md says "no cooldowns" | Config values exist but must not be applied in command logic — remove or set effectively to 0 |

---

## Performance Traps

| Trap | Symptoms | Prevention | When It Breaks |
|------|----------|------------|----------------|
| `/rtp` generating invalid coordinates in a loop | Freeze/hang when all random attempts land in ocean or border zones | Cap retry count (e.g., 50 attempts max), then report failure | Immediately if world is mostly water or border region |
| Synchronous file write on every `SetHome` call | Micro-stutter on the main thread per home write | Batch saves or write on world-save hook only | With 5+ players all setting homes rapidly |
| TPA request dictionary growing unbounded | Memory leak over long server uptime | Implement expiry — remove entries after timeout (e.g., 30s) | After many hours of play if TPA is used frequently |
| Harmony patching too early (in `Awake` before game objects exist) | NRE on patch invocation | Patch in `Awake` is fine; but handlers should guard against null game state | At mod load time if patch fires before scene is ready |

---

## "Looks Done But Isn't" Checklist

- [ ] **Player keying:** Verify `BackManager` and `HomeManager` use Steam ID, not display name, as dictionary key
- [ ] **Dedicated server:** Test all commands on an actual dedicated server process, not just host mode — `Player.m_localPlayer` must never be assumed non-null
- [ ] **TPA expiry:** Verify requests are removed from memory after timeout, not just on accept
- [ ] **`/back` on death:** Verify the death hook fires before the tombstone spawns, not after — position saved must be the pre-death position
- [ ] **`/rtp` bounds:** Verify random coordinate is inside playable world bounds and not inside ocean/off-map area
- [ ] **Home file after crash:** Kill the game process mid-write and verify `homes_worldname.txt` is not empty/corrupt on next load
- [ ] **Config cooldown vs no cooldown:** Confirm cooldown config values from `Plugin.cs` are not being applied in command handlers (PROJECT.md: no cooldowns for private server)
- [ ] **Zone loading:** Verify `/rtp` uses `distantTeleport: true` to let the game handle chunk loading before placing player

---

## Recovery Strategies

| Pitfall | Recovery Cost | Recovery Steps |
|---------|---------------|----------------|
| Player data keyed by name (collision/loss) | HIGH | Rewrite all manager classes to use Steam ID keys; migrate existing save files with a one-time converter; players must re-set homes |
| Corrupt homes file after crash | MEDIUM | Restore from backup (if any); otherwise players re-set homes. Add atomic writes going forward |
| Harmony patches broken by game update | LOW | Identify renamed method via dnSpy/ILSpy decompile of the updated assembly; update patch target; re-release mod |
| TPA memory leak | LOW | Restart server; add expiry logic before next restart |
| `/rtp` infinite loop on all-ocean world | MEDIUM | Add retry cap with failure message; re-release; server restart not required |

---

## Pitfall-to-Phase Mapping

| Pitfall | Prevention Phase | Verification |
|---------|------------------|--------------|
| Player keyed by display name | Foundation / data layer | Unit-test two players with same name; verify separate data |
| UnpatchAll without ID | Foundation / plugin setup | Code review Plugin.Awake and OnDestroy |
| Teleport without RPC on dedicated server | Command implementation | Deploy to dedicated server, run all commands as non-host player |
| Teleport to unloaded zone | `/rtp` implementation | `/rtp` in unexplored far corner of map; player must land safely |
| File corruption on crash | Persistence implementation | Kill process during `SetHome`; verify file integrity on reload |
| TPA name collision | TPA implementation | Two players same-name test; TPA must route correctly or error |
| Harmony patch breaks on update | Foundation + post-update testing | Re-run all commands after each Valheim patch |
| BackManager in-memory only | `/back` implementation | Restart server mid-session; document expected behavior |

---

## Sources

- [Valheim Modding Best Practices Wiki](https://github.com/Valheim-Modding/Wiki/wiki/Best-Practices) — UnpatchAll warning, Unity null operator gotcha, logging standards
- [Jötunn RPC Tutorial](https://valheim-modding.github.io/Jotunn/tutorials/rpcs.html) — RPC registration timing, send targets, coroutine requirements
- [Valheim Server RPC Guide (M4cs)](https://github.com/M4cs/Valheim-Server-RPC-Guide) — Client-server authority model, mock handlers, P2P vs dedicated server differences
- [ZNet SteamID access pattern](https://umod.org/community/valheim/31426-get-all-playersids-connected) — How to retrieve Steam ID from ZNet peer
- [Valheim Spawn Zone validation](https://valheim.fandom.com/wiki/Spawn_zones) — Zone validity checks (biome, altitude, water level) relevant to `/rtp`
- [BepInEx Troubleshooting Docs](https://docs.bepinex.dev/articles/user_guide/troubleshooting.html) — General BepInEx pitfalls
- [Server Sync Fix mod](https://valheim.thunderstore.io/package/JereKuusela/Server_Sync_Fix/) — Evidence of config sync as a known problem class
- Code analysis of existing `Plugin.cs`, `BackManager.cs`, `HomeManager.cs` — Direct inspection of pitfalls already present in the project

---
*Pitfalls research for: Valheim teleportation/essentials mod (BepInEx 5.x, chat commands, homes, /back, /rtp, TPA)*
*Researched: 2026-03-15*
