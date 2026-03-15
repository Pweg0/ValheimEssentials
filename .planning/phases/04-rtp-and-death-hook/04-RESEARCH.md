# Phase 4: RTP and Death Hook - Research

**Researched:** 2026-03-15
**Domain:** Valheim BepInEx mod — random teleport (/rtp) with terrain validation, and Harmony death hook for /back
**Confidence:** MEDIUM — Valheim internal APIs verified via decompiled sources; exact method signatures confirmed; death hook target confirmed as `Character.OnDeath`.

---

<user_constraints>
## User Constraints (from CONTEXT.md)

### Locked Decisions

**RTP messages (PT-BR)**
- /rtp success: `[Essentials] Teleportado para uma posição aleatória!` (no coordinates)
- /rtp failure (no safe position): `[Essentials] Não foi possível encontrar uma posição segura. Tente novamente!`

**RTP safety**
- Must avoid ocean — only teleport to land (solid ground)
- Max 30 attempts to find a safe position before giving up with failure message
- Uses `distantTeleport: true` via TeleportHelper (already established)

**RTP range**
- Change defaults: RtpMinRange = 1000, RtpMaxRange = 5000 (user wants further range)
- Still configurable via BepInEx config

**/back on death**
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

### Deferred Ideas (OUT OF SCOPE)
None — discussion stayed within phase scope
</user_constraints>

---

<phase_requirements>
## Phase Requirements

| ID | Description | Research Support |
|----|-------------|-----------------|
| RTP-01 | User can teleport to a random valid world coordinate with /rtp | CommandRouter case "rtp" + RtpManager.FindSafePosition() |
| RTP-02 | Random position avoids ocean and uses safe terrain height | Heightmap.GetBiome() ocean check + ZoneSystem.instance.GetSolidHeight() for Y coord |
| RTP-03 | Uses distantTeleport flag to handle unloaded zones properly | TeleportHelper.Teleport() already uses distantTeleport:true — no change needed |
| BACK-03 | Last position is saved on player death | Harmony Postfix on Character.OnDeath; BackManager refactor to store PositionType |
</phase_requirements>

---

## Summary

Phase 4 has two independent deliverables: the `/rtp` command (random land teleport) and the death hook (saves position to BackManager so `/back` works after death). Both build directly on existing infrastructure — `TeleportHelper`, `BackManager`, `FeedbackHelper`, and `CommandRouter` — with no new dependency requirements.

The critical API questions are now resolved. The death hook should target `Character.OnDeath` (not `Player.OnDeath`) because `OnDeath` is defined on the `Character` base class. The terrain validation stack uses `ZoneSystem.instance.GetSolidHeight(x, z, out float height)` for the ground Y coordinate combined with `Heightmap.GetBiome(Vector3 point)` to detect and reject ocean biome positions. An alternative pattern — checking `GetSolidHeight` return value for ocean (height at or below water level ~30f) — is also viable and avoids the biome API.

`BackManager` needs a small refactor: add a `PositionType` enum (`Death` / `Teleport`), store it alongside the position, and surface it through `GetLastPosition` so the `back` handler in `CommandRouter` can select the correct PT-BR feedback message.

**Primary recommendation:** Implement in two waves — Wave 1: BackManager refactor + death hook (BACK-03). Wave 2: RTP command + terrain validation (RTP-01, RTP-02, RTP-03). Death hook is simpler and de-risks the BackManager refactor before building RTP on top of it.

---

## Standard Stack

### Core (no new packages — all already in project)

| Library | Version | Purpose | Why Standard |
|---------|---------|---------|--------------|
| HarmonyX | bundled with BepInEx 5.4.23.3 | Postfix patch on Character.OnDeath | Only patching mechanism; already used in the project |
| BepInEx 5.4.23.3 | current | Plugin host, config | Already in use |
| UnityEngine | bundled | Vector3, Random, Quaternion | Already in use |
| assembly_valheim.dll | v0.221.12 | ZoneSystem, Heightmap, Character APIs | Already referenced |

**No new packages required for this phase.**

---

## Architecture Patterns

### Recommended Project Structure (additions only)

