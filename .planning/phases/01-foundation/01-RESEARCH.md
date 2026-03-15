# Phase 1: Foundation - Research

**Researched:** 2026-03-15
**Domain:** BepInEx 5.x Valheim mod — plugin bootstrap, Harmony chat hook, Steam ID keying, atomic persistence
**Confidence:** MEDIUM-HIGH — Core stack HIGH; exact Chat.InputText signature MEDIUM (requires decompiler verification)

---

<user_constraints>
## User Constraints (from CONTEXT.md)

### Locked Decisions

- **Cooldown configs:** Keep ConfigEntry fields in Plugin.cs but set all cooldown defaults to 0 (disabled). Do NOT enforce cooldowns in command handlers.
- **Chat feedback language:** Portuguese (PT-BR) for all user-facing messages.
- **Chat feedback format:** `[Essentials]` prefix with a distinct color (orange/yellow via Unity rich text). Format: `[Essentials] Mensagem aqui`.
- **Command format:** Case insensitive — `/HOME`, `/Home`, `/home` all work. Home names are case insensitive (already using `StringComparer.OrdinalIgnoreCase`). Command prefix is configurable via BepInEx config (default: "/").
- **Steam ID migration:** Switch from `player.GetPlayerName()` to Steam ID. No migration of old data — start fresh. Old save files with player-name keys are ignored/overwritten.

### Claude's Discretion

- Exact Steam ID retrieval API (verify against decompiled assembly_valheim.dll)
- `Chat.InputText` exact method signature for Harmony patch
- CommandRouter internal dispatch design (switch, dictionary, etc.)
- Rich text color choice for the `[Essentials]` prefix
- Method-existence guard implementation approach

### Deferred Ideas (OUT OF SCOPE)

None — discussion stayed within phase scope
</user_constraints>

---

<phase_requirements>
## Phase Requirements

| ID | Description | Research Support |
|----|-------------|-----------------|
| FOUND-01 | Mod loads as BepInEx 5.x plugin with correct metadata | Plugin.cs scaffold exists and is correctly structured; needs cooldown defaults set to 0 and method-guard added to Awake() |
| FOUND-02 | Chat commands intercepted via Harmony patch on chat input method | `Chat.InputText` is the current community target (MEDIUM — verify via decompiler before implementing); Prefix must return `false` to suppress vanilla chat |
| FOUND-03 | Player data keyed by Steam ID (not player name) for all persistence | `player.GetPlayerID()` returns `long` — use `.ToString()` as dictionary key; both HomeManager.cs and BackManager.cs currently use `GetPlayerName()` and must be fixed |
| FOUND-04 | All commands provide chat feedback messages (success, error, usage) | Requires new `FeedbackHelper.cs` wrapping `Chat.instance.AddString()`; Unity rich text for orange `[Essentials]` prefix; PT-BR strings only |
| FOUND-05 | Home data persists to disk with atomic writes (temp file + rename) | HomeManager.Save() currently uses `File.WriteAllLines()` (non-atomic); must replace with write-to-temp then `File.Replace()` |
</phase_requirements>

---

## Summary

Phase 1 establishes the three non-negotiable invariants that all later phases build on: a cleanly-loading plugin, a single command dispatch point, and collision-free player identity. The existing code is a good starting scaffold — Plugin.cs, HomeManager.cs, and BackManager.cs are all present — but each has a targeted defect that must be fixed before any command logic is written on top.

The critical fix is the identity layer. Both HomeManager and BackManager currently key their dictionaries on `player.GetPlayerName()`, which is a user-configurable string that is neither unique nor stable across renames. The fix is mechanical: replace `GetPlayerName()` with `GetPlayerID().ToString()` in `HomeManager.GetPlayerId()` and in `BackManager.SavePosition()`/`GetLastPosition()`. Since the server is friends-only with no existing data to migrate, no backward-compatibility is needed.

The second required fix is HomeManager.Save(): it uses `File.WriteAllLines()`, which produces a zero-byte file if the process is killed mid-write. Replacing it with write-to-temp-then-File.Replace() eliminates corruption risk with three lines of code.

The new work for this phase is: (1) creating `CommandRouter.cs` as the single Harmony Prefix on `Chat.InputText`, (2) creating `FeedbackHelper.cs` for PT-BR colored messages, and (3) wiring `HomeManager.Load()` to a `ZNet.Start` Harmony Postfix (currently no caller exists for Load()).

