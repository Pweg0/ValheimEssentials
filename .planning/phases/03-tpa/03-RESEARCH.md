# Phase 3: TPA - Research

**Researched:** 2026-03-15
**Domain:** Valheim ZRoutedRpc cross-client teleport requests, BepInEx 5.x coroutine expiry, server-side player lookup
**Confidence:** HIGH — prior stack/architecture/pitfalls research is solid; TPA-specific ZRoutedRpc patterns verified against Jotunn official docs and M4cs guide. Discretion areas (coroutine vs timer, channel naming) carry MEDIUM confidence since final API shape is implementation-defined.

---

<user_constraints>
## User Constraints (from CONTEXT.md)

### Locked Decisions

**TPA messages (PT-BR):**
- /tpa sent (to requester): `[Essentials] Pedido de TP enviado para <PlayerB>!`
- /tpa received (to target): `[Essentials] <PlayerA> quer se teleportar para você! Use /tpaccept`
- /tpaccept (to requester): `[Essentials] Teleportado para <PlayerB>!`
- /tpaccept (to target): `[Essentials] <PlayerA> foi teleportado para você!`
- /tpa expired (to requester): `[Essentials] Pedido de TP para <PlayerB> expirou`
- /tpa expired (to target): `[Essentials] Pedido de TP de <PlayerA> expirou`
- Both players are notified on all state changes (sent, accepted, expired)

**Expiry timeout:**
- Fixed at 60 seconds (not configurable for now — v2 candidate)
- Both requester and target are notified when request expires

**TPA edge cases:**
- Multiple pending requests: BLOCKED — "Você já tem um pedido pendente!" (wait for expiry)
- Target offline/not found: "Jogador não encontrado ou offline"
- Self-TPA: BLOCKED — "Você não pode se teleportar para si mesmo!"
- /tpaccept with no pending request: friendly error message

**Player name matching:**
- Partial match: /tpa Jo finds "JoJo" if unique match
- Multiple matches: "Múltiplos jogadores encontrados: JoJo, João. Seja mais específico!"
- Case insensitive matching (consistent with all other commands)

### Claude's Discretion

- ZRoutedRpc channel naming and registration
- TpaManager internal data structure (dictionary of pending requests)
- Coroutine vs timer approach for expiry
- Server-side vs client-side request validation
- How to find online players list for matching

### Deferred Ideas (OUT OF SCOPE)

- Configurable TPA timeout (v2 — QOL-02 in REQUIREMENTS.md)
</user_constraints>

---

<phase_requirements>
## Phase Requirements

| ID | Description | Research Support |
|----|-------------|-----------------|
| TPA-01 | User can request teleport to another player with /tpa <player> | ZRoutedRpc VE_TpaRequest flow; client-side partial name match against Player.GetAllPlayers(); server validates and notifies target |
| TPA-02 | Target player can accept with /tpaccept | VE_TpaAccept RPC; server reads target position from ZDO, invokes VE_TpaExecute on requester peer |
| TPA-03 | Unanswered TPA requests expire automatically after a timeout | Unity coroutine in TpaManager; 60s fixed delay; both players notified; dictionary entry removed |
| TPA-04 | TPA works across clients via server-routed RPC (ZRoutedRpc) | All TPA state lives on server; 4-channel RPC design; ZRoutedRpc.InvokeRoutedRpc(peerID, ...) for client delivery |
</phase_requirements>

---

## Summary

Phase 3 adds the `/tpa` and `/tpaccept` cross-client teleport flow. The entire state machine — pending requests, expiry, and teleport execution — runs server-side through `ZRoutedRpc`. Clients are purely reactive: they send RPC triggers and receive notifications or teleport commands. This is the correct Valheim multiplayer architecture: clients own their own physics but cannot directly read or modify another client's position.

The prior architecture research already defines the 4-channel RPC design (`VE_TpaRequest`, `VE_TpaAccept`, `VE_TpaNotify`, `VE_TpaExecute`) and the data flow in full detail. Phase 3 is primarily an integration task: build `TpaManager.cs`, add `RpcChannels.cs` with the four handlers, add two cases to `CommandRouter.Dispatch()`, and wire RPC registration into `ZNet_Start_Patch.Postfix()`.

