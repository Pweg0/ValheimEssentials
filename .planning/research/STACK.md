# Stack Research

**Domain:** Valheim BepInEx mod — teleportation/essentials (chat commands, persistence, multiplayer RPC)
**Researched:** 2026-03-15
**Confidence:** MEDIUM — Core stack is HIGH; specific internal API names (chat hook method, player.TeleportTo) are MEDIUM because Valheim updates have historically moved these without notice.

---

## Recommended Stack

### Core Technologies

| Technology | Version | Purpose | Why Recommended |
|------------|---------|---------|-----------------|
| BepInEx | 5.4.23.3 | Mod loader and plugin host | The only widely-used mod loader for Valheim. Ships pre-configured as "BepInExPack_Valheim" on Thunderstore. BepInEx 6.x exists but is not supported by the Valheim community pack — all community tooling, guides, and reference mods target 5.x. |
| HarmonyX | Bundled with BepInEx 5.4.23.3 | Runtime IL patching to hook game methods | Ships as `0Harmony.dll` inside BepInEx core. Valheim's internal code is not extendable — Harmony is the only way to intercept game methods (chat input, player death, game start). Used by every major Valheim mod. |
| .NET Framework 4.6.2 | net462 | Target framework for compilation | Valheim itself runs on Unity with .NET 4.6.2. This is not negotiable — targeting a higher framework version will produce a mod that cannot load in the game's runtime. |
| UnityEngine | Bundled with Valheim | Physics, transforms, Vector3, coroutines | Valheim is a Unity game. You must reference `UnityEngine.dll` and `UnityEngine.CoreModule.dll` from the game's `unstripped_corlib` folder (not from NuGet — the game ships its own unstripped versions). |

### Supporting Libraries

| Library | Version | Purpose | When to Use |
|---------|---------|---------|-------------|
| BepInEx.AssemblyPublicizer.MSBuild | Latest NuGet | Makes private Valheim classes/methods accessible without reflection | Use if you want cleaner code accessing internal game state. Alternative to dragging DLLs onto AssemblyPublicizer.exe. The project already references the raw DLLs directly — either approach works, this NuGet approach is less setup. |
| Jotunn (JotunnLib) | 2.x | Higher-level abstraction for RPCs, custom items, GUI | Do NOT use for this mod. It adds a hard dependency that all players must install. This mod's feature set (chat commands, teleportation, file persistence) is fully achievable with vanilla Valheim + Harmony + BepInEx. Jotunn is valuable for mods that add items, recipes, or need complex RPC chunking — none of which applies here. |
| System.Text.Json / Newtonsoft.Json | — | JSON serialization for persistence | Do NOT add a JSON library. The current pipe-delimited flat-file format in HomeManager.cs is the correct choice for this mod. External JSON packages create deployment friction (dll must ship alongside plugin). The simple format is human-readable and sufficient. |

### Development Tools

| Tool | Purpose | Notes |
|------|---------|-------|
| Visual Studio 2022 or JetBrains Rider | IDE with C# compilation | The project already targets net462 with `<LangVersion>latest</LangVersion>` — both IDEs support this. Rider has better decompiler integration (useful for inspecting Valheim internals). |
| dnSpy or ILSpy | Decompile Valheim assemblies to discover API | Essential. Before writing any Harmony patch, decompile `assembly_valheim.dll` to find the exact class name, method name, and signature. Chat input, player death, and game start have all moved between Valheim patches — always verify the current signature before patching. |
| r2modman or Thunderstore Mod Manager | Install BepInEx + manage test mods | The simplest way to get a correctly-configured BepInEx 5.4.23.3 into a local Valheim install. The project's `.csproj` post-build copy target handles deploying the compiled DLL. |
| RuntimeUnityEditor | Inspect live Unity scene hierarchy | Useful for finding the exact GameObject path to `Player`, `Chat`, `ZNet` at runtime when decompiled code is ambiguous. |

---

## Project Setup (This Mod Specifically)

The project already has the correct structure. Key points to verify/maintain:

```xml
<!-- Correct target framework — do not change -->
<TargetFramework>net462</TargetFramework>

<!-- References must point to YOUR local Valheim install -->
<!-- assembly_valheim.dll — main game code -->
<!-- 0Harmony.dll — Harmony patcher (from BepInEx core) -->
<!-- BepInEx.dll — plugin host -->
<!-- UnityEngine.dll + UnityEngine.CoreModule.dll — from unstripped_corlib -->
```