**Primary recommendation:** Fix identity keys and atomic save first, then wire the chat patch, then add the FeedbackHelper — in that order, so each piece can be tested independently before the next depends on it.

---

## Standard Stack

### Core

| Library | Version | Purpose | Why Standard |
|---------|---------|---------|--------------|
| BepInEx | 5.4.23.3 | Mod loader and plugin host | The only supported Valheim mod loader; community pack ships this version. BepInEx 6.x is not supported by the Valheim community tooling. |
| HarmonyX (0Harmony.dll) | Bundled with BepInEx 5.4.23.3 | Runtime IL patching — hooks game methods without source access | Required for intercepting `Chat.InputText`. Ships inside BepInEx core — do not add a separate NuGet reference. |
| .NET Framework 4.6.2 (net462) | net462 | Compilation target | Valheim runs on Unity mono. Non-negotiable — any higher target framework produces a DLL the game cannot load. |
| UnityEngine | Bundled with Valheim (unstripped_corlib) | Vector3, Transform, rich text, coroutines | Must reference the game's own unstripped copies, NOT NuGet packages. Already correctly configured in `.csproj`. |

### Supporting

| Library | Version | Purpose | When to Use |
|---------|---------|---------|-------------|
| BepInEx.Configuration (ConfigEntry) | Part of BepInEx 5.4.23.3 | Config file binding (`BepInEx/config/*.cfg`) | All config values — command prefix, cooldown stubs, max homes. Already used correctly in Plugin.cs. |
| System.IO (BCL) | .NET 4.6.2 BCL | File persistence (read/write homes) | Use `File.WriteAllLines` for reading; use `File.WriteAllText` + `File.Replace` for atomic writes. Zero extra dependencies. |

### Alternatives Not Used

| Instead of | Could Use | Why We Don't |
|------------|-----------|--------------|
| Pipe-delimited flat file | Newtonsoft.Json / System.Text.Json | Extra DLL required at deploy time; flat format is sufficient and already implemented |
| `player.GetPlayerID()` (long) | `player.GetPlayerName()` (string) | Names are user-editable and non-unique; ID is stable per-character |
| `File.Replace()` (atomic write) | `File.WriteAllLines()` directly | Direct write can corrupt on crash; atomic write adds ~3 lines of code for full safety |

**Installation:** No new packages required. All dependencies are already referenced in `ValheimEssentials.csproj`.

---

## Architecture Patterns

### Recommended Project Structure

```
ValheimEssentials/
├── Plugin.cs               # Entry point — Harmony init, config bindings, method-guard
├── CommandRouter.cs        # NEW: Single Harmony Prefix on Chat.InputText — dispatch all commands
├── FeedbackHelper.cs       # NEW: Send colored PT-BR messages via Chat.instance.AddString()
│
├── Managers/
│   ├── HomeManager.cs      # EXISTS — fix GetPlayerId() and Save() atomicity
│   └── BackManager.cs      # EXISTS — fix GetPlayerName() → GetPlayerID()
│
└── ValheimEssentials.csproj
```

Commands/ and Networking/ folders are Phase 2+ concerns. Do not create them in Phase 1.

### Pattern 1: Harmony Prefix on Chat.InputText

**What:** Patch `Chat.InputText` with a `[HarmonyPrefix]`. If the input starts with the command prefix (default `/`), dispatch and return `false` to suppress the vanilla chat message. If input does not start with the prefix, return `true` to pass through to vanilla.

**When to use:** This is the only entry point for all commands. No other class should register a Harmony patch on Chat.

**Critical verification step (REQUIRED before coding):** Open `assembly_valheim.dll` in dnSpy or ILSpy and confirm that `Chat.InputText` exists with the expected signature. This method has been renamed in past patches. If the method is absent, the guard in Plugin.Awake() will surface the error (see FOUND-05 guard pattern below).

