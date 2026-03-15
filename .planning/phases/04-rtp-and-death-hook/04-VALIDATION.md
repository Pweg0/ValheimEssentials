---
phase: 4
slug: rtp-and-death-hook
status: draft
nyquist_compliant: false
wave_0_complete: false
created: 2026-03-15
---

# Phase 4 — Validation Strategy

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
| 04-01-01 | 01 | 1 | BACK-03 | code inspection | `grep -n "PositionType\|Death\|Teleport" BackManager.cs` | ✅ | ⬜ pending |
| 04-01-02 | 01 | 1 | RTP-01,RTP-02,RTP-03 | code inspection | `grep -n "\"rtp\"\|GetSolidHeight\|RtpMinRange" CommandRouter.cs` | ✅ | ⬜ pending |
| 04-01-03 | 01 | 1 | BACK-03 | code inspection | `grep -n "OnDeath\|Character\|BackManager" CommandRouter.cs` | ✅ | ⬜ pending |

*Status: ⬜ pending · ✅ green · ❌ red · ⚠️ flaky*

---

## Wave 0 Requirements

Existing infrastructure covers all phase requirements. BackManager refactor extends existing file.

---

## Manual-Only Verifications

| Behavior | Requirement | Why Manual | Test Instructions |
|----------|-------------|------------|-------------------|
| /rtp lands on solid ground | RTP-01,RTP-02 | Requires running Valheim | Use /rtp, verify land not ocean |
| /rtp failure after 30 tries | RTP-03 | Hard to trigger naturally | May need to test on small island world |
| /back after death shows death msg | BACK-03 | Requires dying in game | Die, /back, verify "local da morte" message |
| /back after TP shows teleport msg | BACK-03 | Requires teleporting | /home, /back, verify "posição anterior" message |

---

## Validation Sign-Off

- [ ] All tasks have `<automated>` verify or Wave 0 dependencies
- [ ] Sampling continuity: no 3 consecutive tasks without automated verify
- [ ] Wave 0 covers all MISSING references
- [ ] No watch-mode flags
- [ ] Feedback latency < 5s
- [ ] `nyquist_compliant: true` set in frontmatter

**Approval:** pending
