# Phase 2: Local Commands - Research

**Researched:** 2026-03-15
**Domain:** Valheim BepInEx mod — wiring home/back command handlers into CommandRouter; TeleportHelper wrapper; PT-BR chat feedback
**Confidence:** HIGH — all code to wire exists on disk; APIs confirmed by Phase 1 verification

---

<user_constraints>
## User Constraints (from CONTEXT.md)

### Locked Decisions

**Phase Boundary:** Wire HomeManager and BackManager into CommandRouter. Create TeleportHelper wrapper that saves /back position before every teleport. Implement /sethome, /home, /delhome, /homes, and /back commands with PT-BR feedback messages. All local (no networking).

**Home messages (PT-BR):**
- /sethome success: `[Essentials] Home 'base' salvo!` (simple, no coordinates)
- /sethome limit reached: `[Essentials] Limite de homes atingido! (5/5). Delete um com /delhome <nome>`
- /home success: `[Essentials] Teleportado para 'base'!`
- /home not found: friendly message suggesting /homes to see list
- /delhome success: `[Essentials] Home 'base' deletado!`
- /delhome not found: friendly message
- Missing argument errors: friendly with example — e.g., "Você precisa dar um nome! Ex: /sethome base"

**Home list format:**
- /homes with homes: `[Essentials] Homes (3/5): base, mina, farm` — names + count/limit
- /homes empty: `[Essentials] Você não tem homes salvos. Use /sethome <nome> pra criar um!`

**/back behavior:**
- /back success: `[Essentials] Teleportado para a posição anterior!`
- /back no position: `[Essentials] Nenhuma posição anterior salva. Use um teleporte primeiro!`
- /back position is saved before every teleport (/home, /rtp, /tpa) via TeleportHelper wrapper

**Teleport wrapper (TeleportHelper):**
- Always use `distantTeleport: true` for all teleports — safer, avoids zone loading bugs
- TeleportHelper.Teleport(player, position) must call BackManager.SavePosition(player) FIRST, then Player.TeleportTo()
- All commands use TeleportHelper, never call Player.TeleportTo() directly

### Claude's Discretion
- TeleportHelper internal implementation details
- Exact rotation parameter for TeleportTo
- Whether to log teleport events to BepInEx log
- CommandRouter.Dispatch() case ordering

### Deferred Ideas (OUT OF SCOPE)
None — discussion stayed within phase scope
</user_constraints>

---

<phase_requirements>
## Phase Requirements

| ID | Description | Research Support |
|----|-------------|-----------------|
| HOME-01 | User can save current position as a named home with /sethome \<name\> | HomeManager.SetHome() exists and returns bool (true=saved, false=limit hit); wire to new "sethome" case in Dispatch() |
| HOME-02 | User can teleport to a saved home with /home \<name\> | HomeManager.GetHome() returns Vector3? null-if-missing; pass result to TeleportHelper.Teleport(); null means show not-found message |
| HOME-03 | User can delete a saved home with /delhome \<name\> | HomeManager.RemoveHome() returns bool; false means home not found |
| HOME-04 | User can list all saved homes with /homes | HomeManager.GetHomeNames() returns List\<string\>; count/limit format uses Plugin.MaxHomes.Value |
| HOME-05 | Homes persist between server restarts (saved per-world) | HomeManager.Save() already uses atomic write (temp+rename); Load() already hooked on ZNet.Start — no new persistence code needed |
| BACK-01 | User can return to last position before any teleport with /back | BackManager.GetLastPosition() returns Vector3? null-if-missing; pass to TeleportHelper.Teleport() — TeleportHelper saves current pos before executing, so /back after /back works correctly |
| BACK-02 | Last position is saved automatically before every teleport (home, rtp, tpa) | TeleportHelper.Teleport() calls BackManager.SavePosition() before Player.TeleportTo() — centralises this for all current and future teleport commands |
</phase_requirements>

---

## Summary

Phase 2 is a wiring phase. All the heavy lifting was done in Phase 1: HomeManager has full CRUD with atomic persistence, BackManager has position save/retrieve, FeedbackHelper handles PT-BR chat output, and CommandRouter.Dispatch() has a switch with placeholder comments for exactly these five commands. No new infrastructure is needed — the planner should create tasks that fill in the blanks.

