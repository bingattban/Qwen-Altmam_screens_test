# Native migration progress — 2026-12-17

Verified main: `f24685563de7c926dcaa26d8d8f31af69b23b6b5` ([PR #315](https://github.com/bingattban/Qwen-Altmam_screens_test/pull/315)); baseline same. This is branch-only 12M.1 inventory work awaiting exact-head CI/merge and detailed reconciliation. [Plan](NATIVE_MIGRATION_PLAN.md) · [Completion log](NATIVE_MIGRATION_COMPLETED.md) · [Canonical matrix](SCREEN_MIGRATION_MATRIX.json) · [Candidate evidence](PHASE12_ROUTE_REVIEW.json).

| Phase | Planned | Accepted | % | Status | Blocker / next action |
|---|---:|---:|---:|---|---|
| 12M.1 Baseline | 1 | 0 | 0% | In progress | Complete operation/consumer/test mapping and accept merged inventory |
| 12M.2 Native functionality | 69 | 0 | 0% | 69 source candidates | Reuse prior evidence; resolve demonstrated gaps and retirement prerequisites per dependency groups |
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
| Test replacement | Preliminary 22 JS script inventory in completion log, zero retired in this increment; no added tests |
| Core | [49856392297](https://github.com/bingattban/Qwen-Altmam_screens_test/actions/runs/49856392297) successful on exact main SHA |
| Release | [49856392137](https://github.com/bingattban/Qwen-Altmam_screens_test/actions/runs/49856392137) successful on exact main SHA; x86/x64 WPF jobs successful; actual development x86 Portable and independent hash successful |
| Physical acceptance | Clean-machine manual job skipped; no field-ready claim |
| Current PR | 12M.1 review branch phase12m1-native-migration-baseline; exact PR/head/runs to be recorded once available |

Next: finish the baseline operation/legacy-consumer and test replacement reconciliation, starting with G01 shared auth/navigation, retaining prior verified evidence. Do not start new tests solely for the documentation or for previously established operations. No change to actual packaging until prerequisites and owner gates are respected.