**Example:**
```csharp
// Source: .planning/research/ARCHITECTURE.md (community-verified pattern)
[HarmonyPatch(typeof(Chat), nameof(Chat.InputText))]
public static class CommandRouter
{
    private static bool Prefix(Chat __instance)
    {
        string text = __instance.m_input.text;
        if (string.IsNullOrEmpty(text))
            return true; // pass through

        if (!text.StartsWith(Plugin.CommandPrefix.Value))
            return true; // not a command — pass through to vanilla chat

        string[] parts = text.TrimStart('/').Split(' ');
        string cmd = parts[0].ToLowerInvariant();
        string[] args = parts.Length > 1 ? parts[1..] : Array.Empty<string>();

        Dispatch(cmd, args, Player.m_localPlayer);
        return false; // suppress: do not send as chat message
    }

    private static void Dispatch(string cmd, string[] args, Player player)
    {
        if (player == null) return;
        switch (cmd)
        {
            // Phase 2+ commands registered here
            default:
                FeedbackHelper.Send(
                    player,
                    $"<color=orange>[Essentials]</color> Comando desconhecido: /{cmd}");
                break;
        }
    }
}
```

### Pattern 2: Steam ID Keying

**What:** Replace `player.GetPlayerName()` with `player.GetPlayerID().ToString()` as the dictionary key in HomeManager and BackManager.

**When to use:** Everywhere player identity is used as a persistence or lookup key.

**API confidence:** `GetPlayerID()` returning `long` is documented in STACK.md (MEDIUM confidence — community-verified). Verify the method exists and signature in decompiled `assembly_valheim.dll`. Alternative path if `GetPlayerID()` is absent: use `ZNet.instance.GetUID().ToString()` for the local player (also MEDIUM confidence).

```csharp
// Source: .planning/research/STACK.md
// In HomeManager.cs — replace:
public static string GetPlayerId(Player player)
{
    return player.GetPlayerName();       // WRONG: name is mutable and non-unique
}

// With:
public static string GetPlayerId(Player player)
{
    return player.GetPlayerID().ToString();  // CORRECT: stable character ID
}

// Same fix in BackManager.cs:
public static void SavePosition(Player player)
{
    string id = player.GetPlayerID().ToString();  // was: player.GetPlayerName()
    LastPositions[id] = player.transform.position;
}
```

### Pattern 3: Atomic File Write

**What:** Write to a temporary file, then use `File.Replace()` to atomically swap it into place. This ensures the target file is never in a partially-written state even if the process is killed mid-write.

**When to use:** Every call to HomeManager.Save().

```csharp
// Source: .planning/research/PITFALLS.md
public static void Save()
{
    _currentFile = GetSavePath();
    string tempFile = _currentFile + ".tmp";
    var lines = new List<string>();

    foreach (var kvp in PlayerHomes)
    {
        string playerId = kvp.Key;
        foreach (var home in kvp.Value)
        {
            Vector3 pos = home.Value;
            lines.Add($"{playerId}|{home.Key}|{pos.x}|{pos.y}|{pos.z}");
        }
    }

    File.WriteAllLines(tempFile, lines);
    // Atomic: if this crashes, the original file is untouched
    if (File.Exists(_currentFile))
        File.Replace(tempFile, _currentFile, null);
    else
        File.Move(tempFile, _currentFile);
}
```

### Pattern 4: Method-Existence Guard in Plugin.Awake()

**What:** After `CreateAndPatchAll()`, use reflection to verify that the Harmony patch targets exist. If a target method is missing (e.g., after a Valheim update renames `Chat.InputText`), log a prominent error. This converts silent breakage into a loud, diagnosable failure.

**When to use:** Every Harmony target method this mod patches.

```csharp
// Source: .planning/research/PITFALLS.md
private void Awake()
{
    Instance = this;
    Log = Logger;

    // ... config bindings ...

    _harmony = Harmony.CreateAndPatchAll(Assembly.GetExecutingAssembly(), PluginGuid);

    // Method-existence guard (FOUND-05 requirement)
    if (typeof(Chat).GetMethod("InputText") == null)
        Log.LogError("[ValheimEssentials] ERRO CRITICO: Chat.InputText nao encontrado — " +
                     "atualize o mod apos uma atualizacao do jogo!");

    Log.LogInfo($"{PluginName} v{PluginVersion} carregado!");
}
```

### Pattern 5: HomeManager.Load() Wiring via ZNet.Start Patch

**What:** HomeManager.Load() exists but has no caller in the current codebase. It must be called when the world loads. The correct hook is a Harmony Postfix on `ZNet.Start`.