The one genuinely new piece of code is `TeleportHelper.cs` — a thin static wrapper around `Player.TeleportTo()` that always calls `BackManager.SavePosition()` first and always passes `distantTeleport: true`. Every teleport in this phase and all future phases must go through this wrapper. This is the only new file; everything else is adding cases to the existing switch and calling already-built methods.

The key risk for this phase is the /back-after-/back scenario: TeleportHelper saves the position before teleporting, so if a player uses /back and is teleported to position A, their previous position (where they were before /back) is now saved. A second /back will return them to where they started. This is correct and expected — it's the same behavior as FTB Essentials.

**Primary recommendation:** Add `TeleportHelper.cs` first; then fill Dispatch() with the five command cases in a single wave; verify with `dotnet build`.

---

## Standard Stack

### Core (already in place — no new packages needed)

| Library | Version | Purpose | Why Standard |
|---------|---------|---------|--------------|
| BepInEx | 5.4.23.3 | Plugin host | Established in Phase 1 |
| HarmonyX (0Harmony) | Bundled | Harmony patches | Established in Phase 1 |
| UnityEngine | Game-bundled | Vector3, Quaternion, Player | Established in Phase 1 |
| assembly_valheim | Local Valheim install | Player.TeleportTo, Chat | Established in Phase 1 |
| .NET Framework 4.6.2 (net462) | n/a | Target runtime | Non-negotiable for Valheim |

**No new packages.** This phase adds zero new assembly references.

### Existing Code Assets (read-only — do not change signatures)

| File | What Phase 2 Uses From It |
|------|--------------------------|
| `HomeManager.cs` | `SetHome()`, `RemoveHome()`, `GetHome()`, `GetHomeNames()`, `GetPlayerId()` — all already correct, Steam ID keyed |
| `BackManager.cs` | `SavePosition()`, `GetLastPosition()` — already correct |
| `FeedbackHelper.cs` | `Send()` for success, `SendError()` for errors |
| `CommandRouter.cs` | `Dispatch()` switch — add cases for sethome, home, delhome, homes, back |
| `Plugin.cs` | `Plugin.MaxHomes.Value` — used in /homes count/limit display |

**Installation:** None — no new `npm install` / `dotnet add package` commands needed.

---

## Architecture Patterns

### Recommended File Structure After Phase 2

```
ValheimEssentials/
├── Plugin.cs                  # No changes
├── CommandRouter.cs           # Add 5 cases to Dispatch()
├── FeedbackHelper.cs          # No changes
├── HomeManager.cs             # No changes
├── BackManager.cs             # No changes
└── TeleportHelper.cs          # NEW — single teleport entry point
```

No subdirectories needed for Phase 2. The Commands/ subfolder pattern from ARCHITECTURE.md is valid for Phase 3+, but adding it now for only five lightweight cases would be premature. All five command cases fit cleanly inside the existing Dispatch() switch.

### Pattern 1: TeleportHelper Wrapper

**What:** A static class with a single `Teleport(Player player, Vector3 destination)` method. Internally: save current position via BackManager, then call `Player.TeleportTo()`.

**When to use:** Every time any command teleports a player. This is the ONLY place in the codebase that calls `Player.TeleportTo()` directly.

**Why this way:**
- Guarantees /back position is always fresh regardless of which command initiates a teleport
- Centralises the `distantTeleport: true` flag — can't be accidentally passed as `false` by individual commands
- Future phases (RTP, TPA) call the same wrapper — no extra work

**Skeleton:**
```csharp
// TeleportHelper.cs
using UnityEngine;

namespace ValheimEssentials
{
    public static class TeleportHelper
    {
        public static void Teleport(Player player, Vector3 destination)
        {
            // Step 1: save current position for /back
            BackManager.SavePosition(player);

            // Step 2: teleport — distantTeleport:true handles unloaded zones
            player.TeleportTo(destination, player.transform.rotation, distantTeleport: true);
        }
    }
}
```

The rotation parameter uses `player.transform.rotation` (preserve current facing direction). This is appropriate for home teleports — the player lands facing whatever direction they were facing when they ran /sethome. This is the pattern used by similar mods and avoids a jarring camera snap.

### Pattern 2: Dispatch() Switch Case

**What:** Each command adds one `case` to the existing `switch (cmd)` in `CommandRouter.Dispatch()`. Each case: validates args, calls the appropriate Manager method, sends FeedbackHelper message.