The highest-risk area is RPC registration timing: handlers must be registered on **both client and server** before any RPC fires, or Valheim will log a warning and drop the packet silently. The second risk is peer ID lookup — finding a connected player's `ZNetPeer` from their display name requires iterating `ZNet.instance.GetPeers()` on the server side, not `Player.GetAllPlayers()` (which is client-only).

**Primary recommendation:** Build `TpaManager` first (pure logic, no networking), then `RpcChannels` (networking wrappers), then hook both into `CommandRouter` and `ZNet_Start_Patch`. Test the RPC registration with a log-only ping before attaching full TPA logic.

---

## Standard Stack

### Core (no additions needed)

All libraries required for Phase 3 are already present in the project.

| Library | Version | Purpose | Why Standard |
|---------|---------|---------|--------------|
| BepInEx 5.4.23.3 | 5.4.23.3 | Mod loader, Harmony bootstrap | Already in project — standard Valheim mod loader |
| HarmonyX (0Harmony.dll) | bundled | Harmony patches on Chat.InputText, ZNet.Start | Already in project — single CommandRouter patch pattern locked from Phase 1 |
| UnityEngine / UnityEngine.CoreModule | game-bundled | Coroutines (StartCoroutine), Vector3, Quaternion | Already referenced — coroutines needed for 60s TPA expiry |
| assembly_valheim.dll | local install | ZRoutedRpc, ZPackage, ZNet, ZNetPeer, Player | Already referenced — exposes all TPA-needed APIs |

**No new NuGet packages or DLLs are needed for Phase 3.**

### Key Game APIs for TPA

| API | Type | Purpose |
|-----|------|---------|
| `ZRoutedRpc.instance.Register<ZPackage>(name, handler)` | Registration | Register RPC channels so Valheim routes packets to handlers |
| `ZRoutedRpc.instance.InvokeRoutedRpc(peerID, name, pkg)` | Invocation | Send RPC to a specific peer (0L = server) |
| `ZRoutedRpc.instance.GetServerPeerID()` | Lookup | Returns the server's peer ID for client→server calls |
| `ZNet.instance.GetPeers()` | Enumeration | Server-side: iterate all connected ZNetPeer objects |
| `ZNetPeer.m_playerName` | String | Display name of connected peer for name matching |
| `ZNetPeer.m_uid` | Long | Peer's UID — used as target for InvokeRoutedRpc |
| `ZNetPeer.m_characterID` | ZDOID | Used to look up the peer's ZDO for position reading |
| `ZDOMan.instance.GetZDO(zdoid)` | Lookup | Get the ZDO (networked game object) for a peer's character |
| `ZDO.GetPosition()` | Vector3 | Read target player's current world position from their ZDO |
| `ZPackage` | Serialization | Write/read typed data (string, long, Vector3) over RPC |
| `Plugin.Instance.StartCoroutine(...)` | Unity | Start the 60s expiry coroutine (requires MonoBehaviour instance) |

---

## Architecture Patterns

### Recommended File Structure for Phase 3

```
ValheimEssentials/
├── Plugin.cs               (exists — no changes needed)
├── CommandRouter.cs        (exists — add cases "tpa" and "tpaccept")
├── FeedbackHelper.cs       (exists — no changes needed)
├── TeleportHelper.cs       (exists — called by RpcChannels for final teleport)
├── HomeManager.cs          (exists — no changes needed)
├── BackManager.cs          (exists — called by RpcChannels before teleport)
├── TpaManager.cs           (NEW — pending request state + expiry coroutines)
└── RpcChannels.cs          (NEW — ZRoutedRpc registration + 4 handler methods)
```

No subdirectory reorganization is needed. Both new files follow the same static-class pattern as HomeManager and BackManager.

### Pattern 1: TpaManager — Pending Request State

**What:** A static class holding a `Dictionary<long, PendingRequest>` keyed by the **requester's** player ID (long from `GetPlayerID()`). Each entry holds the requester's peer UID, the target's peer UID, both display names, and a `DateTime` expiry timestamp.

**Why keyed by requester ID:** The locked decision says "Você já tem um pedido pendente!" — so we need to look up by requester to enforce the one-active-request-per-requester rule. Keying by target would make that check O(n); keying by requester makes it O(1).

**Data structure:**

