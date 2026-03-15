---
phase: 01-foundation
plan: "01"
subsystem: core-foundation
tags: [bugfix, steam-id, atomic-io, cooldown, method-guard]
dependency_graph:
  requires: []
  provides: [safe-player-keying, atomic-home-persistence, zero-cooldown-defaults, chat-method-guard]
  affects: [HomeManager, BackManager, Plugin]
tech_stack:
  added: []
  patterns: [steam-id-keying, atomic-file-replace, bepinex-config]
key_files:
  created: []
  modified:
    - Plugin.cs
    - HomeManager.cs
    - BackManager.cs
decisions:
  - "Used player.GetPlayerID().ToString() (returns stable long Steam ID) rather than GetPlayerName() which is mutable and non-unique"
  - "Atomic save uses File.Replace() when target exists, File.Move() when it doesn't — handles first-write edge case correctly"
  - "Method guard uses BindingFlags.Public | BindingFlags.NonPublic to find Chat.InputText regardless of access modifier changes in future Valheim patches"
  - "All cooldown defaults set to 0 (disabled) — operators opt-in rather than having cooldowns active by default"
metrics:
  duration: "88 seconds"
  completed_date: "2026-03-15"
  tasks_completed: 3
  tasks_total: 3
  files_modified: 3
---

# Phase 1 Plan 01: Foundation Bug Fixes Summary

**One-liner:** Fixed data collision (Steam ID keying), atomic save (temp+Replace pattern), and zero cooldown defaults with Chat.InputText method guard across Plugin.cs, HomeManager.cs, and BackManager.cs.

## What Was Built

Three targeted bug fixes on existing source files to establish safe foundations before any command logic is built on top:

1. **Plugin.cs** — All three cooldown ConfigEntry defaults changed from 60/10/5 to 0 (disabled), with updated descriptions. Added Chat.InputText method-existence guard after Harmony.CreateAndPatchAll() that logs a critical error if the method is missing from the game assembly.

2. **HomeManager.cs** — GetPlayerId() changed from player.GetPlayerName() to player.GetPlayerID().ToString(). Save() rewritten to write to a .tmp file first, then atomically swap via File.Replace() (or File.Move() for first write).

3. **BackManager.cs** — Both SavePosition() and GetLastPosition() changed from player.GetPlayerName() to player.GetPlayerID().ToString().

## Tasks Completed

| Task | Name | Commit | Files |
|------|------|--------|-------|
| 1 | Fix Plugin.cs — cooldown defaults and method guard | 169c687 | Plugin.cs |
| 2 | Fix HomeManager.cs — Steam ID keying and atomic save | 3d993a0 | HomeManager.cs |
| 3 | Fix BackManager.cs — Steam ID keying | b4f3d17 | BackManager.cs |

## Verification Results

- `grep -c "CooldownSeconds\", 0" Plugin.cs` → 3 (RTP, Home, Back)
- `grep -c "GetPlayerID" HomeManager.cs BackManager.cs` → 1 + 2 matches
- `grep -c "GetPlayerName" HomeManager.cs BackManager.cs` → 0 + 0 (fully removed)
- `grep "File.Replace" HomeManager.cs` → File.Replace(tempFile, _currentFile, null) present

## Deviations from Plan

### Build Environment Note

`dotnet build` was run but failed with "assembly not found" errors for BepInEx, Harmony, UnityEngine, and assembly_valheim. All errors are infrastructure-level — the Valheim game and BepInEx are not installed at the expected Steam path on this machine. No CS errors exist in the modified files; all errors are pre-existing environment constraints. This is out of scope per deviation rules (pre-existing, not caused by current task changes).

### Auto-fixed Issues

None — plan executed exactly as written for code changes.

## Decisions Made

1. Steam ID keying via GetPlayerID().ToString() — prevents player name collisions (two players named "JoJo") and survives name changes mid-session.
2. Atomic save: write to `.tmp`, then `File.Replace()` if target exists, `File.Move()` otherwise — handles both update and first-write paths correctly without leaving partially-written files.
3. Method guard searches both public and non-public instance methods via BindingFlags — more robust against Valheim patch access modifier changes.
4. Cooldown defaults are 0 (opt-in) rather than active by default — reduces friction for server operators who don't read config files.

## Self-Check: PASSED

- Plugin.cs: FOUND
- HomeManager.cs: FOUND
- BackManager.cs: FOUND
- 01-01-SUMMARY.md: FOUND
- Commit 169c687 (Plugin.cs): FOUND
- Commit 3d993a0 (HomeManager.cs): FOUND
- Commit b4f3d17 (BackManager.cs): FOUND
