---
phase: 1
slug: foundation
status: draft
nyquist_compliant: false
wave_0_complete: false
created: 2026-03-15
---

# Phase 1 — Validation Strategy

> Per-phase validation contract for feedback sampling during execution.

---

## Test Infrastructure

| Property | Value |
|----------|-------|
| **Framework** | Manual verification + BepInEx log inspection |
| **Config file** | none — Valheim mod, no unit test framework |
| **Quick run command** | `dotnet build` (compile check) |
| **Full suite command** | `dotnet build && echo "Build succeeded"` |
| **Estimated runtime** | ~5 seconds |

---

## Sampling Rate

- **After every task commit:** Run `dotnet build`
- **After every plan wave:** Run `dotnet build && echo "Build succeeded"`
- **Before `/gsd:verify-work`:** Full build must be green
- **Max feedback latency:** 5 seconds

---

## Per-Task Verification Map

| Task ID | Plan | Wave | Requirement | Test Type | Automated Command | File Exists | Status |
|---------|------|------|-------------|-----------|-------------------|-------------|--------|
| 01-01-01 | 01 | 1 | FOUND-01 | build | `dotnet build` | ✅ | ⬜ pending |
| 01-01-02 | 01 | 1 | FOUND-03 | code inspection | `grep -n "GetPlayerID\|GetPlayerName" *.cs` | ✅ | ⬜ pending |
| 01-01-03 | 01 | 1 | FOUND-05 | code inspection | `grep -n "MethodExists\|MethodInfo\|GetMethod" Plugin.cs` | ✅ | ⬜ pending |
| 01-02-01 | 02 | 1 | FOUND-02 | build | `dotnet build` | ✅ | ⬜ pending |
| 01-02-02 | 02 | 1 | FOUND-04 | code inspection | `grep -n "AddString\|FeedbackHelper" *.cs` | ✅ | ⬜ pending |

*Status: ⬜ pending · ✅ green · ❌ red · ⚠️ flaky*

---

## Wave 0 Requirements

Existing infrastructure covers all phase requirements. No test framework needed — this is a Valheim BepInEx mod where verification is build success + code inspection + in-game testing.

---

## Manual-Only Verifications

| Behavior | Requirement | Why Manual | Test Instructions |
|----------|-------------|------------|-------------------|
| Mod loads in-game | FOUND-01 | Requires running Valheim | Launch game, check BepInEx log for plugin GUID |
| Chat commands intercepted | FOUND-02 | Requires running Valheim with chat | Type /test in chat, verify it doesn't broadcast |
| Unknown command feedback | FOUND-04 | Requires running Valheim | Type /invalidcmd, verify [Essentials] feedback message |

---

## Validation Sign-Off

- [ ] All tasks have `<automated>` verify or Wave 0 dependencies
- [ ] Sampling continuity: no 3 consecutive tasks without automated verify
- [ ] Wave 0 covers all MISSING references
- [ ] No watch-mode flags
- [ ] Feedback latency < 5s
- [ ] `nyquist_compliant: true` set in frontmatter

**Approval:** pending
