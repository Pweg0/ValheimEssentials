# Architecture Research

**Domain:** Valheim BepInEx 5 teleportation/essentials mod (chat commands, multiplayer, persistence)
**Researched:** 2026-03-15
**Confidence:** HIGH (verified against official Jotunn docs, M4cs RPC guide, and existing project source)

## Standard Architecture

### System Overview

```
┌──────────────────────────────────────────────────────────────────────┐
│                        CLIENT (each player)                           │
├──────────────────────────────────────────────────────────────────────┤
│  ┌─────────────────┐     ┌──────────────────────────────────────┐    │
│  │  Chat.InputText │────▶│  CommandRouter (Harmony Prefix)      │    │
│  │  (game method)  │     │  Parses prefix + args, routes to     │    │
│  └─────────────────┘     │  handler, returns false to suppress  │    │
│                           └──────────────┬───────────────────────┘   │
│                                          │                            │
│                    ┌─────────────────────┼──────────────────┐        │
│                    │                     │                  │        │
│           ┌────────▼──────┐   ┌──────────▼──────┐  ┌───────▼──────┐ │
│           │ Local Handler │   │ RPC Sender      │  │ FeedbackMsg  │ │
│           │ (RTP logic,   │   │ (TPA request,   │  │ Chat.AddStr  │ │
│           │ /back recall) │   │ /tpaccept send) │  │ to caller    │ │
│           └───────────────┘   └────────┬────────┘  └──────────────┘ │
└───────────────────────────────────────┼──────────────────────────────┘
                                         │ ZRoutedRpc (ZPackage)
                                         ▼
┌──────────────────────────────────────────────────────────────────────┐
│                      SERVER (dedicated or host)                       │
├──────────────────────────────────────────────────────────────────────┤
│  ┌────────────────────────────────────────────────────────────────┐  │
│  │                     RPC Handlers                                │  │
│  │  RPC_TpaRequest  → validate, store pending, notify target      │  │
│  │  RPC_TpaAccept   → execute teleport, broadcast confirmation    │  │
│  │  RPC_TpaExpired  → clean up if target never responds           │  │
│  └─────────────────────────────────────────────────────────────┬──┘  │
│                                                                 │     │
│  ┌──────────────────────────────────────────────────────────┐   │     │
│  │                  TpaManager (in-memory)                   │   │     │
│  │  Dictionary<targetId, PendingRequest { requesterId, ts }> │   │     │
│  └──────────────────────────────────────────────────────────┘   │     │
│                                                                 │     │
│   ZRoutedRpc.InvokeRoutedRPC(0L or targetPeerId, ...)  ◀───────┘     │
└──────────────────────────────────────────────────────────────────────┘
                                         │ Broadcast to target peer
                                         ▼
┌──────────────────────────────────────────────────────────────────────┐
│                        PERSISTENCE LAYER                              │
├──────────────────────────────────────────────────────────────────────┤
│  HomeManager          BackManager         (TpaManager — no persist)  │
│  homes_{world}.txt    in-memory only                                  │
│  pipe-delimited       cleared on world                                │
│  loaded on ZNet.Start unload                                          │
└──────────────────────────────────────────────────────────────────────┘
```

### Component Responsibilities

| Component | Responsibility | Typical Implementation |
|-----------|----------------|------------------------|
| `Plugin.cs` | BepInEx entry point, Harmony bootstrap, config binding | `BaseUnityPlugin`, `Awake()` / `OnDestroy()` |
| `CommandRouter` | Harmony Prefix on `Chat.InputText`, parse text, dispatch | Static patch class, returns `false` to suppress vanilla chat |
| `HomeManager` | CRUD for named homes, load/save to disk per-world | Static class, `Dictionary<playerId, Dictionary<name, Vector3>>`, file I/O |
| `BackManager` | Track last position before any teleport/death event | Static class, `Dictionary<playerId, Vector3>`, in-memory only |
| `TpaManager` | Track pending TPA requests, handle expiry | Static class, `Dictionary<targetId, PendingRequest>`, coroutine expiry |
| `RtpHandler` | Random coordinate generation, ground-level resolution | Static methods, uses `ZoneSystem` + Physics raycast for valid Y |
| `RpcChannels` | Register and implement ZRoutedRpc handlers for TPA | Static patch on `Game.Start`, `ZRoutedRpc.instance.Register()` |
| `FeedbackHelper` | Send colored chat messages back to the local player | Wraps `Chat.instance.AddString()` |

## Recommended Project Structure