**When to use:** Exactly once — on world load. Do NOT call in Plugin.Awake() because ZNet.instance is not available that early.

```csharp
// Source: .planning/research/ARCHITECTURE.md
[HarmonyPatch(typeof(ZNet), nameof(ZNet.Start))]
public static class ZNet_Start_Patch
{
    private static void Postfix()
    {
        HomeManager.Load();
        Plugin.Log.LogInfo("[ValheimEssentials] Homes carregadas.");
    }
}
```

### Pattern 6: FeedbackHelper

**What:** A static utility that wraps `Chat.instance.AddString()` to send a richtext-formatted PT-BR message to the local player's chat window. All user-facing messages in the mod flow through this helper.

**When to use:** Every command response — success, error, and "unknown command" messages.

```csharp
public static class FeedbackHelper
{
    // Orange [Essentials] prefix — color choice is Claude's discretion per CONTEXT.md
    private const string Prefix = "<color=orange>[Essentials]</color>";

    public static void Send(string message)
    {
        if (Chat.instance == null) return; // guard — Chat may not be ready during load
        Chat.instance.AddString($"{Prefix} {message}");
    }
}
```

Note: `Chat.instance.AddString()` adds a message to the local chat display only — it does not broadcast to other players. This is correct behavior for command feedback.

### Anti-Patterns to Avoid

- **Per-command Harmony patches on Chat.InputText:** If HomeCommand, BackCommand, etc. each register their own `[HarmonyPatch(typeof(Chat), "InputText")]`, Harmony patch ordering will cause unpredictable silencing. One CommandRouter, one patch.
- **Calling ZNet.instance or ZNet.m_world in Plugin.Awake():** These are null at startup. Only access after ZNet.Start fires.
- **Using `Harmony.UnpatchAll()` without a GUID:** This removes ALL patches from ALL loaded mods. The existing `_harmony.UnpatchSelf()` in Plugin.OnDestroy() is correct — do not change it.
- **Null-conditional `?.` on Unity GameObjects:** `Chat.instance?.AddString()` bypasses Unity's destroyed-object check. Use an explicit `if (Chat.instance != null)` guard instead.

---

## Don't Hand-Roll

| Problem | Don't Build | Use Instead | Why |
|---------|-------------|-------------|-----|
| Config file management | Custom INI/JSON parser | `Config.Bind<T>()` (BepInEx ConfigEntry) | Auto-generates `.cfg` file, handles reload, type-safe |
| Mod lifecycle (load/unload) | Manual DLL injection | `BaseUnityPlugin` + `Awake()`/`OnDestroy()` | BepInEx manages plugin lifecycle, log sources, config path |
| Runtime method patching | Custom IL injection | HarmonyX `[HarmonyPrefix]` / `[HarmonyPostfix]` | HarmonyX handles IL rewriting safely and is already bundled |
| File path management | Hardcoded paths | `BepInEx.Paths.ConfigPath` | Correct cross-platform base path; already used in HomeManager |
| Rich text color formatting | Custom chat packet | Unity rich text tags in `Chat.instance.AddString()` | The Valheim chat UI renders Unity rich text natively |

**Key insight:** The BepInEx + Harmony stack handles all infrastructure concerns. The mod code only needs to express game logic.

---

## Common Pitfalls

### Pitfall 1: Chat.InputText Method Name Changes After Valheim Update

**What goes wrong:** Valheim has renamed or refactored chat/terminal classes in past patches. If `Chat.InputText` no longer exists after an update, the Harmony patch silently fails — commands stop working with no obvious error.

**Why it happens:** Valheim's assemblies are not a stable API. The method moved to `Terminal` in one historical patch before returning to `Chat`.

**How to avoid:** (1) Verify method existence with dnSpy/ILSpy before initial implementation. (2) Add reflection guard in `Plugin.Awake()` that logs a prominent error if the method is missing (FOUND-05 requirement).

**Warning signs:** Commands produce no response after a Valheim game update; BepInEx log shows "Undefined target method" warning.

### Pitfall 2: Player Name as Dictionary Key (Data Collision)

**What goes wrong:** Two players with the same character name overwrite each other's homes. A player who renames their character loses all their homes. This is the current state of HomeManager.cs and BackManager.cs.