```
ValheimEssentials/
├── BackManager.cs          MODIFY — add PositionType enum, store type alongside Vector3
├── CommandRouter.cs        MODIFY — add case "rtp", update case "back" to use PositionType
├── Plugin.cs               MODIFY — update RtpMinRange default 500->1000, RtpMaxRange 3000->5000
└── RtpManager.cs           NEW — static class, FindSafePosition() logic only
```

`RtpManager.cs` is a new static class responsible solely for generating a safe random coordinate. It is kept separate from `CommandRouter` to keep the coordinate-search logic independently testable and readable.

---

### Pattern 1: BackManager PositionType Refactor

**What:** Add a `PositionType` enum and a second dictionary (or a struct pairing) so `GetLastPosition` can report whether the saved position came from a death or a teleport.

**When to use:** Every time `SavePosition` is called.

**Recommended implementation (enum + dual dictionary approach):**

```csharp
// Source: project convention — matches existing BackManager pattern
public enum PositionType { Teleport, Death }

private static readonly Dictionary<string, Vector3>      LastPositions = new();
private static readonly Dictionary<string, PositionType> LastTypes     = new();

public static void SavePosition(Player player, PositionType type = PositionType.Teleport)
{
    string id = player.GetPlayerID().ToString();
    LastPositions[id] = player.transform.position;
    LastTypes[id]     = type;
}

public static Vector3? GetLastPosition(Player player, out PositionType type)
{
    string id = player.GetPlayerID().ToString();
    type = PositionType.Teleport; // default
    if (LastPositions.TryGetValue(id, out Vector3 pos))
    {
        LastTypes.TryGetValue(id, out type);
        return pos;
    }
    return null;
}
```

The `out PositionType` overload is additive. The original `GetLastPosition(Player)` can remain as a convenience overload calling the new one and discarding the type, to avoid breaking any existing callers.

**TeleportHelper stays unchanged** — its existing `SavePosition(player)` call implicitly uses `PositionType.Teleport` (default parameter value).

---

### Pattern 2: Death Hook — Harmony Postfix on Character.OnDeath

**What:** `Character.OnDeath()` is the correct patch target. It is a `public void` method on the `Character` base class (confirmed via decompiled `Character.cs`). `Player` inherits from `Character` — patching `Character.OnDeath` catches player deaths.

**Why Postfix, not Prefix:** At the Postfix point the death has already processed. The player's `transform.position` is still valid (the GameObject is not destroyed immediately). The pre-death position is what we need for `/back`, and it is correct at this point.

**Critical guard:** Inside the Postfix, check `__instance is Player` before acting. This patch fires for ALL characters (enemies, NPCs) — without the guard, BackManager will be called for every creature death in the game.

```csharp
// Source: Harmony pattern; Character.OnDeath confirmed public void in assembly_valheim v0.221.12
[HarmonyPatch(typeof(Character), "OnDeath")]
public static class Character_OnDeath_Patch
{
    private static void Postfix(Character __instance)
    {
        // Only handle player deaths, not monsters/NPCs
        Player player = __instance as Player;
        if (player == null) return;

        // Only for the local player (client-side patch)
        if (player != Player.m_localPlayer) return;

        BackManager.SavePosition(player, BackManager.PositionType.Death);
        FeedbackHelper.Send("Posição de morte salva. Use /back para voltar!");
    }
}
```

**Important nuance on timing:** `OnDeath` fires before the player respawns. The position saved is the death location. This is exactly what is needed.

**Patch location:** Add this as a new patch class inside `CommandRouter.cs` (consistent with `ZNet_Start_Patch` already living there). Alternatively it can live at the bottom of a new file. Either is acceptable; `CommandRouter.cs` is preferred for consistency.

---

### Pattern 3: /back Handler Update in CommandRouter

**What:** The `case "back"` in `CommandRouter.Dispatch` needs to read `PositionType` and pick the right message.