**Structure for a command case:**
```csharp
case "sethome":
{
    Player player = Player.m_localPlayer;
    if (player == null) return;

    if (args.Length == 0)
    {
        FeedbackHelper.SendError("Você precisa dar um nome! Ex: /sethome base");
        return;
    }

    string name = args[0];
    bool saved = HomeManager.SetHome(player, name, player.transform.position);

    if (saved)
        FeedbackHelper.Send($"Home '<color=yellow>{name}</color>' salvo!");
    else
    {
        int max = Plugin.MaxHomes.Value;
        FeedbackHelper.SendError($"Limite de homes atingido! ({max}/{max}). Delete um com /delhome <nome>");
    }
    break;
}
```

**Guard pattern:** Every case begins with `Player player = Player.m_localPlayer; if (player == null) return;`. This is required — if Chat.InputText somehow fires when no local player exists, a null reference exception would crash the patch silently.

### Pattern 3: /homes Count Display

HomeManager.GetHomeNames() returns a `List<string>`. The count/limit line uses `Plugin.MaxHomes.Value` (a `ConfigEntry<int>`):

```csharp
case "homes":
{
    Player player = Player.m_localPlayer;
    if (player == null) return;

    var names = HomeManager.GetHomeNames(player);
    int max = Plugin.MaxHomes.Value;

    if (names.Count == 0)
    {
        FeedbackHelper.Send("Você não tem homes salvos. Use /sethome <nome> pra criar um!");
        return;
    }

    string list = string.Join(", ", names);
    FeedbackHelper.Send($"Homes ({names.Count}/{max}): {list}");
    break;
}
```

### Anti-Patterns to Avoid

- **Calling Player.TeleportTo() directly in a command case:** Always go through TeleportHelper.Teleport() — BackManager is not saved otherwise.
- **Using distantTeleport: false:** Leads to zone loading bugs and black screens for distant teleports. Always pass `true`.
- **Calling BackManager.SavePosition() manually before TeleportHelper.Teleport():** TeleportHelper already does this internally — double-saving would overwrite the correct pre-teleport position with the position at the point of the redundant call (which may be the same, but is a code smell that indicates misunderstanding of the wrapper contract).
- **Inlining command logic inside Dispatch() that is longer than ~15 lines:** Keep cases short; extract a helper method if the logic grows.

---

## Don't Hand-Roll

| Problem | Don't Build | Use Instead | Why |
|---------|-------------|-------------|-----|
| Home CRUD + persistence | Custom save/load logic | `HomeManager` (already built) | Atomic write, Steam ID keying, world-scoped file — all already correct |
| Position save/restore | New dictionary or file | `BackManager` (already built) | Steam ID keyed, in-memory, already wired |
| Chat feedback | `Chat.instance.AddString()` calls scattered across cases | `FeedbackHelper.Send()` / `FeedbackHelper.SendError()` | Consistent orange prefix, null guard, PT-BR formatting |
| Player identity | `GetPlayerName()` anywhere | Already done — HomeManager and BackManager use `GetPlayerID()` | Phase 1 already fixed this; never reintroduce name keying |
| Teleport + back-position save | Two separate calls per command site | `TeleportHelper.Teleport()` | If done inline, future /rtp and /tpa will forget to save position |

**Key insight:** Phase 2 is intentionally thin. The infrastructure was designed in Phase 1 to make this phase a fill-in-the-blanks exercise. Avoid the temptation to refactor or add new abstractions beyond TeleportHelper.

---

## Common Pitfalls

### Pitfall 1: Forgetting the Player Null Guard

**What goes wrong:** `Player.m_localPlayer` is null on a dedicated server process (no local player on server). If Chat.InputText can fire server-side (some Valheim setups do route chat through the server), an unguarded case crashes the Harmony patch silently with a NullReferenceException.

**Why it happens:** Commands work fine in local testing (host + play) where `m_localPlayer` is always non-null.

**How to avoid:** First line of every command case: `Player player = Player.m_localPlayer; if (player == null) return;`

**Warning signs:** Commands work in host mode but throw NRE errors on a dedicated server.

### Pitfall 2: Calling TeleportTo with distantTeleport: false

**What goes wrong:** Player teleports to a home in an unexplored or unloaded zone. The game hangs on a black screen or crashes with a ZoneSystem null reference.

**Why it happens:** Developers default to `false` or omit the parameter because it looks simpler.