```csharp
// Source: project architecture research + CONTEXT.md decisions
public struct PendingRequest
{
    public long RequesterPlayerId;  // GetPlayerID() — for duplicate guard
    public long RequesterPeerUid;   // ZNetPeer.m_uid — for RPC delivery
    public string RequesterName;    // display name for messages
    public long TargetPeerUid;      // ZNetPeer.m_uid — for notification
    public string TargetName;       // display name for messages
    public DateTime ExpiresAt;      // DateTime.UtcNow + 60s
}

// Dictionary keyed by requester's player ID
private static readonly Dictionary<long, PendingRequest> _pending = new();
```

**Key operations:**
- `TryAddRequest(...)` — adds if no duplicate; returns false if requester already has one pending
- `TryConsumeByTarget(targetPeerUid, out PendingRequest req)` — for /tpaccept; finds and removes the request where TargetPeerUid matches
- `Remove(requesterPlayerId)` — called by expiry coroutine
- `HasPendingFromRequester(requesterPlayerId)` — duplicate guard

### Pattern 2: RPC Channel Design

**What:** Four named ZRoutedRpc channels for the TPA flow. All channel names are prefixed `VE_` to avoid collision with other mods or future Valheim additions.

| Channel | Direction | Payload | Purpose |
|---------|-----------|---------|---------|
| `VE_TpaRequest` | client → server | requesterName (string), targetNameQuery (string) | Client sends the /tpa command |
| `VE_TpaNotify` | server → target client | requesterName (string) | Tell target someone wants to TP to them |
| `VE_TpaAccept` | client → server | (empty or targetName) | Client sends the /tpaccept command |
| `VE_TpaExecute` | server → requester client | targetPosition (Vector3), targetName (string) | Tell requester to teleport and show confirmation |
| `VE_TpaExpireRequester` | server → requester client | targetName (string) | Notify requester their request expired |
| `VE_TpaExpireTarget` | server → target client | requesterName (string) | Notify target the request against them expired |

Note: expiry needs two separate notification channels (or a shared channel with a type byte) because both peers need a message. Simplest approach: two channels, each carrying only the other person's name.

**Registration — where and when:**

```csharp
// Source: ARCHITECTURE.md — ZNet_Start_Patch.Postfix() is already the hook
// Add alongside HomeManager.Load() in the existing ZNet_Start_Patch
[HarmonyPatch(typeof(ZNet), nameof(ZNet.Start))]
public static class ZNet_Start_Patch
{
    private static void Postfix()
    {
        HomeManager.Load();
        RpcChannels.Register();   // ADD THIS LINE
        Plugin.Log.LogInfo("[ValheimEssentials] Dados de homes carregados e RPCs registrados.");
    }
}
```

```csharp
// RpcChannels.Register() — called from ZNet_Start_Patch.Postfix()
public static void Register()
{
    ZRoutedRpc.instance.Register<ZPackage>("VE_TpaRequest",        RPC_Server_TpaRequest);
    ZRoutedRpc.instance.Register<ZPackage>("VE_TpaNotify",         RPC_Client_TpaNotify);
    ZRoutedRpc.instance.Register<ZPackage>("VE_TpaAccept",         RPC_Server_TpaAccept);
    ZRoutedRpc.instance.Register<ZPackage>("VE_TpaExecute",        RPC_Client_TpaExecute);
    ZRoutedRpc.instance.Register<ZPackage>("VE_TpaExpireRequester",RPC_Client_TpaExpireRequester);
    ZRoutedRpc.instance.Register<ZPackage>("VE_TpaExpireTarget",   RPC_Client_TpaExpireTarget);
}
```

**Critical:** All channels must be registered on **both client and server** on every `ZNet.Start`. Registration is idempotent in Valheim — calling Register twice on the same name is safe.

### Pattern 3: Coroutine Expiry (Recommended over System.Threading.Timer)

**Recommendation: Unity coroutine via `Plugin.Instance.StartCoroutine()`.**

**Why coroutine over System.Threading.Timer:**
- Valheim game code is not thread-safe. `System.Threading.Timer` callbacks fire on a thread pool thread, which means any access to `ZRoutedRpc.instance`, `ZNet.instance`, or game objects from the timer callback can race with the main thread and cause NREs or data corruption.
- Unity coroutines run on the main thread via the Unity scheduler — safe to call game APIs directly.
- The coroutine approach is the established Valheim mod pattern (visible in multiple community mods).

**Expiry coroutine pattern:**

