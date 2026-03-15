---
phase: 2
slug: local-commands
status: draft
nyquist_compliant: false
wave_0_complete: false
created: 2026-03-15
---

# Phase 2 — Validation Strategy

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
| 02-01-01 | 01 | 1 | BACK-02 | code inspection | `grep -n "BackManager.SavePosition\|TeleportTo\|distantTeleport" TeleportHelper.cs` | ❌ W0 | ⬜ pending |
| 02-01-02 | 01 | 1 | HOME-01 | code inspection | `grep -n "sethome\|SetHome\|FeedbackHelper" CommandRouter.cs` | ✅ | ⬜ pending |
| 02-01-03 | 01 | 1 | HOME-02 | code inspection | `grep -n "\"home\"\|GetHome\|TeleportHelper" CommandRouter.cs` | ✅ | ⬜ pending |
| 02-01-04 | 01 | 1 | HOME-03 | code inspection | `grep -n "delhome\|RemoveHome" CommandRouter.cs` | ✅ | ⬜ pending |
| 02-01-05 | 01 | 1 | HOME-04 | code inspection | `grep -n "homes\|GetHomeNames" CommandRouter.cs` | ✅ | ⬜ pending |
| 02-01-06 | 01 | 1 | BACK-01 | code inspection | `grep -n "\"back\"\|GetLastPosition\|TeleportHelper" CommandRouter.cs` | ✅ | ⬜ pending |

*Status: ⬜ pending · ✅ green · ❌ red · ⚠️ flaky*

---

## Wave 0 Requirements

- [ ] `TeleportHelper.cs` — new file, wraps Player.TeleportTo with BackManager.SavePosition

---

## Manual-Only Verifications

| Behavior | Requirement | Why Manual | Test Instructions |
|----------|-------------|------------|-------------------|
| /sethome saves and persists | HOME-01, HOME-05 | Requires running Valheim | Set home, restart server, check /homes |
| /home teleports to saved position | HOME-02 | Requires running Valheim | Set home, move away, /home, verify position |
| /back returns to pre-teleport position | BACK-01 | Requires running Valheim | Teleport, /back, verify position |
| Atomic write survives crash | HOME-05 | Requires process kill during save | Kill process during save, verify file intact |

---

## Validation Sign-Off

- [ ] All tasks have `<automated>` verify or Wave 0 dependencies
- [ ] Sampling continuity: no 3 consecutive tasks without automated verify
- [ ] Wave 0 covers all MISSING references
- [ ] No watch-mode flags
- [ ] Feedback latency < 5s
- [ ] `nyquist_compliant: true` set in frontmatter

**Approval:** pending