**Why it happens:** `GetPlayerName()` is the most visible identifier on a `Player` object. The numeric `GetPlayerID()` is less obvious but is the stable, unique key.

**How to avoid:** Replace `GetPlayerName()` with `GetPlayerID().ToString()` in both managers. Must be done in Phase 1 before any command is built on top.

**Warning signs:** Two friends share a Minecraft-style character name; or a player renames and loses data.

### Pitfall 3: HomeManager.Load() Has No Caller

**What goes wrong:** `HomeManager.Load()` exists and is correct, but is never called in the current codebase. Homes are never loaded from disk; all operations start with an empty dictionary.

**Why it happens:** The code was written without the ZNet lifecycle hook wired up.

**How to avoid:** Add a Harmony Postfix on `ZNet.Start` that calls `HomeManager.Load()`. This is the standard pattern for world-load initialization in Valheim mods (see ARCHITECTURE.md).

**Warning signs:** Homes silently disappear after a server restart even though the file exists.

### Pitfall 4: Non-Atomic Save Causes File Corruption

**What goes wrong:** `File.WriteAllLines()` is not atomic. If the process is killed mid-write, the file is truncated or empty. All homes are lost on the next server load.

**Why it happens:** `WriteAllLines` is the simplest file API and works for normal shutdowns. Crash scenarios expose the gap.

**How to avoid:** Write to `_currentFile + ".tmp"` first, then `File.Replace(tempFile, _currentFile, null)` for atomic swap. If the game crashes during the temp write, the original file is untouched.

**Warning signs:** `homes_worldname.txt` is 0 bytes after an unexpected shutdown.

### Pitfall 5: Accessing ZNet.instance Too Early

**What goes wrong:** `HomeManager.GetSavePath()` accesses `ZNet.instance` and `ZNet.m_world`. These are null during `Plugin.Awake()` — calling `Load()` from Awake() throws a NullReferenceException.

**Why it happens:** BepInEx calls `Awake()` at mod-load time, before the game world is initialized.

**How to avoid:** Never call `HomeManager.Load()` from `Awake()`. Gate it behind the `ZNet.Start` Postfix patch as described above. Guard with `if (ZNet.instance != null)` in any path that accesses ZNet.

### Pitfall 6: Cooldown Config Values Accidentally Applied

**What goes wrong:** Plugin.cs currently sets non-zero defaults for all cooldown ConfigEntries (e.g., `RtpCooldownSeconds` defaults to 60). If command handlers check these values, cooldowns are silently applied even though the project requirement is no cooldowns.

**Why it happens:** The config values exist for future extensibility but their defaults imply active enforcement.

**How to avoid:** Change all cooldown config defaults to `0` in Plugin.cs. Document that `0 = disabled`. Command handlers in Phase 2+ must check `if (value > 0)` before applying any cooldown; this phase leaves those handlers unimplemented.

---

## Code Examples

Verified patterns from official/community sources:

### BepInEx Plugin Metadata (FOUND-01)

```csharp
// Source: BepInEx official docs + existing Plugin.cs (correct pattern, keep as-is)
[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
public class Plugin : BaseUnityPlugin
{
    public const string PluginGuid = "com.jojo.valheimessentials";
    public const string PluginName = "ValheimEssentials";
    public const string PluginVersion = "1.0.0";

    private void Awake()
    {
        _harmony = Harmony.CreateAndPatchAll(Assembly.GetExecutingAssembly(), PluginGuid);
        // Method guard here (see Pattern 4)
        Log.LogInfo($"{PluginName} v{PluginVersion} carregado!");
    }

    private void OnDestroy()
    {
        _harmony?.UnpatchSelf(); // Do NOT change to Harmony.UnpatchAll() — see pitfalls
    }
}
```

### Cooldown Config Defaults Reset to 0 (Locked decision)

```csharp
// Change all cooldown defaults from their current positive values to 0
RtpCooldownSeconds  = Config.Bind("RTP",  "CooldownSeconds", 0,   "Cooldown do /rtp em segundos (0 = desativado)");
HomeCooldownSeconds = Config.Bind("Home", "CooldownSeconds", 0,   "Cooldown do /home em segundos (0 = desativado)");
BackCooldownSeconds = Config.Bind("Back", "CooldownSeconds", 0,   "Cooldown do /back em segundos (0 = desativado)");
```