```csharp
// Source: Unity coroutine pattern — standard Valheim mod approach
private static IEnumerator ExpireAfterDelay(long requesterPlayerId, float delaySeconds)
{
    yield return new WaitForSeconds(delaySeconds);

    if (!TpaManager.TryGetPending(requesterPlayerId, out PendingRequest req))
        yield break; // already consumed by /tpaccept

    TpaManager.Remove(requesterPlayerId);

    // Notify both parties via RPC
    ZPackage pkgR = new ZPackage();
    pkgR.Write(req.TargetName);
    ZRoutedRpc.instance.InvokeRoutedRpc(req.RequesterPeerUid, "VE_TpaExpireRequester", pkgR);

    ZPackage pkgT = new ZPackage();
    pkgT.Write(req.RequesterName);
    ZRoutedRpc.instance.InvokeRoutedRpc(req.TargetPeerUid, "VE_TpaExpireTarget", pkgT);
}

// Called after storing a new pending request:
Plugin.Instance.StartCoroutine(ExpireAfterDelay(req.RequesterPlayerId, 60f));
```

**Note:** `Plugin.Instance` is the `BaseUnityPlugin` singleton — already exposed as `public static Plugin Instance` in `Plugin.cs`. Coroutines require a live `MonoBehaviour`, and `Plugin` is the correct one to use.

### Pattern 4: Server-Side Player Lookup by Name

**Problem:** The client sends `targetNameQuery` (a string the user typed). The server must match it to a connected `ZNetPeer`.

**Use `ZNet.instance.GetPeers()`** on the server-side RPC handler — this returns `List<ZNetPeer>`. Peer objects have `.m_playerName` for display name matching.

**Do NOT use `Player.GetAllPlayers()`** in the server-side RPC handler. `Player.GetAllPlayers()` is a client-side registry of `Player` MonoBehaviour instances — on a dedicated server the list may be empty or contain only the server's own phantom player. `ZNet.instance.GetPeers()` is the authoritative connected-peer list on the server.

**Partial match algorithm:**

```csharp
// Source: CONTEXT.md locked decision — case-insensitive partial match
public static List<ZNetPeer> FindByNameQuery(string query)
{
    string q = query.ToLowerInvariant();
    var peers = ZNet.instance.GetPeers();
    return peers.Where(p =>
        p.m_playerName.ToLowerInvariant().Contains(q)).ToList();
}
```

- If result count == 1: proceed
- If result count == 0: send "Jogador não encontrado ou offline" back to requester
- If result count > 1: send "Múltiplos jogadores encontrados: X, Y. Seja mais específico!" back to requester

**Sending feedback to requester from server:** The requester's peer UID is available as the `sender` argument in the RPC handler signature:

```csharp
// Server-side RPC handler signature
private static void RPC_Server_TpaRequest(long sender, ZPackage pkg)
{
    // 'sender' is the requester's ZNetPeer.m_uid — use for feedback RPCs
}
```

### Pattern 5: Reading Target Position from ZDO (for /tpaccept execution)

When the target accepts, the server needs the target's current world position. **Do not trust the position sent in any RPC payload** — always read from the ZDO (authoritative server-side game object state).

```csharp
// Source: ARCHITECTURE.md data flow + Valheim ZDO pattern
ZNetPeer targetPeer = ZNet.instance.GetPeer(req.TargetPeerUid);
if (targetPeer == null) { /* handle peer disconnected */ return; }

ZDO targetZdo = ZDOMan.instance.GetZDO(targetPeer.m_characterID);
if (targetZdo == null) { /* handle ZDO not loaded */ return; }

Vector3 targetPos = targetZdo.GetPosition();
```

### Pattern 6: CommandRouter Integration

Add two cases to the existing `CommandRouter.Dispatch()` switch in `CommandRouter.cs`:

```csharp
case "tpa":
{
    Player player = Player.m_localPlayer;
    if (player == null) return;
    if (args.Length == 0)
    {
        FeedbackHelper.SendError("Uso: /tpa <jogador>");
        return;
    }
    // Self-TPA guard (client-side fast-fail)
    if (args[0].Equals(player.GetPlayerName(), StringComparison.OrdinalIgnoreCase))
    {
        FeedbackHelper.SendError("Você não pode se teleportar para si mesmo!");
        return;
    }
    RpcChannels.SendTpaRequest(player, string.Join(" ", args));
    break;
}

case "tpaccept":
{
    Player player = Player.m_localPlayer;
    if (player == null) return;
    RpcChannels.SendTpaAccept(player);
    break;
}
```