```
ValheimEssentials/
├── Plugin.cs                  # BepInEx plugin entry, Harmony init, config
├── CommandRouter.cs           # Harmony patch on Chat.InputText — dispatches all commands
├── FeedbackHelper.cs          # Utility: send colored messages to local chat
│
├── Commands/                  # One handler per command group (optional subfolder)
│   ├── RtpCommand.cs          # /rtp — random teleport
│   ├── HomeCommand.cs         # /sethome /home /delhome /homes
│   ├── BackCommand.cs         # /back
│   └── TpaCommand.cs          # /tpa /tpaccept
│
├── Managers/
│   ├── HomeManager.cs         # Exists — persistence + CRUD for named homes
│   ├── BackManager.cs         # Exists — in-memory last-position tracking
│   └── TpaManager.cs          # To build — pending request state + expiry
│
├── Networking/
│   └── RpcChannels.cs         # Register ZRoutedRpc handlers, TPA cross-client flow
│
└── ValheimEssentials.csproj
```

### Structure Rationale

- **`CommandRouter.cs` at root:** The single Harmony patch that intercepts `Chat.InputText`. Keeping it at the top level signals it is the entry point for all command logic.
- **`Commands/` subfolder:** Each command group owns its own parsing and local execution logic. Avoids a monolithic switch-case that becomes hard to extend.
- **`Managers/` subfolder:** Pure data managers with no Harmony coupling. Already established by `HomeManager.cs` and `BackManager.cs` — follow the pattern.
- **`Networking/` subfolder:** All `ZRoutedRpc` registration and handler code lives here. Isolates networking concerns; makes it easy to reason about what crosses the wire.

## Architectural Patterns

### Pattern 1: Harmony Prefix to Intercept Chat Input

**What:** Patch `Chat.InputText` with a `[HarmonyPrefix]`. If the input text starts with the command prefix (`/`), handle it and `return false` to prevent the message from being sent to other players.

**When to use:** Any command-style mod that needs to hijack player chat without a separate UI.

**Trade-offs:** Simple and widely used in the community. Fragile if Valheim updates rename the method — check method name against decompiled game assemblies after each game update.

**Example:**
```csharp
[HarmonyPatch(typeof(Chat), nameof(Chat.InputText))]
public static class Chat_InputText_Patch
{
    private static bool Prefix(Chat __instance)
    {
        string text = __instance.m_input.text;
        if (!text.StartsWith(Plugin.CommandPrefix.Value))
            return true; // let vanilla handle it

        string[] parts = text.TrimStart('/').Split(' ');
        string cmd = parts[0].ToLowerInvariant();
        string[] args = parts.Length > 1 ? parts[1..] : Array.Empty<string>();

        CommandRouter.Dispatch(cmd, args, Player.m_localPlayer);
        return false; // suppress the chat message
    }
}
```

### Pattern 2: ZRoutedRpc for Cross-Client TPA

**What:** Client sends a TPA request to the server via `ZRoutedRpc`. Server validates, stores the pending request, and sends a notification RPC to the target player. When target accepts, server executes the teleport by invoking a client-side RPC on the requester.

**When to use:** Any action that requires one client affecting another client's game state (TPA, /tpa, cross-player teleport).

**Trade-offs:** Required for correct multiplayer behaviour. Slightly more code than a purely local approach but essential — clients cannot directly manipulate other clients in Valheim.

**Example:**
```csharp
// Registration (patch on Game.Start)
ZRoutedRpc.instance.Register<ZPackage>("VE_TpaRequest",  RpcChannels.RPC_Server_TpaRequest);
ZRoutedRpc.instance.Register<ZPackage>("VE_TpaAccept",   RpcChannels.RPC_Server_TpaAccept);
ZRoutedRpc.instance.Register<ZPackage>("VE_TpaNotify",   RpcChannels.RPC_Client_TpaNotify);
ZRoutedRpc.instance.Register<ZPackage>("VE_TpaExecute",  RpcChannels.RPC_Client_TpaExecute);

// Client sends request to server
ZPackage pkg = new ZPackage();
pkg.Write(targetPlayerName);
ZRoutedRpc.instance.InvokeRoutedRpc(
    ZRoutedRpc.instance.GetServerPeerID(),
    "VE_TpaRequest",
    pkg);

// Server broadcasts teleport command to the requester after acceptance
pkg.SetPos(0);
ZRoutedRpc.instance.InvokeRoutedRPC(requesterPeerId, "VE_TpaExecute", pkg);
```

### Pattern 3: World-Scoped Flat-File Persistence

**What:** Save player data to a text file inside `BepInEx/config/ValheimEssentials/` with the world name embedded in the filename (e.g., `homes_MyWorld.txt`). Load on `ZNet.Start` via a Harmony patch, save on every mutation.

**When to use:** Player data that must survive server restarts. Already implemented in `HomeManager.cs`.

**Trade-offs:** Simple, human-readable, no external dependency. Concurrent writes are not safe if two operations happen in the same frame — fine for a friends server, but use a write-queue if safety becomes a concern.

## Data Flow

### Chat Command Flow (local commands: /rtp, /home, /back)