**How to avoid:** TeleportHelper hard-codes `distantTeleport: true` — so as long as all teleports go through TeleportHelper, this cannot happen.

**Warning signs:** `/home base` works for nearby homes but hangs for homes in far, unexplored areas.

### Pitfall 3: /back After /back Behaves Unexpectedly

**What goes wrong:** A player types /home, then /back to return, then /back again expecting to go back to the pre-home position. Instead they are returned to the home again (because TeleportHelper saved the pre-/back position, which was the home).

**Why it happens:** This is actually correct behavior, not a bug. /back saves current position before teleporting — so each /back "swaps" you between two positions like a toggle. This matches FTB Essentials exactly.

**How to avoid:** There is nothing to fix. However, if a player reports "confusion", the response message clearly says "posição anterior" — accept that /back is a one-step undo, not a history stack.

**Warning signs:** User bug report saying "/back goes to the wrong place the second time". Correct response: explain the toggle behavior, it's working as designed.

### Pitfall 4: Home Name with Spaces Is Silently Truncated

**What goes wrong:** Player types `/sethome my base`. The `args` array is `["my", "base"]`. The command uses only `args[0]` = `"my"` and silently ignores `"base"`. The home is saved as "my", not "my base".

**Why it happens:** CommandRouter splits on spaces and passes `args` as separate tokens. Home names with spaces require joining args, which may or may not be desired.

**How to avoid:** Accept only single-word home names (current design). If args.Length > 1, either ignore the extra tokens (implicit, current) or send a friendly message like "Nomes de home não podem ter espaços. Ex: /sethome minha_base". The CONTEXT.md examples all use single-word names ("base", "mina", "farm") — this is the expected UX.

**Warning signs:** Players report their home saved under a partial name.

### Pitfall 5: /homes List Order is Non-Deterministic

**What goes wrong:** HomeManager.GetHomeNames() returns `PlayerHomes[id].Keys.ToList()`. Dictionary key order in C# is insertion order (as of .NET 5+, but `Dictionary<TKey,TValue>` on net462/mono is not guaranteed ordered). The list shown in `/homes` may change order between restarts or after a RemoveHome + SetHome cycle.

**Why it happens:** Dictionary does not guarantee stable order. After file load, the parse order matches file order; after in-session mutations the order may differ.

**How to avoid:** Sort the list before displaying: `names.Sort(StringComparer.OrdinalIgnoreCase)`. One line in the /homes case. Produces a consistent, predictable alphabetical list every time.

**Warning signs:** Player notices home order changes unexpectedly.

---

## Code Examples

Verified patterns from existing codebase:

### Complete TeleportHelper.cs

```csharp
// TeleportHelper.cs — new file for Phase 2
using UnityEngine;

namespace ValheimEssentials
{
    /// <summary>
    /// Ponto único de execução de teleportes.
    /// Sempre salva a posição anterior para /back antes de teleportar.
    /// </summary>
    public static class TeleportHelper
    {
        public static void Teleport(Player player, Vector3 destination)
        {
            BackManager.SavePosition(player);
            player.TeleportTo(destination, player.transform.rotation, distantTeleport: true);
        }
    }
}
```

### All Five Command Cases for Dispatch()

