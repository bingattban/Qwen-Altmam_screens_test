# CI performance P6 — development baseline and acceptance evidence

Date: 2026-12-01. Reviewed main merge of #218: `f9859adebf3dc07f20d4f816caecdfbc7a19e43e`. This evidence is restricted to successful development x86 Portable PR runs; it is not a full release, signed four-package qualification, clean-machine acceptance, or operational WPF cutover authorization.

## Source and methodology

GitHub Actions jobs API for each linked run (all non-skipped jobs with start/end timestamps succeeded). Elapsed span = last completed job minus first started job, in seconds. Initial queue delay before the first job is excluded; later scheduling delays are included. Sum of job durations is unweighted runner-seconds across jobs, not elapsed time, billed Windows minutes, or CPU time. The comparison is observational, not a controlled benchmark; only one pre-P1 baseline is used. Do not infer a causal speed gain from P4/P5 alone.

| Stage | Release run | Core run | Release span (s) | Core span (s) | Release jobs | Sum of Release job seconds |
|---|---|---|---:|---:|---:|---:|
| S3 | [46691243954](https://github.com/bingattban/Qwen-Altmam_screens_test/actions/runs/46691243954) | [46691243621](https://github.com/bingattban/Qwen-Altmam_screens_test/actions/runs/46691243621) | 1508 | 477 | 18 | 5768 |
| P1 | [46699016396](https://github.com/bingattban/Qwen-Altmam_screens_test/actions/runs/46699016396) | [46699016382](https://github.com/bingattban/Qwen-Altmam_screens_test/actions/runs/46699016382) | 1344 | 597 | 18 | 5603 |
| P2 | [46705114538](https://github.com/bingattban/Qwen-Altmam_screens_test/actions/runs/46705114538) | [46705113869](https://github.com/bingattban/Qwen-Altmam_screens_test/actions/runs/46705113869) | 847 | 428 | 19 | 5371 |
| P3 | [46708464645](https://github.com/bingattban/Qwen-Altmam_screens_test/actions/runs/46708464645) | [46708464545](https://github.com/bingattban/Qwen-Altmam_screens_test/actions/runs/46708464545) | 1153 | 448 | 19 | 5693 |
| P4 | [46714703783](https://github.com/bingattban/Qwen-Altmam_screens_test/actions/runs/46714703783) | [46714703776](https://github.com/bingattban/Qwen-Altmam_screens_test/actions/runs/46714703776) | 1163 | 621 | 19 | 5318 |
| P5 | [46719786764](https://github.com/bingattban/Qwen-Altmam_screens_test/actions/runs/46719786764) | [46719786717](https://github.com/bingattban/Qwen-Altmam_screens_test/actions/runs/46719786717) | 815 | 592 | 19 | 4987 |

| Stage | Bulk job (s) | Movement job (s) | Primary (s) | Return (s) | Slowest xUnit shard job (s) | Shard verifier completion offset (s) | Package start offset (s) | Package duration (s) |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| S3 | 1243 | combined in bulk | 711 | 354 | 505 | 620 | 1300 | 122 |
| P1 | 1147 | combined in bulk | 515 | 354 | 503 | 666 | 1157 | 116 |
| P2 | 560 | 502 | 517 | 357 | 430 | 549 | 633 | 119 |
| P3 | 674 | 932 | 641 | 285 | 494 | 625 | 987 | 82 |
| P4 | 528 | 502 | 626 | 317 | 469 | 655 | 942 | 122 |
| P5 | 365 | 487 | 519 | 362 | 482 | 631 | 634 | 90 |

## Results and adoption

- Latest P5 Release: 815s (13:35), 693s lower than S3 (45.95% lower). Across P2–P5, median 1000s (16:40), range 815–1163s (13:35–19:23), 33.69% lower median than the single S3 baseline. Two of four runs are within the earlier 12–16 minute target. The target remains aspirational, not a hard acceptance threshold.
- Latest sum of Release job seconds: 4987 versus 5768 in S3 (13.54% lower, not billing). Latest Core 592s versus 477s (24.11% higher); no Core speedup established.
- P3 targeted restore/build comparison for eight ordinary shards: 359s to 189s (47.35% lower aggregate runner time). P4 all 16 cache-enabled Release jobs hit existing ~85 MiB NuGet package cache. P4/P5 were diagnostic/safety changes, not direct speed changes.
- P4 primary job began at +313s, ended +939s; P3 movements ended +984s. P5 native primary ended +626s and verifier ended +631s, making the verified shard path the last observed pre-package prerequisite among those two. No one deterministic shard has been established as a persistent bottleneck. Runner assignment delay and runtime variability are observed; their underlying causes are not proven.
- P2 preserves all former mandatory assertion code and markers in independently gated legs. The original connected scenario is available as `--bulk-all` for extra integration diagnostics, but ordinary runs do not exercise the full report-to-movement chain in one process. Do not claim identical end-to-end state continuity.
- Latest independent [TRX verifier job](https://github.com/bingattban/Qwen-Altmam_screens_test/actions/runs/46719786764/job/142908886569): 1,261 distinct passing main-suite cases (7, 6, 5, 17, 30, 936, 17, 123, 120 across the established nine shards), 18 independent integration cases, 1,174 independent unit cases. Total 2,453 passing case executions across those three projects, excluding WPF/WebView/packaged acceptance. R01 attestation reports 22 native cases / 104 actions; not full R01 closure. The original 1,162 main-suite baseline remains a minimum, not the latest count.

## Ongoing comparison protocol

For future comparable successful development runs, keep the same measurement definition and report Release and Core separately. Record both job start offsets and durations, exact tested head, build mode and success status. Compare median of the latest five comparable successful runs against this P2–P5 reference and inspect failed runs separately. As a review heuristic (not a test gate), investigate repeated spans above 20 minutes or a rising median, or any actual timeout/coverage failure. Identify the last finishing mandatory prerequisite before package start before changing sharding. Preserve original TRX evidence and use the existing verified timing summary for class-level diagnosis. Never bypass tests, weaken SQLCipher, reuse compiled binaries across runs, reduce test coverage, or automatically increase timeouts to improve metrics.

P6 closes the measurement/documentation portion of the CI improvement plan once its own exact-head Core and Release pass. No workflow or application-code changes in this phase. Further performance tuning may be justified by new evidence; next substantive development returns to the outstanding security review (S4, publication interruption/recovery and ownership review), then runtime stability, functional/visual parity, full four-package signed acceptance and final native cutover. This baseline does not change the project-wide release decision.