```
Player types "/rtp" in chat
    ↓
Chat.InputText fires
    ↓
CommandRouter.Prefix() intercepts — returns false (suppresses chat)
    ↓
CommandRouter.Dispatch("rtp", [], localPlayer)
    ↓
RtpCommand.Execute(localPlayer)
    │
    ├── BackManager.SavePosition(localPlayer)   // save current pos first
    ├── RtpHandler.FindValidCoordinate()        // pick random X/Z, raycast Y
    └── localPlayer.TeleportTo(pos, rot, false)
    ↓
FeedbackHelper.SendMessage("Teleported to random location!")
```

### TPA Flow (cross-client: /tpa, /tpaccept)

```
Requester types "/tpa TargetName"
    ↓
CommandRouter → TpaCommand.SendRequest(requester, "TargetName")
    ↓
ZRoutedRpc → server: VE_TpaRequest { requesterName, targetName }
    ↓
Server: TpaManager.StorePendingRequest(target, requester)
    ↓
ZRoutedRpc → target client: VE_TpaNotify { requesterName }
    ↓
Target sees chat: "[requesterName] wants to teleport to you. /tpaccept"
    ↓
Target types "/tpaccept"
    ↓
ZRoutedRpc → server: VE_TpaAccept { targetName }
    ↓
Server: TpaManager.ConsumePendingRequest(target) → get requesterPeerId
    ↓
Server: ZRoutedRpc → requester peer: VE_TpaExecute { targetPosition }
    ↓
Requester client: BackManager.SavePosition(), localPlayer.TeleportTo(targetPos)
```

### Persistence Flow (homes save/load)

```
ZNet.Start fires (Harmony Postfix)
    ↓
HomeManager.Load()  — reads homes_{worldName}.txt into memory

HomeManager.SetHome() / RemoveHome()
    ↓
In-memory mutation → HomeManager.Save() (synchronous write to disk)

ZNet.OnDestroyed fires (Harmony Postfix)
    ↓
BackManager.Clear()   — wipe in-memory last-positions
TpaManager.Clear()    — wipe in-memory pending requests
(HomeManager is already flushed on every write)
```

### Key Data Flows

1. **Command entry:** All commands enter through one Harmony patch (`Chat.InputText`) and are dispatched to command handlers. No command should register its own patch.
2. **Position saving:** `BackManager.SavePosition()` must be called before every `TeleportTo()` invocation, regardless of command. Centralize this in a shared `TeleportHelper.ExecuteTeleport()` wrapper.
3. **TPA state:** Lives only in the server-side `TpaManager`. Clients hold no TPA state; they are purely reactive.

## Scaling Considerations

This mod targets a small private server (typically 2–10 players). Scaling is not a concern; these notes are for completeness.

| Scale | Architecture Adjustments |
|-------|--------------------------|
| 2–10 players (target) | Current flat-file + in-memory approach is correct |
| 50+ players | Replace synchronous `File.WriteAllLines` with async write queue to avoid main-thread stalls |
| 200+ players | Replace flat file with SQLite; in-memory TPA state may need expiry indexed by timestamp for O(1) cleanup |

### Scaling Priorities

1. **First bottleneck:** Synchronous disk writes on `SetHome()`. At low player counts this is imperceptible; at 50+ it could cause momentary hitches on the server thread.
2. **Second bottleneck:** Linear scan of `TpaManager` pending requests for expiry. At 10+ concurrent TPA requests, replace with a sorted expiry queue.

## Anti-Patterns

### Anti-Pattern 1: Per-Command Harmony Patches

**What people do:** Create a separate `[HarmonyPatch(typeof(Chat), "InputText")]` in every command class.

**Why it's wrong:** Multiple Harmony prefixes on the same method execute in priority order; the first one to return `false` silently blocks all others. This causes commands to randomly stop working depending on patch ordering.

**Do this instead:** One `CommandRouter` patch. All command dispatch goes through it.

### Anti-Pattern 2: Client-Side-Only TPA

**What people do:** Handle TPA state entirely on the client that types `/tpa`, using `ZNetScene` to locate the target and teleport directly without server validation.

**Why it's wrong:** In a dedicated server setup, the server holds authoritative position. Direct client-to-client position reads are unreliable and the teleport may land at stale coordinates. In peer-to-peer mode it may work but will break on any dedicated server.

**Do this instead:** Route TPA through the server via `ZRoutedRpc`. Let the server read the target's current `ZDO` position at accept-time.

### Anti-Pattern 3: Using Player Name as Persistent ID

**What people do:** Key `HomeManager` and `BackManager` dictionaries on `player.GetPlayerName()`.

**Why it's wrong:** Player names in Valheim are user-configurable and not guaranteed unique. Two players with the same character name will share the same home file entries.

