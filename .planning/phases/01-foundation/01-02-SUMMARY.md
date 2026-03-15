---
phase: 01-foundation
plan: 02
subsystem: command-routing
tags: [harmony, chat, feedback, command-router, znet]
dependency_graph:
  requires: [Plugin.cs, HomeManager.cs]
  provides: [FeedbackHelper.cs, CommandRouter.cs]
  affects: [all future command implementations in Phase 2]
tech_stack:
  added: []
  patterns: [Single-dispatch Harmony Prefix, Unity explicit null guard]
key_files:
  created:
    - FeedbackHelper.cs
    - CommandRouter.cs
  modified: []
decisions:
  - "dotnet build fails with missing-DLL errors on this machine — pre-existing environment issue (Valheim not installed), not caused by our code; all errors are CS0246 type-not-found for BepInEx/HarmonyLib/UnityEngine assemblies identical to pre-existing files"
metrics:
  duration: "~2 minutes"
  completed: "2026-03-15"
  tasks_completed: 2
  tasks_total: 2
  files_created: 2
  files_modified: 0
---

# Phase 1 Plan 02: Command Routing Infrastructure Summary

**One-liner:** Single Harmony Prefix command dispatch on Chat.InputText with PT-BR FeedbackHelper and ZNet.Start hook wiring HomeManager.Load().

## What Was Built

Two new files completing the Phase 1 foundation:

**FeedbackHelper.cs** — Static utility class all future commands will use to send formatted messages to the player's local chat. Renders an orange `[Essentials]` prefix via Unity rich text. Uses explicit `== null` guard (not `?.`) to avoid Unity destroyed-object false-negatives.

**CommandRouter.cs** — Contains two Harmony patches:
1. `CommandRouter` — single Prefix on `Chat.InputText` that intercepts all `/command` messages, strips the prefix, lowercases the command, and dispatches. Returns `false` to suppress command text from chat; returns `true` to pass normal chat through unmodified.
2. `ZNet_Start_Patch` — Postfix on `ZNet.Start` that calls `HomeManager.Load()` on world load, fixing the missing-caller bug identified in Plan 01.

## Tasks Completed

| Task | Name | Commit | Files |
|------|------|--------|-------|
| 1 | Create FeedbackHelper.cs | 1858c1b | FeedbackHelper.cs |
| 2 | Create CommandRouter.cs | 6dd8c84 | CommandRouter.cs |

## Verification Results

All plan verification checks passed:

- `grep "HarmonyPatch.*Chat" CommandRouter.cs` — confirmed `[HarmonyPatch(typeof(Chat), nameof(Chat.InputText))]`
- `grep "HomeManager.Load" CommandRouter.cs` — confirmed world-load wiring inside ZNet_Start_Patch
- `grep "Comando desconhecido" CommandRouter.cs` — confirmed PT-BR unknown command message
- `grep "color=orange.*Essentials" FeedbackHelper.cs` — confirmed orange [Essentials] prefix

`dotnet build` — fails with CS0246 (type not found) across all project files due to missing Valheim/BepInEx/Unity DLL references. This is a pre-existing environment issue: Valheim is not installed on this machine. Our new files introduce zero new error types. All errors are missing-assembly reference errors identical to those in BackManager.cs, HomeManager.cs, and Plugin.cs that existed before this plan.

## Design Decisions

- **Single dispatch point:** Only `CommandRouter` patches `Chat.InputText` — all future commands add a `case` to `Dispatch()`, never a new patch (locked decision from planning)
- **Case-insensitive commands:** `ToLowerInvariant()` before switch — `/HOME` and `/home` both work
- **Explicit null guard:** `if (Chat.instance == null) return;` rather than `Chat.instance?.` — Unity overrides null-conditional for destroyed GameObjects
- **`return false` for commands:** Suppresses the `/command` text from appearing in chat window; `return true` for non-commands preserves vanilla behavior

## Deviations from Plan

None — plan executed exactly as written.

## Self-Check

- [x] FeedbackHelper.cs exists at C:/Users/JoJo/Desktop/ValheimMod/FeedbackHelper.cs
- [x] CommandRouter.cs exists at C:/Users/JoJo/Desktop/ValheimMod/CommandRouter.cs
- [x] Commit 1858c1b exists (FeedbackHelper)
- [x] Commit 6dd8c84 exists (CommandRouter)