```csharp
case "sethome":
{
    Player player = Player.m_localPlayer;
    if (player == null) return;

    if (args.Length == 0)
    {
        FeedbackHelper.SendError("Você precisa dar um nome! Ex: /sethome base");
        return;
    }

    string name = args[0];
    bool saved = HomeManager.SetHome(player, name, player.transform.position);

    if (saved)
        FeedbackHelper.Send($"Home '<color=yellow>{name}</color>' salvo!");
    else
    {
        int max = Plugin.MaxHomes.Value;
        FeedbackHelper.SendError($"Limite de homes atingido! ({max}/{max}). Delete um com /delhome <nome>");
    }
    break;
}

case "home":
{
    Player player = Player.m_localPlayer;
    if (player == null) return;

    if (args.Length == 0)
    {
        FeedbackHelper.SendError("Você precisa dar um nome! Ex: /home base");
        return;
    }

    string name = args[0];
    Vector3? pos = HomeManager.GetHome(player, name);

    if (pos == null)
    {
        FeedbackHelper.SendError($"Home '<color=yellow>{name}</color>' não encontrado. Use /homes pra ver seus homes.");
        return;
    }

    TeleportHelper.Teleport(player, pos.Value);
    FeedbackHelper.Send($"Teleportado para '<color=yellow>{name}</color>'!");
    break;
}

case "delhome":
{
    Player player = Player.m_localPlayer;
    if (player == null) return;

    if (args.Length == 0)
    {
        FeedbackHelper.SendError("Você precisa dar um nome! Ex: /delhome base");
        return;
    }

    string name = args[0];
    bool removed = HomeManager.RemoveHome(player, name);

    if (removed)
        FeedbackHelper.Send($"Home '<color=yellow>{name}</color>' deletado!");
    else
        FeedbackHelper.SendError($"Home '<color=yellow>{name}</color>' não encontrado. Use /homes pra ver seus homes.");
    break;
}

case "homes":
{
    Player player = Player.m_localPlayer;
    if (player == null) return;

    var names = HomeManager.GetHomeNames(player);
    int max = Plugin.MaxHomes.Value;

    if (names.Count == 0)
    {
        FeedbackHelper.Send("Você não tem homes salvos. Use /sethome <nome> pra criar um!");
        return;
    }

    names.Sort(StringComparer.OrdinalIgnoreCase);
    string list = string.Join(", ", names);
    FeedbackHelper.Send($"Homes ({names.Count}/{max}): {list}");
    break;
}

case "back":
{
    Player player = Player.m_localPlayer;
    if (player == null) return;

    Vector3? pos = BackManager.GetLastPosition(player);

    if (pos == null)
    {
        FeedbackHelper.SendError("Nenhuma posição anterior salva. Use um teleporte primeiro!");
        return;
    }

    TeleportHelper.Teleport(player, pos.Value);
    FeedbackHelper.Send("Teleportado para a posição anterior!");
    break;
}
```

### FeedbackHelper API (existing — no changes needed)

```csharp
// Success message — orange [Essentials] prefix, white body
FeedbackHelper.Send("mensagem aqui");

// Error message — orange [Essentials] prefix, red body
FeedbackHelper.SendError("mensagem de erro aqui");
```

### HomeManager API (existing — no changes needed)

```csharp
// Returns true if saved (new or update), false if at limit
bool HomeManager.SetHome(Player player, string homeName, Vector3 position)

// Returns true if found and removed
bool HomeManager.RemoveHome(Player player, string homeName)

// Returns Vector3? — null if not found
Vector3? HomeManager.GetHome(Player player, string homeName)

// Returns List<string> — empty list if no homes
List<string> HomeManager.GetHomeNames(Player player)
```

### BackManager API (existing — no changes needed)

```csharp
// Saves current player position (called internally by TeleportHelper)
void BackManager.SavePosition(Player player)

// Returns Vector3? — null if no position saved yet this session
Vector3? BackManager.GetLastPosition(Player player)
```

---

## State of the Art

| Old Approach | Current Approach | Impact |
|--------------|------------------|--------|
| Each command calling Player.TeleportTo() directly | All teleports via TeleportHelper.Teleport() | /back position always saved, distantTeleport always true |
| Scattered teleport calls = scattered back-position saves | Single entry point | Future phases (RTP, TPA) get /back support automatically |
| Case-sensitive or unsorted home names | StringComparer.OrdinalIgnoreCase + Sort() | "Base" and "base" are the same; /homes list is predictable |

**Confirmed not needed for this phase:**
- ZRoutedRpc / RPCs — all commands are local (Chat.InputText fires on the client)
- New Harmony patches — CommandRouter patch from Phase 1 handles everything
- New persistence files — HomeManager.Save() already atomic; BackManager is in-memory by design

---

## Open Questions

1. **/sethome with args.Length > 1 — truncate silently or warn?**
   - What we know: CONTEXT.md examples use single-word names; no explicit policy stated
   - What's unclear: Should `/sethome my base` silently save as "my" or send a usage error?
   - Recommendation: Silently use args[0] only — consistent with how Minecraft Essentials handles this; adds a `// note: extra words ignored` comment in code

2. **Should TeleportHelper log to BepInEx log?**
   - Marked as Claude's Discretion in CONTEXT.md
   - Recommendation: Add one `Plugin.Log.LogInfo()` line per teleport with destination vector. Useful for debugging. Low noise (only fires on player action). Example: `Plugin.Log.LogInfo($"[TeleportHelper] {player.GetPlayerName()} teleportado para {destination}");`