**Do this instead:** Use `player.GetPlayerID()` (a `long` assigned per character) as the dictionary key. For display purposes use `GetPlayerName()`, but for storage use the numeric ID. Note: the current implementation in the project uses `GetPlayerName()` — this is a known risk that should be addressed before shipping.

### Anti-Pattern 4: Teleporting Without Saving Back Position

**What people do:** Call `player.TeleportTo()` directly in each command handler.

**Why it's wrong:** If `/back` is implemented, it needs to know the position before every teleport. Scattered `TeleportTo` calls mean some paths miss the `BackManager.SavePosition()` call.

**Do this instead:** Route all teleports through a single `TeleportHelper.ExecuteTeleport(player, destination)` wrapper that always saves position first.

## Integration Points

### External Services

| Service | Integration Pattern | Notes |
|---------|---------------------|-------|
| Valheim `Chat` class | Harmony Prefix on `InputText` | Check method name after each game update — it has changed in past patches |
| Valheim `ZNet` class | Harmony Postfix on `Start` and `OnDestroyed` | Used to trigger HomeManager load/unload and BackManager clear |
| Valheim `ZRoutedRpc` | Register handlers in `Game.Start` Prefix patch | Must register on both client and server — even stub handlers — to avoid null reference errors |
| Valheim `ZoneSystem` | Called during `/rtp` coordinate validation | `ZoneSystem.instance.GetGroundHeight()` for Y resolution |
| BepInEx `Paths.ConfigPath` | File persistence root | Produces `BepInEx/config/ValheimEssentials/` — already used in `HomeManager` |

### Internal Boundaries

| Boundary | Communication | Notes |
|----------|---------------|-------|
| `CommandRouter` → command handlers | Direct static method calls | No events needed at this scale |
| Command handlers → `BackManager` | Direct static calls | `SavePosition()` before every `TeleportTo` |
| Command handlers → `HomeManager` | Direct static calls | `Load()` must have been called first |
| `TpaCommand` → `RpcChannels` | Direct static calls to send ZPackage | Client-side only — no server logic in TpaCommand |
| `RpcChannels` → `TpaManager` | Direct static calls | Server-side only — TpaManager state is authoritative on server |
| `FeedbackHelper` → `Chat.instance` | Direct Unity object access | Guard with null check — `Chat.instance` can be null during loading |

## Build Order Implications

The component dependency graph dictates this build sequence:

1. **`Plugin.cs`** (exists) — Entry point. Must exist before anything else compiles.
2. **`HomeManager.cs` + `BackManager.cs`** (exist) — Pure data managers with no dependencies. Fix `GetPlayerName()` → `GetPlayerID()` issue before building on top.
3. **`FeedbackHelper.cs`** — Utility with no dependencies. Needed by every command.
4. **`CommandRouter.cs`** — Depends only on `FeedbackHelper` and command handlers. Build the scaffold (Harmony patch + dispatch table) before filling in commands.
5. **Local commands: `RtpCommand`, `HomeCommand`, `BackCommand`** — No networking. Depend on managers and FeedbackHelper. Build and test independently.
6. **`TpaManager.cs`** — Server-side state. No networking dependency — just a dictionary + expiry logic.
7. **`RpcChannels.cs`** — Depends on `TpaManager`. Wire up ZRoutedRpc registration and handlers last, after all local logic is proven.
8. **`TpaCommand.cs`** — Depends on `RpcChannels`. The client-side entry point for TPA flow.

## Sources

- [M4cs/Valheim-Server-RPC-Guide](https://github.com/M4cs/Valheim-Server-RPC-Guide/blob/master/README.md) — ZRoutedRpc patterns, ZPackage, server validation (HIGH confidence — source code guide)
- [Jotunn RPCs documentation](https://valheim-modding.github.io/Jotunn/tutorials/rpcs.html) — Official Jotunn framework RPC patterns (HIGH confidence — official docs)
- [RandyKnapp/ValheimMods — Getting Started](https://github.com/RandyKnapp/ValheimMods/blob/main/ValheimModding-GettingStarted.md) — BepInEx project structure, Harmony pattern (HIGH confidence)
- [ItsKaa/VChat](https://github.com/ItsKaa/VChat) — Chat mod architecture reference (MEDIUM confidence — structure inferred from README)
- [CrystalFerrai/ValheimMods — BetterChat](https://github.com/CrystalFerrai/ValheimMods/blob/master/BetterChat/BetterChatPlugin.cs) — `InputText` and `OnNewChatMessage` Harmony patch targets (MEDIUM confidence)
- Existing project files: `Plugin.cs`, `BackManager.cs`, `HomeManager.cs` — ground truth for current state (HIGH confidence — direct inspection)

---
*Architecture research for: Valheim BepInEx 5 teleportation/essentials mod*
*Researched: 2026-03-15*