```csharp
case "back":
{
    Player player = Player.m_localPlayer;
    if (player == null) return;
    Vector3? pos = BackManager.GetLastPosition(player, out BackManager.PositionType posType);
    if (pos == null)
    {
        FeedbackHelper.SendError("Nenhuma posição anterior salva. Use um teleporte primeiro!");
        return;
    }
    TeleportHelper.Teleport(player, pos.Value);
    if (posType == BackManager.PositionType.Death)
        FeedbackHelper.Send("Teleportado para o local da sua morte!");
    else
        FeedbackHelper.Send("Teleportado para a posição anterior!");
    break;
}
```

---

### Pattern 4: RtpManager — FindSafePosition

**What:** Static method that generates random coordinates in a ring (min/max distance from origin), validates terrain, and returns a safe Vector3 or null after the retry cap.

**Ring coordinate generation:** To generate a point between `minRange` and `maxRange` distance from the world center (0,0,0):

```csharp
// Source: standard polar-coordinate ring sample
private static Vector3 RandomRingPoint(float minR, float maxR)
{
    float angle  = UnityEngine.Random.Range(0f, 360f) * Mathf.Deg2Rad;
    float radius = UnityEngine.Random.Range(minR, maxR);
    float x = Mathf.Cos(angle) * radius;
    float z = Mathf.Sin(angle) * radius;
    return new Vector3(x, 0f, z);  // Y set by terrain lookup
}
```

**Terrain validation stack:**

```csharp
// Source: decompiled Heightmap.cs (porohkun/ValheimMjod); ZoneSystem confirmed in STACK.md
private static bool IsSafeLandPosition(float x, float z, out float groundY)
{
    groundY = 0f;

    // 1. Biome check — reject ocean
    Vector3 samplePos = new Vector3(x, 0f, z);
    Heightmap.Biome biome = Heightmap.FindBiome(samplePos);
    // Note: if Heightmap.FindBiome is not accessible, use the static Heightmap.GetHeight approach
    // or check ground height against water level (~30f) as fallback
    if (biome == Heightmap.Biome.Ocean || biome == Heightmap.Biome.None)
        return false;

    // 2. Solid height check — confirms standable terrain exists
    if (!ZoneSystem.instance.GetSolidHeight(samplePos, out groundY))
        return false;  // no solid terrain (underwater, void)

    // 3. Water level guard — height below ~30f is submerged
    if (groundY < 30f)
        return false;

    return true;
}
```

**Note on `Heightmap.FindBiome` vs `Heightmap.GetBiome`:** Decompiled sources show `GetBiome(Vector3 point)` as an instance method on `Heightmap`. The static access path is `WorldGenerator.instance.GetBiome(x, z)` (MEDIUM confidence — verify against assembly). The safest approach that avoids biome API uncertainty is the water-level height check alone (groundY < 30f), which is confirmed reliable.

**Full FindSafePosition:**

```csharp
// Source: project conventions + validated patterns above
public static Vector3? FindSafePosition(float minRange, float maxRange, int maxAttempts = 30)
{
    for (int i = 0; i < maxAttempts; i++)
    {
        Vector3 candidate = RandomRingPoint(minRange, maxRange);
        if (IsSafeLandPosition(candidate.x, candidate.z, out float groundY))
            return new Vector3(candidate.x, groundY + 2f, candidate.z);  // +2f off-ground offset
    }
    return null;
}
```

---

### Pattern 5: /rtp in CommandRouter

```csharp
case "rtp":
{
    Player player = Player.m_localPlayer;
    if (player == null) return;

    float minR = Plugin.RtpMinRange.Value;
    float maxR = Plugin.RtpMaxRange.Value;
    Vector3? safePos = RtpManager.FindSafePosition(minR, maxR);

    if (safePos == null)
    {
        FeedbackHelper.SendError("Não foi possível encontrar uma posição segura. Tente novamente!");
        return;
    }

    TeleportHelper.Teleport(player, safePos.Value);
    FeedbackHelper.Send("Teleportado para uma posição aleatória!");
    break;
}
```

---

### Anti-Patterns to Avoid

