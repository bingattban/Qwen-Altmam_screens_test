# Native migration progress — 2026-12-17

Verified main: `1c7047522f2441ceace86e5b511d4ceee7abd7a4` ([PR #317](https://github.com/bingattban/Qwen-Altmam_screens_test/pull/317)); G01 login and founder UI parity increment merged after exact-head Core and Release and prior main gates passed. Detailed baseline reconciliation remains open. This branch proposes native idle-presentation parity; no route accepted yet. [Plan](NATIVE_MIGRATION_PLAN.md) · [Completion log](NATIVE_MIGRATION_COMPLETED.md) · [Canonical matrix](SCREEN_MIGRATION_MATRIX.json) · [Candidate evidence](PHASE12_ROUTE_REVIEW.json).

| Phase | Planned | Accepted | % | Status | Blocker / next action |
|---|---:|---:|---:|---|---|
| 12M.1 Baseline | 1 | 0 | 0% | Inventory merged; detailed review open | #316 merged; complete operation/consumer/test mapping before accepting unit |
| 12M.2 Native functionality | 69 | 0 | 0% | G01 login increment merged; idle increment proposed | Validate native idle deadline, focus/wheel activity; reconcile shared confirmations and retirement prerequisites |
| 12M.3 Native host | 1 | 0 | 0% | Candidate only | Move six linked shared C# sources and icon ownership, verify identity and lifecycle |
| 12M.4 Real package cutover | 1 | 0 | 0% | Not switched | Distribution still DesktopHost/WebView2; atomic native packaging and legacy retirement |
| 12M.5 Field readiness | 1 | 0 | 0% | Pending | Actual Windows visual, cross-route and clean-machine evidence |
| 12M.6 Cleanup | 1 | 0 | 0% | Pending | Retire remaining obsolete source and tests after proven replacement |
| 15 Full four packages (separate) | 4 | 0 | 0% | Owner approval required | No final build or publication authorized |

**Source migration accepted: 0 / 74 = 0%.** Including four package units: 0 / 78 = 0%; not a claim that previous engineering work is absent. **Source-level candidate coverage: 69 / 69 = 100%.** Candidate evidence paths present, but not equivalent to confirmed implementation/functional parity. Native functional evidence exists in prior runtime suites, exact count of fully evidenced routes not established; formally parity-verified 0/69, retired route units 0/69, route physical evidence outstanding 69/69 per review. All 69 legacy HTML remain, alongside 15 JS and 3 CSS. Existing route review marks all candidate, productionSwitchAllowed=false. No change to old matrix's not_migrated flags; no false acceptance.

| Indicator | Current verified state |
|---|---|
| Native host | WPF .NET 10 pilot; six linked C# sources and icon from old host |
| Native distribution | Not cut over; temporary native candidate audited then removed, actual DesktopHost published |
| Legacy dependency cleanup | 87 legacy UI source files, WebView2 dependency still present |
| Test replacement | Existing primary native runtime login scenario passed #317; extend existing native activity test for deterministic 300-second boundary. No new test file or job. 22 legacy JS scripts retained pending actual dependency retirement. |
| Core | [50120456727](https://github.com/bingattban/Qwen-Altmam_screens_test/actions/runs/50120456727) passed #317 exact head; [50120049972](https://github.com/bingattban/Qwen-Altmam_screens_test/actions/runs/50120049972) passed prior main; [50131493794](https://github.com/bingattban/Qwen-Altmam_screens_test/actions/runs/50131493794) current main started |
| Release | [50120456634](https://github.com/bingattban/Qwen-Altmam_screens_test/actions/runs/50120456634) passed #317 exact head, development x86 Portable and SHA-256; [50120050013](https://github.com/bingattban/Qwen-Altmam_screens_test/actions/runs/50120050013) passed prior main; [50131493886](https://github.com/bingattban/Qwen-Altmam_screens_test/actions/runs/50131493886) current main started |
| Physical acceptance | Clean-machine manual job skipped; no field-ready claim |
| Current branch | phase12m2-g01-native-idle-parity; G01 idle implementation PR / exact-head run evidence pending |

Next: validate native idle-presentation increment; reconcile G01 feature-owned shared confirmation and remaining operation/consumer mappings before route acceptance. No duplicate workflows or final packages. Preserve canonical server authority and legacy host until cutover prerequisites are satisfied.
