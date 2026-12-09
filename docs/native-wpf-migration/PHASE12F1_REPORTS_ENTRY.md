# Phase 12F.1 — native reports entry (025–026)

Base: 3f5ce031c786c5bef81ad6181955da78c57024b8; PR #282 merged after exact-head Core 48332924035 and Release 48332923939 success, 22 native legs, nine deterministic shards, development Portable x86 artifact 16305070652 and independent development SHA-256 audit. Full four-package customer release and physical UAT are not claimed.

The Reports landing now offers direct entry to the existing group selection view. Reuses the canonical Administration refresh and command guards; requires a current manager, exact navigation generation and same session after refresh. Empty/unavailable roster stays in Administration; no implicit person selection, report query or Excel publication. Individual/monthly and general export routes are unchanged. Added unit coverage for general/ordinary administrators, supervisor, disconnected backend and logout; existing real WPF probe verifies the bound direct entry and denies it outside Reports. Windows CI pending; no schema, workflow matrix, deadlines or package policy changes. Functional/physical route parity remains open.

## Exact-head acceptance

PR #284 merged at `ba18c1dc4ee819d551b49420f7c460578798db39` after Core 48353094500 and Release 48353094480 passed on `46001d0ca7023ac964675b788116366d9c6320c0`; all 22 native legs, nine deterministic shards, development Portable x86 artifact 16313000338 and independent SHA-256 audit. Physical UAT remains pending.