- **Patching `Player.OnDeath` instead of `Character.OnDeath`:** `OnDeath` is on the base `Character` class. If Valheim overrides it in `Player`, the patch on `Character` still fires. Patching `Player` directly risks missing the override chain or targeting a method that doesn't exist on `Player`. Patch `Character`, guard with `__instance is Player`.
- **Missing the `Player.m_localPlayer` guard in the death Postfix:** The patch fires for every character — including wolves, trolls, and fish. Without `if (player != Player.m_localPlayer) return;` the BackManager gets spam-written on every creature kill in local proximity.
- **Using `Random.Range` for an angle in degrees then converting to radians without `Mathf.Deg2Rad`:** Results in a very small arc of the circle being sampled (all coordinates cluster near the origin direction). Always apply `* Mathf.Deg2Rad`.
- **World bounds:** The default Valheim map radius is 10,000 units. With `RtpMaxRange = 5000`, coordinates stay comfortably within the playable area. Do not let `maxRange` exceed ~9,500 or coordinate generation can land outside the world.

---

## Don't Hand-Roll

| Problem | Don't Build | Use Instead | Why |
|---------|-------------|-------------|-----|
| Terrain height lookup | Custom raycast | `ZoneSystem.instance.GetSolidHeight(pos, out float height)` | Engine-native, handles terrain LOD at all distances |
| Distant zone teleport | Zone pre-loading coroutine | `distantTeleport: true` in `Player.TeleportTo` | Game built-in loading gate; already hardcoded in TeleportHelper |
| Biome detection | Custom ocean check via heightmap sampling | `Heightmap.GetBiome(Vector3)` or groundY < 30f water-level check | Established pattern; ocean water level is ~30f in default Valheim worlds |
| Feedback messages | Custom chat injection | `FeedbackHelper.Send()` / `FeedbackHelper.SendError()` | Established pattern; handles Chat.instance null guard |

---

## Common Pitfalls

### Pitfall 1: Death Postfix Firing for All Characters

**What goes wrong:** `Character.OnDeath` fires for monsters, birds, fish, and NPCs — not just players. Without a `Player` type guard, `BackManager.SavePosition` is called hundreds of times per session on mob deaths, overwriting the player's back position with irrelevant coordinates.

**How to avoid:** First line of the Postfix: `Player player = __instance as Player; if (player == null) return;`

**Warning signs:** `/back` takes the player to a random wilderness location, not their last teleport or death. Position changes even when the player hasn't moved or died.

---

### Pitfall 2: Death Position Saved After Respawn (Wrong Location)

**What goes wrong:** If the Postfix fires too late in the death sequence (e.g., after spawn point assignment), `transform.position` may reflect the spawn location rather than the death location.

**How to avoid:** `OnDeath` fires immediately when health reaches zero, before respawn logic runs. A Postfix on `OnDeath` captures the death position correctly. Do NOT hook `OnRespawn` or `OnSpawned` — those fire at the new spawn point.

**Warning signs:** `/back` after death takes the player to their spawn point, not where they died.

---

### Pitfall 3: RTP Retry Loop Hangs the Client

**What goes wrong:** On a map that is mostly ocean (or an unusual seed), the retry loop iterates 30 times synchronously on the main thread. 30 iterations is fast (~microseconds per `GetSolidHeight` call), but if the cap is accidentally removed or set very high (e.g., 1000), the game hitches for a noticeable frame.

**How to avoid:** Keep the retry cap at 30 (the locked decision). At 30 iterations the call returns in under 1ms even on slow hardware. Document this as a performance boundary.

**Warning signs:** Visible frame hitch when `/rtp` fails. Log shows the loop running many thousands of iterations.

---

### Pitfall 4: ZoneSystem.instance Null During RTP

**What goes wrong:** `ZoneSystem.instance` can be null if `/rtp` is called before the world finishes loading (unlikely in practice, but possible on a modded server with custom world-gen).

**How to avoid:** Guard: `if (ZoneSystem.instance == null) { FeedbackHelper.SendError("..."); return; }` at the top of `FindSafePosition`.

---

### Pitfall 5: TeleportHelper Overwrites Death Position

**What goes wrong:** `TeleportHelper.Teleport()` always calls `BackManager.SavePosition(player)` (with default `PositionType.Teleport`). When the player uses `/back` after death, `TeleportHelper.Teleport` is called — which immediately overwrites the death position with the pre-/back position. The second `/back` call would then return them to where they typed `/back`, not their death spot. This is actually CORRECT behavior (like FTB Essentials) but is worth understanding.