**Note on self-TPA guard:** The exact-name self check is done client-side as a fast-fail. The server will also implicitly reject it (sender == target peer), but client-side feedback is faster and avoids a round trip.

### Anti-Patterns to Avoid

- **Storing TPA state on the client:** TPA state lives exclusively in `TpaManager` on the server process. Clients hold zero state. (ARCHITECTURE.md Anti-Pattern 2)
- **Using `Player.GetAllPlayers()` server-side:** Empty on dedicated servers. Use `ZNet.instance.GetPeers()` instead.
- **Calling `ZRoutedRpc.instance.InvokeRoutedRpc(0L, ...)` to reach all clients:** The `0L` target is the server, not a broadcast. To send to a specific client, use the peer's `m_uid`. To broadcast, iterate peers and send individually.
- **Registering RPCs in `Plugin.Awake()`:** `ZRoutedRpc.instance` is null at Awake time — it exists only after `ZNet.Start`. Always register in the `ZNet_Start_Patch.Postfix()` hook.
- **Using `System.Threading.Timer` for expiry:** Not thread-safe with Unity game objects. Use Unity coroutine via `Plugin.Instance.StartCoroutine()`.
- **Sending target position in the /tpaccept RPC payload:** Never trust client-provided position. Always read from the target's ZDO server-side at accept time.

---

## Don't Hand-Roll

| Problem | Don't Build | Use Instead | Why |
|---------|-------------|-------------|-----|
| Cross-client message delivery | Custom TCP socket or Unity NetworkManager | `ZRoutedRpc` + `ZPackage` | Already the game's networking layer; handles P2P and dedicated server transparently |
| Expiry scheduling | `System.Threading.Timer` | Unity coroutine (`WaitForSeconds`) | Timer fires off main thread — unsafe for Unity/Valheim game object access |
| Player position serialization | Manual float serialization | `ZPackage.Write(Vector3)` | ZPackage has a built-in Vector3 write/read method |
| Authoritative player position | Client-reported Vector3 in RPC | `ZDOMan.instance.GetZDO(peer.m_characterID).GetPosition()` | ZDO is the server-authoritative position; client-reported is stale and spoofable |
| Online player enumeration | Scanning `Player.GetAllPlayers()` | `ZNet.instance.GetPeers()` | GetAllPlayers is client-side only; GetPeers is authoritative on both dedicated and P2P |

---

## Common Pitfalls

### Pitfall 1: RPC Registered on Client But Not Server (or Vice Versa)

**What goes wrong:** If `VE_TpaRequest` is only registered on clients and not the server, the server receives the packet but has no handler — Valheim logs "Failed to find handler for RPC VE_TpaRequest" and silently drops it. TPA appears to do nothing.

**Why it happens:** Developers register RPCs in a client-only patch (e.g., inside a `Chat` hook postfix) rather than in `ZNet.Start` which fires on both sides.

**How to avoid:** Register all channels in `ZNet_Start_Patch.Postfix()` which fires on both the client and the server process. Registration is idempotent — safe to call on every ZNet.Start.

**Warning signs:** No error from /tpa, target receives no notification, BepInEx log shows "Failed to find handler" for VE_ channels.

### Pitfall 2: Peer Disconnects Between /tpa and /tpaccept

**What goes wrong:** Target player logs out after receiving the TPA request but before typing /tpaccept. When the expiry coroutine fires 60s later, `ZNet.instance.GetPeer(req.TargetPeerUid)` returns null. Unchecked, this throws a NRE.

**How to avoid:** In the expiry coroutine and in `RPC_Server_TpaAccept`, always null-check `GetPeer(peerUid)` before attempting to send notification RPCs. If peer is gone, silently remove the pending request and only notify the remaining connected party.

**Warning signs:** NRE in BepInEx log 60 seconds after a player disconnects while a TPA was pending.

### Pitfall 3: /tpaccept Lookup Must Match by Target, Not Requester

**What goes wrong:** If `TpaManager._pending` is keyed by requester player ID, then `/tpaccept` (typed by the **target**) must search for entries where `TargetPeerUid` matches the sender. A naive `_pending.TryGetValue(senderPlayerId, ...)` will never find it.

**How to avoid:** Implement `TryConsumeByTarget(long targetPeerUid, out PendingRequest req)` as a linear scan over `_pending.Values`. At private-server scale (2–10 players), O(n) is fine.