3. **Does /back-after-/back need to be documented in the "unknown command" help text?**
   - Out of scope for Phase 2 (no /ajuda command yet)
   - No action needed now

---

## Validation Architecture

### Test Framework

| Property | Value |
|----------|-------|
| Framework | Manual verification + BepInEx log inspection (no unit test framework — Valheim mod) |
| Config file | none |
| Quick run command | `dotnet build` |
| Full suite command | `dotnet build && echo "Build succeeded"` |
| Estimated runtime | ~5 seconds |

### Phase Requirements → Test Map

| Req ID | Behavior | Test Type | Automated Command | File Exists? |
|--------|----------|-----------|-------------------|-------------|
| HOME-01 | `HomeManager.SetHome()` wired to "sethome" case with correct args/feedback | build + code inspection | `dotnet build` | ✅ CommandRouter.cs exists |
| HOME-02 | `HomeManager.GetHome()` wired to "home" case, null path shows error | build + code inspection | `dotnet build` | ✅ CommandRouter.cs exists |
| HOME-03 | `HomeManager.RemoveHome()` wired to "delhome" case, bool result drives feedback | build + code inspection | `dotnet build` | ✅ CommandRouter.cs exists |
| HOME-04 | `HomeManager.GetHomeNames()` wired to "homes" case, count/limit format | build + code inspection | `dotnet build` | ✅ CommandRouter.cs exists |
| HOME-05 | Save() atomic write already in place; no new code needed | code inspection | `dotnet build` | ✅ HomeManager.cs exists |
| BACK-01 | `BackManager.GetLastPosition()` wired to "back" case, null path shows error | build + code inspection | `dotnet build` | ✅ CommandRouter.cs exists |
| BACK-02 | TeleportHelper.Teleport() calls BackManager.SavePosition() before TeleportTo() | code inspection | `dotnet build` | ❌ TeleportHelper.cs does not exist yet (Wave 0 gap) |

### Sampling Rate

- **Per task commit:** `dotnet build`
- **Per wave merge:** `dotnet build && echo "Build succeeded"`
- **Phase gate:** Full build green before `/gsd:verify-work`

### Wave 0 Gaps

- [ ] `TeleportHelper.cs` — new file; must exist before any command case calls `TeleportHelper.Teleport()` — covers BACK-02

*(All other test infrastructure already present from Phase 1)*

---

## Sources

### Primary (HIGH confidence)
- Direct inspection: `CommandRouter.cs` — confirmed switch with placeholder comments for all 5 Phase 2 commands (lines 40-45)
- Direct inspection: `HomeManager.cs` — confirmed SetHome/RemoveHome/GetHome/GetHomeNames with Steam ID keying; atomic Save() via File.Replace
- Direct inspection: `BackManager.cs` — confirmed SavePosition/GetLastPosition with Steam ID keying
- Direct inspection: `FeedbackHelper.cs` — confirmed Send/SendError with null guard
- Direct inspection: `Plugin.cs` — confirmed MaxHomes ConfigEntry (line 26-27, value 5)
- `.planning/phases/01-foundation/01-VERIFICATION.md` — confirmed all Phase 1 artifacts pass code verification; Phase 2 can build on them without fixes
- `.planning/research/ARCHITECTURE.md` — TeleportHelper wrapper pattern; single-entry-point teleport mandate
- `.planning/research/PITFALLS.md` — distantTeleport: true requirement (Pitfall 4); Player.m_localPlayer null guard (Pitfall 3)
- `.planning/research/STACK.md` — Player.TeleportTo(Vector3, Quaternion, bool distantTeleport) API confirmed

### Secondary (MEDIUM confidence)
- `.planning/phases/02-local-commands/02-CONTEXT.md` — all message strings and behavior specified by user; treated as locked decisions

### Tertiary (LOW confidence)
- Dictionary key ordering behavior on net462/mono — claimed non-deterministic; addressed defensively with explicit Sort() call

---

## Metadata

**Confidence breakdown:**
- Standard stack: HIGH — no new packages; all existing code verified by Phase 1
- Architecture: HIGH — TeleportHelper pattern is confirmed by ARCHITECTURE.md; CommandRouter switch is the established pattern
- Message strings: HIGH — copied verbatim from CONTEXT.md user decisions
- Pitfalls: HIGH — grounded in code inspection and prior research documents

**Research date:** 2026-03-15
**Valid until:** Stable indefinitely — no external APIs; all research grounded in code already in the repository