**Why this is fine:** The death hook saves the death position. When the player types `/back` to return to death, `TeleportHelper.Teleport` saves their current (respawn) position as a Teleport-type. A second `/back` returns them to respawn, which is expected. The flow works correctly as-is.

---

### Pitfall 6: Config Default Update Breaks Existing Users

**What goes wrong:** Changing `RtpMinRange` default from 500 to 1000 and `RtpMaxRange` from 3000 to 5000 in `Plugin.cs` will NOT change values for existing users who already have the config file. BepInEx writes the default to disk on first run and never re-applies it.

**How to avoid:** For a new/fresh install this is fine. For existing installs, users must either delete their config file or manually edit it. Document this in a code comment.

---

## Code Examples

### ZoneSystem.GetSolidHeight (verified from STACK.md + community usage)

```csharp
// Source: .planning/research/STACK.md — verified against community mods
if (ZoneSystem.instance.GetSolidHeight(new Vector3(x, 0f, z), out float solidY))
{
    // solidY is the terrain height at (x, z)
    // Values below ~30f are typically submerged (ocean floor)
    Vector3 destination = new Vector3(x, solidY + 2f, z);
}
```

### Heightmap Biome Check (MEDIUM confidence — verify against assembly)

```csharp
// Source: decompiled Heightmap.cs via porohkun/ValheimMjod
// GetBiome is an instance method on Heightmap; static path via WorldGenerator
Heightmap.Biome biome = Heightmap.FindBiome(new Vector3(x, 0f, z));
// OR (if FindBiome is not exposed):
bool isOcean = (groundY < 30f);  // Water level fallback — HIGH confidence
```

**Recommendation:** Use the `groundY < 30f` water-level check as the primary ocean guard. It is simple, requires no extra API call, and is confirmed reliable. Add biome check only if you discover coordinates are still landing in ocean (e.g., shallow coastal areas with height > 30f that are visually ocean).

### Character.OnDeath Postfix (confirmed via decompiled Character.cs)

```csharp
// Source: Character.cs decompiled — OnDeath is public void on Character base class
[HarmonyPatch(typeof(Character), "OnDeath")]
public static class Character_OnDeath_Patch
{
    private static void Postfix(Character __instance)
    {
        Player player = __instance as Player;
        if (player == null || player != Player.m_localPlayer) return;

        BackManager.SavePosition(player, BackManager.PositionType.Death);
        FeedbackHelper.Send("Posição de morte salva. Use /back para voltar!");
    }
}
```

---

## State of the Art

| Old Approach | Current Approach | Impact |
|--------------|------------------|--------|
| Key BackManager by player name | Key by `player.GetPlayerID().ToString()` | Already correct in existing code |
| Single-message /back | Context-aware /back message (death vs teleport) | Phase 4 adds PositionType enum |
| BackManager has no `Clear()` usage | `Clear()` exists but is never called — intentional (in-memory is fine for private server) | No change needed |
| RtpMinRange=500, RtpMaxRange=3000 | RtpMinRange=1000, RtpMaxRange=5000 | Config default update in Plugin.cs only |

---

## Open Questions

1. **`Heightmap.FindBiome` vs `WorldGenerator.instance.GetBiome` accessibility**
   - What we know: `GetBiome(Vector3)` is an instance method on `Heightmap` (confirmed decompiled). Static access path is less certain.
   - What's unclear: Whether `Heightmap.FindBiome` is a static helper that wraps it, or whether direct access requires getting the heightmap instance for the position.
   - Recommendation: Use `groundY < 30f` as the primary ocean check. It is reliable, simple, and avoids the API uncertainty entirely. If biome exclusion for specific biomes is later desired, revisit the `Heightmap.GetBiome` API path with dnSpy.

2. **Does `Character.OnDeath` fire before or after position is reset on dedicated server?**
   - What we know: On the local client, `transform.position` at Postfix time holds the death location.
   - What's unclear: On a dedicated server the death event may fire server-side where `Player.m_localPlayer` is null. The `if (player != Player.m_localPlayer) return;` guard handles this safely — it will never call BackManager server-side.
   - Recommendation: The guard is sufficient. No RPC needed for death position saving since BackManager is client-side only (in-memory).