The post-build copy target is correct and the standard pattern in the Valheim modding community.

---

## Key Valheim APIs for This Mod

These are the game-internal APIs the mod depends on. Confidence is MEDIUM because Valheim updates have historically renamed or moved these.

### Chat Command Interception

**Current approach (verified against community mods):** Patch `Chat.InputText` using `[HarmonyPatch(typeof(Chat), "InputText")]`. The `Chat` class has undergone renames — some older mods patched `AddString`, which was later moved to `Terminal`. After a 2022/2023 patch, the community converged on patching `Chat.InputText` as a Prefix patch. Always return `false` from the Prefix to consume the command and prevent the game from processing it as normal chat.

**WARNING:** Verify the current method name by decompiling `assembly_valheim.dll` before patching. Valheim has broken chat mods repeatedly by renaming this method. Use dnSpy/ILSpy to confirm the exact method signature.

### Teleportation

**API:** `Player.TeleportTo(Vector3 position, Quaternion rotation, bool distantTeleport)` — this is the correct method as of recent Valheim versions. Set `distantTeleport: true` for world-scale teleports.

**Multiplayer consideration:** In single-player and peer-to-peer, the local player object is available as `Player.m_localPlayer`. In a dedicated server setup, the server does not run a player — it must send an RPC to the target client to execute `TeleportTo` on their local player. Use `ZRoutedRpc.instance.InvokeRoutedRpc(targetPeerID, "RPC_YourModTeleport", zpackage)` with a ZPackage containing `Vector3` position.

### Player Identity

**Use `player.GetPlayerID()` (returns `long`)** — this is the SteamID64-equivalent identifier that is stable across sessions. Do NOT use `player.GetPlayerName()` (what HomeManager.cs currently does) as the persistence key — player names can be changed and are not unique. For TPA request matching in chat, player names are fine to display and for the command argument, but the save file key should be the numeric player ID.

**To find a player by name for /tpa:** Iterate `Player.GetAllPlayers()` (client-side) or `ZNet.instance.GetPeerConnections()` (server-side) and match on `GetPlayerName()`.

### Persistence Path

`BepInEx.Paths.ConfigPath` is correct. World-scoped files via `ZNet.m_world.m_name` is the correct pattern. Already implemented correctly in HomeManager.cs.

### RPC Registration

Register RPCs in a `[HarmonyPatch(typeof(Game), "Start")]` Prefix patch:

```csharp
ZRoutedRpc.instance.Register<ZPackage>("VE_TeleportTo", RPC_TeleportTo);
```

Invoke from client to server, then server to target client (validated relay pattern).

---

## Alternatives Considered

| Recommended | Alternative | When to Use Alternative |
|-------------|-------------|-------------------------|
| Vanilla ZRoutedRpc for RPC | Jotunn CustomRPC | Only use Jotunn if transferring large data packages (>64KB) or needing coroutine-based chunking. For a teleport (Vector3 + player ID) Jotunn adds unnecessary dependency weight. |
| Pipe-delimited flat file (current) | JSON (Newtonsoft / System.Text.Json) | Use JSON if the data model becomes deeply nested or if human-editing of the file is a requirement. For flat key-value home data, the pipe format is simpler and requires no extra DLL. |
| BepInEx 5.4.23.3 | BepInEx 6.x | Use BepInEx 6.x only if targeting a game that ships with .NET 6+ runtime. Valheim uses Unity's mono runtime (.NET 4.6.2). The Valheim community pack is 5.x and all reference mods target it. |
| Player.GetPlayerID() (long) for persistence keys | Player.GetPlayerName() (string) | Use name only for display and command argument matching. Never as a save file key — names change and collide. |
| net462 target framework | net6.0 or net8.0 | Never for Valheim. The game's mono runtime cannot load assemblies targeting modern .NET. |

---

## What NOT to Use