### Unity Rich Text for PT-BR Feedback (FOUND-04)

```csharp
// The Valheim Chat UI renders Unity rich text tags natively
// Color choice is Claude's discretion — orange is used here per CONTEXT.md suggestion
Chat.instance.AddString("<color=orange>[Essentials]</color> Comando desconhecido. Digite /ajuda para ver os comandos.");
Chat.instance.AddString("<color=orange>[Essentials]</color> Você não tem nenhuma home salva.");
Chat.instance.AddString("<color=orange>[Essentials]</color> Home 'base' salva com sucesso!");
```

### Atomic Write Pattern (FOUND-05)

```csharp
// Source: .planning/research/PITFALLS.md (write-to-temp-then-rename pattern)
string tempFile = _currentFile + ".tmp";
File.WriteAllLines(tempFile, lines);
if (File.Exists(_currentFile))
    File.Replace(tempFile, _currentFile, null);   // atomic on NTFS and most Linux FS
else
    File.Move(tempFile, _currentFile);
```

---

## State of the Art

| Old Approach | Current Approach | When Changed | Impact |
|--------------|------------------|--------------|--------|
| `player.GetPlayerName()` as persistence key | `player.GetPlayerID().ToString()` | Must be fixed in Phase 1 | Prevents data collision between players with same name |
| `File.WriteAllLines()` direct write | Temp file + `File.Replace()` | Must be fixed in Phase 1 | Prevents file corruption on unexpected shutdown |
| Cooldown defaults at 60s/10s/5s | All cooldown defaults set to 0 | Must be fixed in Phase 1 | Aligns with project decision: no cooldowns for friend server |
| No `HomeManager.Load()` caller | ZNet.Start Postfix wires Load() | Must be added in Phase 1 | Without this, homes never load from disk |

**Deprecated/outdated in this codebase:**
- `GetPlayerName()` in HomeManager and BackManager: known bug, fix before Phase 2
- Non-atomic `File.WriteAllLines()` save: known risk, fix in Phase 1

---

## Open Questions

1. **Exact `Chat.InputText` signature in current Valheim build**
   - What we know: Community mods (ItsKaa/VChat, CrystalFerrai/BetterChat) all target the `Chat` class for input interception. The `InputText` name is the current community consensus (STACK.md, ARCHITECTURE.md). BetterChat patches `Chat.Update` via transpiler for a different purpose, not command interception.
   - What's unclear: Whether `Chat.InputText` is present in the exact Valheim build installed on the dev machine. A search revealed a community mention of `Terminal.InputText` in one error log, suggesting the method may sometimes be on `Terminal` instead of `Chat`.
   - Recommendation: **Decompile `assembly_valheim.dll` with dnSpy or ILSpy before writing the Harmony patch.** Search for `InputText` across all classes. The method-guard in Plugin.Awake() will catch it at runtime if the name is wrong, but it is far better to confirm before coding.

2. **`player.GetPlayerID()` method presence and exact return type**
   - What we know: STACK.md documents `GetPlayerID()` returning `long`. This is the community-verified stable identity approach.
   - What's unclear: Whether the method exists on the `Player` class in the exact installed assembly, versus being on a base class or behind a different name.
   - Recommendation: Confirm in the decompiled assembly. Fallback: `ZNet.instance.GetUID()` (the local UID) can be used for the local player if `GetPlayerID()` is absent.

3. **`Chat.instance.AddString()` signature for FeedbackHelper**
   - What we know: `AddString()` is documented in the architecture research and is used by multiple reference mods.
   - What's unclear: Whether the current build expects a string-only overload or a richer type (e.g., `UserInfo` sender param).
   - Recommendation: Verify signature via decompiler; the method has an overload history. The most common current form is `AddString(string text)`.

---

## Validation Architecture

### Test Framework

| Property | Value |
|----------|-------|
| Framework | None detected in project — manual in-game testing |
| Config file | None |
| Quick run command | Load mod in-game, type commands in chat, observe BepInEx log and chat window |
| Full suite command | Run all success criteria from ROADMAP.md in-game |

No automated unit test framework is present in the project. The mod's functionality requires the Valheim runtime (Unity mono, ZNet, Chat class) — standard C# test frameworks (xUnit, NUnit) cannot easily stub these. Validation is in-game.

