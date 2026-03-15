---
phase: 3
slug: tpa
status: draft
nyquist_compliant: false
wave_0_complete: false
created: 2026-03-15
---

# Phase 3 — Validation Strategy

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
| 03-01-01 | 01 | 1 | TPA-01,TPA-03 | code inspection | `grep -n "TpaManager\|PendingRequest\|Dictionary" TpaManager.cs` | ❌ W0 | ⬜ pending |
| 03-01-02 | 01 | 1 | TPA-04 | code inspection | `grep -n "ZRoutedRpc\|Register\|VE_Tpa" RpcChannels.cs` | ❌ W0 | ⬜ pending |
| 03-01-03 | 01 | 1 | TPA-01,TPA-02 | code inspection | `grep -n "\"tpa\"\|\"tpaccept\"\|Dispatch" CommandRouter.cs` | ✅ | ⬜ pending |

*Status: ⬜ pending · ✅ green · ❌ red · ⚠️ flaky*

---

## Wave 0 Requirements

- [ ] `TpaManager.cs` — new file, pending request state management + expiry coroutine
- [ ] `RpcChannels.cs` — new file, ZRoutedRpc registration and handlers

---

## Manual-Only Verifications

| Behavior | Requirement | Why Manual | Test Instructions |
|----------|-------------|------------|-------------------|
| /tpa sends request cross-client | TPA-01 | Requires 2 players on server | Player A /tpa PlayerB, verify B sees message |
| /tpaccept teleports requester | TPA-02 | Requires 2 players on server | B /tpaccept, verify A teleports to B |
| Request expires after 60s | TPA-03 | Requires waiting + server | Wait 60s, verify both get expiry message |
| Works on dedicated server | TPA-04 | Requires dedicated server | Test all TPA flow on dedicated server |

---

## Validation Sign-Off

- [ ] All tasks have `<automated>` verify or Wave 0 dependencies
- [ ] Sampling continuity: no 3 consecutive tasks without automated verify
- [ ] Wave 0 covers all MISSING references
- [ ] No watch-mode flags
- [ ] Feedback latency < 5s
- [ ] `nyquist_compliant: true` set in frontmatter

**Approval:** pending