**Warning signs:** /tpaccept always returns "Nenhum pedido de TP pendente para você!" even when a request exists.

### Pitfall 4: ZPackage Read Order Must Match Write Order

**What goes wrong:** ZPackage serialization is positional. If `RPC_Server_TpaRequest` writes `(requesterName, targetQuery)` but the handler reads `(targetQuery, requesterName)`, the name lookup will fail with a garbage query string.

**How to avoid:** Document the payload schema for each channel with a comment next to `Register()`. Write and read in identical order. Add a version byte as the first field if future expansion is expected.

**Warning signs:** Name match fails with obviously wrong strings; ArgumentOutOfRangeException inside a Read call.

### Pitfall 5: Duplicate Coroutine on Rapid Re-Request

**What goes wrong:** Player A sends /tpa to Player B, it expires, and 5 seconds later sends another. If the first coroutine somehow outlived the expiry (e.g., server lag), two coroutines may now be running for the same requester. Both fire at their respective timeouts and try to expire/notify an already-removed request.

**How to avoid:** In the expiry coroutine, check `TpaManager.TryGetPending(requesterPlayerId, ...)` before acting. If the entry is gone (already consumed by /tpaccept or a previous expiry), `yield break` immediately. The duplicate-request guard (`TryAddRequest` returning false if one is already pending) also prevents a second request from being stored while the first coroutine is still running.

---

## Code Examples

### Full TPA Flow — Server-Side Request Handler

```csharp
// Source: ARCHITECTURE.md Pattern 2 + Valheim modding wiki ZRoutedRpc reference
private static void RPC_Server_TpaRequest(long sender, ZPackage pkg)
{
    // 1. Deserialize (write order: requesterName, targetQuery)
    string requesterName = pkg.ReadString();
    string targetQuery   = pkg.ReadString();

    // 2. Find target peer on server
    var matches = FindByNameQuery(targetQuery);  // ZNet.instance.GetPeers() search

    if (matches.Count == 0)
    {
        ZPackage errPkg = new ZPackage();
        errPkg.Write("Jogador não encontrado ou offline");
        ZRoutedRpc.instance.InvokeRoutedRpc(sender, "VE_TpaNotify", errPkg);
        return;
    }
    if (matches.Count > 1)
    {
        string names = string.Join(", ", matches.Select(p => p.m_playerName));
        ZPackage errPkg = new ZPackage();
        errPkg.Write($"Múltiplos jogadores encontrados: {names}. Seja mais específico!");
        ZRoutedRpc.instance.InvokeRoutedRpc(sender, "VE_TpaNotify", errPkg);
        return;
    }

    ZNetPeer targetPeer = matches[0];

    // 3. Find requester's player ID for duplicate guard
    ZNetPeer requesterPeer = ZNet.instance.GetPeer(sender);
    if (requesterPeer == null) return;
    // Note: GetPlayerID equivalent on server — use m_uid as key if GetPlayerID unavailable
    // Research note: server-side player ID retrieval via ZNetPeer.m_characterID ZDOID or
    // m_uid as a stable in-session key. See Open Questions #1.
    long requesterKey = sender; // use peer UID as key (see Open Questions #1)

    // 4. Duplicate guard
    if (TpaManager.HasPendingFromRequester(requesterKey))
    {
        ZPackage errPkg = new ZPackage();
        errPkg.Write("Você já tem um pedido pendente!");
        ZRoutedRpc.instance.InvokeRoutedRpc(sender, "VE_TpaNotify", errPkg);
        return;
    }

    // 5. Self-TPA guard (server-side belt-and-suspenders)
    if (targetPeer.m_uid == sender) return;

    // 6. Store pending request
    var req = new TpaManager.PendingRequest
    {
        RequesterPeerUid = sender,
        RequesterName    = requesterPeer.m_playerName,
        TargetPeerUid    = targetPeer.m_uid,
        TargetName       = targetPeer.m_playerName,
        ExpiresAt        = DateTime.UtcNow.AddSeconds(60)
    };
    TpaManager.AddRequest(requesterKey, req);

    // 7. Notify target
    ZPackage notifyPkg = new ZPackage();
    notifyPkg.Write(requesterName);
    ZRoutedRpc.instance.InvokeRoutedRpc(targetPeer.m_uid, "VE_TpaNotify", notifyPkg);

    // 8. Confirm to requester (sent feedback)
    ZPackage confirmPkg = new ZPackage();
    confirmPkg.Write(targetPeer.m_playerName);
    ZRoutedRpc.instance.InvokeRoutedRpc(sender, "VE_TpaNotify", confirmPkg);
    // Note: VE_TpaNotify used for both "sent" and "received" notifications with
    // different content — OR use a separate VE_TpaConfirm channel for clarity.
    // See Open Questions #2.

    // 9. Start expiry coroutine
    Plugin.Instance.StartCoroutine(TpaManager.ExpireAfterDelay(requesterKey, 60f));
}
```