### Phase Requirements → Test Map

| Req ID | Behavior | Test Type | Verification Method | Infrastructure Exists? |
|--------|----------|-----------|---------------------|----------------------|
| FOUND-01 | Plugin loads; BepInEx log shows GUID and version without errors | smoke | Launch game; check `BepInEx/LogOutput.log` for `ValheimEssentials v1.0.0 carregado!` and no exceptions | Manual — no file needed |
| FOUND-02 | Typing `/test` in chat does not appear as a chat message | smoke | Type `/test` in game chat; verify it is not broadcast; verify BepInEx log shows CommandRouter dispatch | Manual in-game |
| FOUND-03 | HomeManager and BackManager use Steam ID as key | code inspection | Read GetPlayerId() in HomeManager.cs and SavePosition() in BackManager.cs — must call `GetPlayerID()` not `GetPlayerName()` | Manual code review |
| FOUND-04 | Unknown command produces PT-BR feedback in chat | smoke | Type `/xyz` in chat; verify `[Essentials] Comando desconhecido` appears in chat window in orange | Manual in-game |
| FOUND-05 | Method-guard in Plugin.Awake() logs error if target method missing | code inspection | Confirm reflection guard for `Chat.InputText` exists in Awake(); optionally test by temporarily renaming the method name in patch attribute | Manual code review |

### Sampling Rate

- **Per task commit:** Build the project (verify zero compiler errors); launch game; check LogOutput.log
- **Per wave merge:** Run all 5 FOUND requirements manually in-game
- **Phase gate:** All 5 success criteria from ROADMAP.md confirmed before `/gsd:verify-work`

### Wave 0 Gaps

- No automated test framework setup needed — this is a game mod with no testable non-game logic in Phase 1.
- In-game test checklist (created in Wave 0 or verification step): covers all 5 FOUND requirements.

---

## Sources

### Primary (HIGH confidence)
- `.planning/research/STACK.md` — BepInEx 5.4.23.3, HarmonyX, net462 target, `GetPlayerID()` API, `Chat.InputText` community consensus
- `.planning/research/ARCHITECTURE.md` — CommandRouter pattern, ZNet.Start Postfix for Load(), component structure, data flows
- `.planning/research/PITFALLS.md` — Player name collision, atomic write, method-guard, ZNet null access timing
- Existing project files `Plugin.cs`, `HomeManager.cs`, `BackManager.cs` — direct inspection of current defects and correct patterns

### Secondary (MEDIUM confidence)
- [BepInExPack_Valheim on Thunderstore](https://thunderstore.io/c/valheim/p/denikson/BepInExPack_Valheim/) — version 5.4.23.3 confirmed
- [CrystalFerrai/ValheimMods BetterChat](https://github.com/CrystalFerrai/ValheimMods/blob/master/BetterChat/BetterChatPlugin.cs) — confirms `Chat` class is the correct target for chat patching; uses `Chat.Update` transpiler for a different purpose
- [Valheim Modding Best Practices Wiki](https://github.com/Valheim-Modding/Wiki/wiki/Best-Practices) — UnpatchSelf() pattern, Unity null check, logging standards
- [M4cs Valheim Server RPC Guide](https://github.com/M4cs/Valheim-Server-RPC-Guide/blob/master/README.md) — ZRoutedRpc patterns (relevant to later phases, not Phase 1)

### Tertiary (LOW confidence — flag for validation)
- WebSearch mention of `Terminal.InputText` in a Nexus Mods error log — suggests the method may sometimes be on `Terminal` rather than `Chat` in some Valheim versions. Unverified. Requires decompiler confirmation.

---

## Metadata

**Confidence breakdown:**
- Standard stack: HIGH — BepInEx 5.4.23.3 stack is stable and confirmed; project references already correct
- Architecture: HIGH — Patterns sourced from prior project research (ARCHITECTURE.md) which was itself built from official references
- Pitfalls: HIGH — Sourced from prior PITFALLS.md plus direct code inspection of existing files
- Chat.InputText exact signature: MEDIUM — Community consensus points to this method, but Valheim updates have moved it before; requires decompiler verification before coding

**Research date:** 2026-03-15
**Valid until:** 2026-04-15 (30-day window for stable BepInEx stack; shorter if Valheim ships a patch that touches the Chat class)