---

## Validation Architecture

### Test Framework

| Property | Value |
|----------|-------|
| Framework | None detected — no test project, no pytest/jest config |
| Config file | None — Wave 0 creates test structure if desired |
| Quick run command | Manual in-game test (build + copy DLL to BepInEx/plugins) |
| Full suite command | Manual in-game test |

No automated test framework is present in this project. All validation is manual in-game testing. This is consistent with the existing project pattern across all prior phases.

### Phase Requirements → Test Map

| Req ID | Behavior | Test Type | Automated Command | File Exists? |
|--------|----------|-----------|-------------------|-------------|
| RTP-01 | /rtp teleports player to a random coordinate | manual | n/a — in-game test | ❌ no test file |
| RTP-02 | /rtp lands on solid ground, not in ocean | manual | n/a — in-game test | ❌ no test file |
| RTP-03 | /rtp black screen never occurs | manual | n/a — distantTeleport:true path | ❌ no test file |
| BACK-03 | /back after death returns to death location | manual | n/a — in-game test | ❌ no test file |

### Sampling Rate
- **Per task:** Build + manual in-game smoke test (compile, copy DLL, enter world, run command)
- **Per wave:** All 4 requirements manually verified before `/gsd:verify-work`
- **Phase gate:** All success criteria TRUE before marking phase complete

### Wave 0 Gaps
- None — no test framework setup needed. Project uses manual in-game validation consistently.

---

## Sources

### Primary (HIGH confidence)
- `.planning/research/STACK.md` — ZoneSystem.GetSolidHeight pattern, distantTeleport requirement, BepInEx 5.x stack
- `.planning/research/PITFALLS.md` — RTP retry cap requirement, BackManager in-memory design, distantTeleport pitfall
- Existing codebase (`BackManager.cs`, `CommandRouter.cs`, `TeleportHelper.cs`, `Plugin.cs`, `FeedbackHelper.cs`) — direct inspection of current patterns

### Secondary (MEDIUM confidence)
- [porohkun/ValheimMjod decompiled Character.cs](https://github.com/porohkun/ValheimMjod/blob/main/ValheimDecompiled/Character.cs) — `Character.OnDeath()` confirmed as `public void`, lines 1286-1313
- [porohkun/ValheimMjod decompiled Heightmap.cs](https://github.com/porohkun/ValheimMjod/blob/main/ValheimDecompiled/Heightmap.cs) — `GetBiome(Vector3)` instance method; `Heightmap.Biome.Ocean = 256`; water-level height pattern
- [Thunderstore Player Activity mod source](https://thunderstore.io/c/valheim/p/Tristan/Player_Activity/source/) — confirms death detection via `Character.ApplyDamage` alternative pattern; no direct `OnDeath` patch shown (reinforces our `Character.OnDeath` Postfix approach)
- [Valheim Modding Best Practices Wiki](https://github.com/Valheim-Modding/Wiki/wiki/Best-Practices) — Harmony patch safety, method-existence guards

### Tertiary (LOW confidence — flagged for assembly verification)
- `Heightmap.FindBiome` static accessor — mentioned in STACK.md; exact static path unverified against v0.221.12 assembly. Use `groundY < 30f` fallback instead.
- `WorldGenerator.instance.GetBiome(x, z)` — referenced in community docs; not directly verified against v0.221.12.

---

## Metadata

**Confidence breakdown:**
- Death hook (Character.OnDeath target): HIGH — confirmed via decompiled Character.cs
- BackManager refactor (PositionType enum): HIGH — straightforward refactor of existing well-understood code
- RTP terrain validation (GetSolidHeight): HIGH — confirmed pattern from STACK.md
- Ocean detection (groundY < 30f): HIGH — water level is a stable game constant
- Ocean detection (Heightmap.GetBiome): MEDIUM — API path uncertain; use height fallback
- Ring coordinate generation: HIGH — standard polar math

**Research date:** 2026-03-15
**Valid until:** 2026-04-15 (stable Valheim modding APIs — but verify against assembly if game updates)