### ZPackage Write/Read for Vector3

```csharp
// ZPackage has built-in Vector3 support
// Write:
ZPackage pkg = new ZPackage();
pkg.Write(targetPos);          // Vector3 — built-in ZPackage.Write(Vector3)
pkg.Write(targetName);         // string

// Read:
Vector3 pos  = pkg.ReadVector3();
string name  = pkg.ReadString();
```

### Client-Side TPA Request Sender

```csharp
// Called from CommandRouter "tpa" case — runs on client
public static void SendTpaRequest(Player player, string targetQuery)
{
    ZPackage pkg = new ZPackage();
    pkg.Write(player.GetPlayerName());   // requesterName
    pkg.Write(targetQuery);              // targetNameQuery
    ZRoutedRpc.instance.InvokeRoutedRpc(
        ZRoutedRpc.instance.GetServerPeerID(),
        "VE_TpaRequest",
        pkg);
    FeedbackHelper.Send($"Pedido de TP enviado para <color=yellow>{targetQuery}</color>!");
}
```

### Client Receives Teleport Command (VE_TpaExecute Handler)

```csharp
// Runs on requester's client — executes the actual teleport
private static void RPC_Client_TpaExecute(long sender, ZPackage pkg)
{
    Vector3 targetPos = pkg.ReadVector3();
    string targetName = pkg.ReadString();

    Player player = Player.m_localPlayer;
    if (player == null) return;

    TeleportHelper.Teleport(player, targetPos);  // saves /back position + distantTeleport:true
    FeedbackHelper.Send($"Teleportado para <color=yellow>{targetName}</color>!");
}
```

---

## State of the Art

| Old Approach | Current Approach | Impact |
|--------------|------------------|--------|
| Jotunn CustomRPC for cross-client messages | Vanilla `ZRoutedRpc` + `ZPackage` | No Jotunn dependency; simpler install |
| Per-command Harmony patches on Chat | Single CommandRouter dispatch table | No patch-ordering conflicts |
| Player name as dictionary key | `player.GetPlayerID()` (long) | No name-collision bugs — already fixed in existing codebase |
| System.Threading.Timer for expiry | Unity coroutine `WaitForSeconds` | Thread-safe — runs on main Unity thread |

---

## Open Questions

1. **Server-side requester player ID for dictionary key**
   - What we know: On the client, `player.GetPlayerID()` returns a stable long (SteamID-based). On the server, the equivalent value is accessed via the peer's ZDO or character data — but the exact API path (`ZNetPeer.m_characterID` is a ZDOID struct, not directly a long player ID).
   - What's unclear: Whether `ZNetPeer.m_uid` is stable enough to use as the TpaManager dictionary key for the session, or whether `GetPlayerID()` equivalent is accessible from the server side.
   - Recommendation: Use `ZNetPeer.m_uid` (the session peer UID, a long) as the in-memory TpaManager key for Phase 3. It is stable for the duration of a connection and sufficient for duplicate-request detection within a session. If player ID is needed for cross-session identity, defer to v2.

2. **Single VE_TpaNotify channel vs separate confirm/notify channels**
   - What we know: The locked messages distinguish "sent" (to requester) vs "received" (to target) feedback. Using a single `VE_TpaNotify` for both requires the client handler to infer which message applies from context — or include a type byte in the payload.
   - What's unclear: Whether the extra complexity of a second channel is worth the clarity.
   - Recommendation: Use two distinct channels: `VE_TpaNotify` (target receives a request) and `VE_TpaFeedback` (requester gets confirmations, errors, and expiry notices). This keeps client handlers simple and the payloads unambiguous.

