# Native migration progress — 2026-12-17

Verified main: `0e83ed5d4cb3a536d19f0ac886cbb1525832017a` ([PR #316](https://github.com/bingattban/Qwen-Altmam_screens_test/pull/316)); baseline documentation merged after both exact-head workflows passed. Detailed operation/consumer reconciliation remains open. This branch proposes the first G01 login and founder UI parity increment; not yet accepted. [Plan](NATIVE_MIGRATION_PLAN.md) · [Completion log](NATIVE_MIGRATION_COMPLETED.md) · [Canonical matrix](SCREEN_MIGRATION_MATRIX.json) · [Candidate evidence](PHASE12_ROUTE_REVIEW.json).

| Phase | Planned | Accepted | % | Status | Blocker / next action |
|---|---:|---:|---:|---|---|
| 12M.1 Baseline | 1 | 0 | 0% | Inventory merged; detailed review open | #316 merged; complete operation/consumer/test mapping before accepting unit |
| 12M.2 Native functionality | 69 | 0 | 0% | G01 first implementation increment proposed | Restore original password reveal and founder feedback; verify existing native runtime probe, then reconcile remaining session timing and shared confirmations |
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
| Test replacement | Existing primary native runtime login scenario extended only for restored controls; no new test file or job. 22 legacy JS scripts retained pending actual dependency retirement. |
| Core | [50110979392](https://github.com/bingattban/Qwen-Altmam_screens_test/actions/runs/50110979392) passed on #316 exact head; [50120049972](https://github.com/bingattban/Qwen-Altmam_screens_test/actions/runs/50120049972) post-merge main started, result not yet asserted |
| Release | [50110979417](https://github.com/bingattban/Qwen-Altmam_screens_test/actions/runs/50110979417) passed on #316 exact head, development x86 Portable and SHA-256 audit; [50120050013](https://github.com/bingattban/Qwen-Altmam_screens_test/actions/runs/50120050013) post-merge main started, result not yet asserted |
| Physical acceptance | Clean-machine manual job skipped; no field-ready claim |
| Current branch | phase12m2-g01-login-ui-parity; G01 implementation PR / exact-head run evidence pending |

Next: validate the G01 login/first-run increment on the existing Windows workflows; finish G01 session timing/input and feature-owned confirmation reconciliation. Continue baseline operation/legacy-consumer mapping in parallel without duplicate CI runs. Do not merge before exact-head checks and applicable main gates pass; do not retire active legacy assets or change production packaging before prerequisites and owner gates.