| Avoid | Why | Use Instead |
|-------|-----|-------------|
| Jotunn as a dependency | Forces all server players to install it; this mod's scope doesn't need its abstractions | Vanilla `ZRoutedRpc` + `ZPackage` |
| `Debug.Log()` for logging | Indistinguishable from game engine logs; no filtering | `Plugin.Log.LogInfo()` / `LogError()` via BepInEx `ManualLogSource` |
| `UnpatchAll()` without specifying mod GUID | Unpatches ALL mods in the process, can corrupt save state | `_harmony.UnpatchSelf()` (already done correctly in Plugin.cs) |
| Null-conditional operators (`?.`) on Unity GameObjects | Bypasses Unity's destruction check — `gameObject?.method()` can return true on a destroyed object | Explicit null check: `if (gameObject != null)` or `TryGetComponent()` |
| Player name as persistence key | Names are not unique and can be changed mid-session | `player.GetPlayerID()` returns `long` (SteamID-based) |
| NuGet packages that bundle DLLs (e.g., Newtonsoft.Json) | The extra DLL must be deployed alongside the plugin DLL into BepInEx/plugins — easy to miss, breaks the mod silently | Use built-in .NET 4.6.2 types or a zero-dependency approach |
| Patching chat methods by name without verifying current signature | Valheim has renamed chat/terminal methods across patches, causing "method not found" errors that silently skip the patch | Decompile `assembly_valheim.dll` with dnSpy/ILSpy before each major game update |

---

## Stack Patterns by Variant

**If running on a dedicated server (current target):**
- Server has no local `Player.m_localPlayer` — commands entered in chat arrive server-side via the chat RPC
- Teleportation must be executed client-side via an RPC: server validates, then calls `InvokeRoutedRpc(targetClientPeerID, "RPC_Teleport", zpackage)`
- `ZNet.instance.GetPeerConnections()` to enumerate online players server-side

**If running peer-to-peer (host is also a player):**
- The host player IS `Player.m_localPlayer` when they type commands
- Other players still need RPC delivery for their teleport execution
- Same RPC pattern applies, but the host case can short-circuit to direct `Player.TeleportTo()`

**For /rtp random teleport specifically:**
- Generate a random `Vector3` within the configured range
- Validate the Y coordinate with `ZoneSystem.instance.GetSolidHeight(x, z, out float height)` to land on terrain, not underground
- Apply a small upward offset (+2f) to avoid clipping into ground

---

## Version Compatibility

| Package | Compatible With | Notes |
|---------|-----------------|-------|
| BepInEx 5.4.23.3 | Valheim current (2025) | Maintained by Azumatt/Vapok/Margmas; updated alongside Valheim patches |
| HarmonyX (0Harmony.dll) | Bundled in BepInEx 5.4.23.3 | Do not reference HarmonyX separately via NuGet — use the bundled version to avoid version conflicts |
| net462 | Unity mono runtime (Valheim) | Non-negotiable; changing breaks mod loading |
| assembly_valheim.dll | Specific Valheim build | Must be re-referenced from the locally-installed game when Valheim updates; publicized versions are per-build |

---

## Sources

- [BepInExPack_Valheim on Thunderstore](https://thunderstore.io/c/valheim/p/denikson/BepInExPack_Valheim/) — confirmed version 5.4.23.3 (HIGH confidence)
- [Valheim-Modding/Wiki Best Practices](https://github.com/Valheim-Modding/Wiki/wiki/Best-Practices) — logging, patching safety, dependency declarations (HIGH confidence)
- [Valheim-Modding/Wiki RPC Reference Sheet](https://github.com/Valheim-Modding/Wiki/wiki/RPC-System-Reference-Sheet) — ZRoutedRpc API, ZPackage types (HIGH confidence)
- [M4cs Valheim Server RPC Guide](https://github.com/M4cs/Valheim-Server-RPC-Guide/blob/master/README.md) — ZPackage serialization, server validation pattern (MEDIUM confidence)
- [Jotunn RPC Tutorial](https://valheim-modding.github.io/Jotunn/tutorials/rpcs.html) — confirms Jotunn RPC is overkill for small payloads (HIGH confidence)
- [RandyKnapp ValheimModding Getting Started](https://github.com/RandyKnapp/ValheimMods/blob/main/ValheimModding-GettingStarted.md) — project setup, assembly references, net462 confirmation (HIGH confidence)
- [Measurity/ModTemplateValheim](https://github.com/Measurity/ModTemplateValheim) — MSBuild publicizer pattern, BepInEx.AssemblyPublicizer.MSBuild NuGet (MEDIUM confidence)
- [ItsKaa/VChat issue #15](https://github.com/ItsKaa/VChat/issues/15) — evidence of Chat method being moved to Terminal class in older patch; warns that chat hook method names are unstable (MEDIUM confidence)
- Player identity research via uMod community and SteamID admin docs — SteamID64 as authoritative ID (MEDIUM confidence, WebSearch-only for the modding API specifics)

---

*Stack research for: ValheimEssentials — BepInEx teleportation/essentials mod*
*Researched: 2026-03-15*