3. **ZDO availability at /tpaccept time on busy servers**
   - What we know: `ZDOMan.instance.GetZDO(targetPeer.m_characterID)` can theoretically return null if the ZDO is not yet loaded on the server (distant/unloaded area).
   - What's unclear: In practice on a small private server, the target's ZDO is almost always loaded since they are actively playing.
   - Recommendation: Add a null check and return an error to both parties ("Erro ao obter posição do jogador. Tente novamente.") if ZDO is null. This is a defensive guard for the rare case.

---

## Validation Architecture

### Test Framework

| Property | Value |
|----------|-------|
| Framework | Manual in-game testing (no automated test infrastructure detected) |
| Config file | none |
| Quick run command | Build mod (`dotnet build`), deploy DLL, launch game |
| Full suite command | Host a local session + dedicated server test per success criteria |

No automated test framework (xUnit, NUnit, etc.) is present in this project. Valheim mod testing requires a live game instance. Validation is manual in-game.

### Phase Requirements → Test Map

| Req ID | Behavior | Test Type | Automated Command | File Exists? |
|--------|----------|-----------|-------------------|-------------|
| TPA-01 | /tpa PlayerB sends request; both players see correct PT-BR messages | manual | `dotnet build` then in-game test | ❌ Wave 0 |
| TPA-02 | /tpaccept moves Player A to Player B's location | manual | `dotnet build` then in-game test | ❌ Wave 0 |
| TPA-03 | Request disappears after 60s with no memory leak; both notified | manual | `dotnet build` then in-game test (wait 60s) | ❌ Wave 0 |
| TPA-04 | TPA works on dedicated server (both players teleported correctly) | manual | Deploy to dedicated server, two clients | ❌ Wave 0 |

### Sampling Rate

- **Per task commit:** `dotnet build` — confirms compilation, no runtime errors introduced
- **Per wave merge:** Host session test — run all TPA flows in-game (happy path + edge cases)
- **Phase gate:** Dedicated server test with two clients before `/gsd:verify-work`

### Wave 0 Gaps

- [ ] `TpaManager.cs` — must exist before any RPC handler can reference it
- [ ] `RpcChannels.cs` — must exist before ZNet_Start_Patch can call `Register()`
- [ ] Manual test checklist document (in `.planning/phases/03-tpa/`) covering all 4 TPA scenarios

---

## Sources

### Primary (HIGH confidence)
- `.planning/research/ARCHITECTURE.md` — TPA flow diagram, RPC channel design, ZRoutedRpc registration pattern
- `.planning/research/STACK.md` — ZRoutedRpc API, ZNet.GetPeers(), ZPackage serialization
- `.planning/research/PITFALLS.md` — RPC registration timing, peer ID lookup, coroutine vs timer
- Existing source files (`Plugin.cs`, `CommandRouter.cs`, `FeedbackHelper.cs`, `TeleportHelper.cs`, `BackManager.cs`, `HomeManager.cs`) — ground truth for integration points
- [Jotunn RPC Tutorial](https://valheim-modding.github.io/Jotunn/tutorials/rpcs.html) — confirmed ZRoutedRpc.Register pattern, ZPackage typed writes

### Secondary (MEDIUM confidence)
- [M4cs/Valheim-Server-RPC-Guide](https://github.com/M4cs/Valheim-Server-RPC-Guide/blob/master/README.md) — Server validation pattern, sender parameter in handler signature, GetPeers() enumeration
- [Valheim Modding Wiki RPC Reference](https://github.com/Valheim-Modding/Wiki/wiki/RPC-System-Reference-Sheet) — InvokeRoutedRpc overloads, GetServerPeerID()

### Tertiary (LOW confidence — needs in-game validation)
- ZNetPeer.m_characterID → ZDO path: inferred from community examples; exact nullability behavior under load not verified
- Unity coroutine thread-safety for ZRoutedRpc calls: community pattern consensus but not explicitly documented in official Valheim docs

---

## Metadata

**Confidence breakdown:**
- Standard stack: HIGH — no new dependencies; all APIs verified in prior research
- Architecture (RPC channels, flow): HIGH — matches ARCHITECTURE.md which was researched against official sources
- TpaManager data structure: HIGH — straightforward dictionary pattern consistent with existing managers
- Coroutine expiry: MEDIUM — recommended pattern is community-established but ZRoutedRpc callback threading is not officially documented
- ZDO position read: MEDIUM — API is correct; null-safety behavior under edge cases is inferred

**Research date:** 2026-03-15
**Valid until:** 2026-04-15 (30 days — Valheim modding APIs are relatively stable; check after any game update)
