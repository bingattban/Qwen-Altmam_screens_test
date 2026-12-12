# Native WPF/MVVM migration — Phase 1: real native authentication

**Experimental. NOT PRODUCTION READY.**

This independent pilot lives only in Qwen-Altmam_screens_test.
The original AlTamam.DesktopHost executable, full WebUI, 69-route manifest,
Domain, Application, SQLCipher infrastructure, and x86/x64 Portable/Installer
workflow are intentionally preserved unchanged.

## Phase 1 — implemented and pending Windows acceptance

- A real Arabic RTL WPF/XAML login/first-run form using the same colors and
  interface hierarchy as the shipped WebUI: navy #0F2942, teal #0D9488,
  #F1F5F9 background, white card, red validation and Arabic labels.
  This is a native interpretation of the existing UI, not a claim of
  pixel-identical rendering across WPF and Chromium.
- Native login uses actual BridgeSharedServices, encrypted SQLCipher
  %LOCALAPPDATA%\AlTamam\altamam.db, Windows DPAPI key and Argon2id.
  No default password, fake administrative user, role spoofing or second DB.
- A single founding GeneralAdmin is created only on an unprovisioned DB
  with explicit matching confirmation and canonical password policy.
  Existing users use the existing role/roster/lockout rules.
- A real server-issued nonce and user/role identity are revalidated before
  any native shell content is displayed. Login failures remain on the form.
- The WPF host shares the original OS single-instance mutex to prevent
  concurrent SQLCipher access while the WebView2 host is open.
  Interrupted encrypted restore reconciliation precedes DB connection.
- Five-minute idle expiry remains server-enforced: read-only polling
  does not extend sessions; genuine WPF keyboard/mouse activity calls
  the guarded idle extension. Logout revokes the durable nonce.
- PasswordBox credentials are never bound into ViewModels or written to disk.
- Test-first XUnit and structural negative guards cover first-run policy,
  invalid credentials, navigation denial, logout, expiry and unchanged CI.

## Explicit limitations
- Six shell sections (dashboard, daily/monthly attendance, administration,
  reports and settings) remain disabled XAML previews. No personnel data or
  business mutations are connected in these sections yet.
- The 69-route migration matrix stays not_migrated: native login alone is
  not a claim of full native route parity.
- The pilot compiles as part of the solution, but four customer packages
  still publish the original complete AlTamam.DesktopHost executable.
- Running the new pilot uses the existing SQLCipher DB for **normal audited
  login and session writes**, not a cloned test database. The original app
  must be closed. Back up the original data before manual pilot acceptance.

## Next gates
1. Windows Core and full Windows Release both succeed on one exact SHA,
   real x86/x64 Portable and Installer acceptance and SHA-256 audit.
2. Real native login UI/manual DPI 100/125/150% visual check and server
   account cases: founder, role tiers, lockouts, expiry, logged-out state.
3. Convert the first real dashboard data route (read-only) with SQLCipher
   service parity, snapshots and server role validation.
4. Continue test-first conversion through all 69 routes; do not remove
   operational HTML/WebView2 until end-to-end parity has been established.


## Phase 2 — real native Dashboard (read-only slice)

The **primary** Dashboard in the experimental WPF shell now uses native XAML
instead of the disabled pilot GroupBox. The source of truth is unchanged:

- **GetDashboardSummary** semantics from DailyMonthlyReadService.DashboardSummaryAsync.
  Totals come from SQLCipher grouped attendance/assignments, never from rows.
  Saved absent attendance counts as prepared; same-day internal transfers are
  not incorrectly included as unprepared and do not leave the total force.
- **QueryDailyRoster** semantics from DailyMonthlyReadService.DailyRosterAsync.
  Filter by current local business date, assigned site, configured status,
  name/number (Arabic normalizer), and server-side pages of 100.
- **QuerySites** semantics from BridgeSharedServices.ListSitesAsync with only
  active site filters. No fabricated sites or locally cached personnel.
- Exactly the existing functional UI's primary counters: total strength,
  present (when configured), other saved statuses, automatically prepared,
  and same-day transfers when present. **No unprepared count** as a primary
  Dashboard card. Status cards are read-only roster filters.
- Roster columns show number, number (A), name, site, saved status and
  all visible administrator-defined custom columns from canonical metadata.
- Arabic right-to-left, original navy #0F2942 / teal #0D9488, white cards,
  gray surfaces, errors, pagination, responsive wrapping and selected filters.

Every fetch checks **the real server-side SQLCipher session nonce, role and
identity before AND after the canonical database reads**. The ViewModel also
rejects stale async responses after logout, account replacement and filter
changes, with immediate clearing of old personnel on error or revoked login.
The normal five-minute idle expiration is NOT prolonged by reading/polling.

### Phase 2 safety and remaining gaps

This is a first functional native screen **slice**, not the full migration
of the dashboard route:
- No automatic-preparation overlay, manual attendance mutation, 08:00 timer,
  backup or month conversion has been moved to native WPF yet.
- Historical/administration/monthly screens are still disabled placeholders.
- The route matrix remains 69 **not_migrated** because complete
  functional/e2e screen parity has not been demonstrated.
- The customer x86/x64 Portable/Installer builds still package the current
  production DesktopHost/WebView2 and must **not** be repointed to the pilot.
- Real Windows visual approval at 100/125/150% DPI and clean-machine
  acceptance remain separate final gates. The pilot uses the live encrypted
  local database and enforces the same production single-instance mutex.

**Test-first:** NativeDashboardPhase2Tests (7 cases) cover the original
counter labels/order, live-readonly rows, active filters, 100-row pagination,
session replacement, stale post-logout results, malformed response rejection,
and failure-closed search. Both Windows Core and Windows Release enforce the
negative-path native dashboard contract and compile the WPF solution before
the actual test matrix and four production package acceptance jobs.

Next: add native attendance policy/countdown and the distinct automatic
prepared register with identical permissions and cancellation behavior;
then perform authenticated/unauthenticated desktop UI parity tests before
claiming Dashboard route migration.


## Phase 3 — Dashboard auto-attendance clock and native register (read-only)

The main Dashboard now displays a native WPF countdown based on the real
AutoAttendancePolicyService.GetAsync persisted dueTimeLocal setting in SQLCipher.
It supports administrator-configured HH:mm (rather than hardcoding 08:00).
If the canonical clock is invalid or unavailable, a fake time is NOT shown.

A once-per-second WPF DispatcherTimer updates DISPLAY ONLY. Exactly as in the
old WebUI, the UI may re-read committed Dashboard counters for ten minutes
after due time at most once per 30 seconds. It does NOT trigger a scheduler,
commit or replay attendance and does NOT extend the 5-minute idle deadline.

The separate المحضّرون تلقائياً counter now opens a genuine native WPF
modal rather than silently applying a primary-roster filter. This modal
uses the original DailyMonthlyReadService.DailyRosterAsync with the
__AUTO_PREPARED__ filter, exact business date, current site, a 100-row
page and normalized name/service-number search. It shows the original
saved business date, source, UTC commit receipt, status and every visible
custom column. Neither a fake row nor a saved-status change is generated.

Both policy and register reads revalidate the actual server-issued
SQLCipher nonce and role before and after each canonical query. Closing
the modal, logout, route change, date change and account replacement
invalidate any in-flight reads and erase the personnel display.

### Important limitations

- The experimental NativeDesktop pilot does NOT start the durable scheduler.
  The authoritative EightPmSchedulerService still runs in the original
  DesktopHost, which cannot coexist with the pilot because of the shared
  database single-instance mutex. The native countdown is informational;
  it is NOT evidence that a scheduled job will run while the pilot is open.
- The new modal is READ-ONLY. The original HTML workflow supports selection
  of up to 100 people, separate status choice, server preview, human review,
  idempotent audited commit and recovery after a lost response. Those edits
  have NOT been migrated. The native pilot intentionally does not pretend
  those actions work or expose mutation buttons.
- The daily, monthly, administration and remaining screens are still not
  functionally migrated. The 69-route migration matrix remains not_migrated.
  Customer x86/x64 Portable/Installer packages continue publishing the
  original complete DesktopHost/WebView2 application.
- Real native visual and accessibility review at 100%, 125%, 150% DPI and
  clean-machine Windows acceptance remain mandatory before any release switch.

Phase 3 tests-first cover policy clock fidelity, zero scheduler writes,
separate register, paging, search, cancelled/late reads, logout,
session replacement, invalid clock, and input validation. Core and Release
must run the new negative-path contract alongside native xUnit, canonical
SQLCipher tests, actual Windows WPF/WebView2 E2E and all four package
acceptance jobs with independent SHA256 audit.

Next: reuse the original durable scheduler safely from the native host
without a duplicate writer; then migrate full preview/review/confirm
workflows and verify full 69-route parity before changing customer builds.


## Phase 4 — reuse the exact durable scheduler and native approval workflow

The experimental NativeDesktop WPF pilot now compiles **the very same**
DesktopHost/Scheduling/EightPmSchedulerService.cs source file through an
MSBuild Compile Link. It is not a copied, simplified or redesigned scheduler.
The native host starts that original scheduler **once** after database key
recovery, migrations, live-session cleanup and successful native UI startup.
Its existing 30-second/one-minute checks, administrator-configured local
due time, SQLCipher ledger and bounded missed-day catch-up all remain
authoritative. The original PreviewTokenRetentionService is likewise reused.
The same exclusive application mutex prevents DesktopHost and native WPF
from running their SQLCipher schedulers concurrently.

NativeAutomaticSchedulerGate is an independently xUnit-tested lifecycle
boundary. Window shutdown MUST first revoke the interactive session, then
await scheduler termination and its pending SQLCipher transaction, then close
the encrypted DB and finally release the original OS mutex. If startup
fails, there is no fake successful scheduler or fallback in-memory database.

The native automatic-register modal now supports **selecting individual
people and selecting up to 100 on the visible page**, retaining selections
across pages, and a separate native WPF review dialog. A canonical
GetActiveAttendanceStatuses read supplies actual active status IDs.
The bounded native start/end date editor now enables active leave and permission
statuses. The authoritative attendance policy still rejects missing, reversed,
future-started, or overlong date ranges before any SQLCipher preview. The
original shipped user interface continues to work unchanged.

For normal same-day revisions the native review backend calls **the existing**
AttendanceCommitService.PreviewAsync with the real SQLCipher user/role/nonce,
exact local business date, site, up to 100 immutable PersonIds and mode
revise. It validates the preview token, every returned PersonId, previous
status, name, service number and site against the selection. Operators see
all old statuses in the **separate** review window and explicitly press
Confirm before any attendance record is changed.

Only that Confirm command invokes AttendanceCommitService.CommitAsync with
revise=true, the original one-time token and an immutable user-intent
operationId. Existing canonical services enforce the 20:00 (configurable)
daily lock, transfer restrictions, optimistic revision checks, active
statuses, approval-token ownership/expiry, transactional receipts and
immutable SQLCipher audit records. A lost response does NOT automatically
repeat the action or mint another ID: a second explicit confirmation reuses
the same token and operationId, enabling safe receipt replay or an
authoritative rejection. Logout, changes to the selected people, account
replacement, modal cancellation and changed date revoke uncommitted
previews without unapproved writes. The original WebView2 implementation
remains the shipped customer UI and is untouched.

### Still required before native production replacement

- Complete native daily-attendance grid and manual keyboard/focus acceptance
  for the bounded leave/permission editor and review dialogs
- 100%, 125% and 150% DPI visual and keyboard audit on real Windows
- Full functional migration of all 69 routes; the manifest remains
  not_migrated until proven parity
- Native WPF implementation of all other original host responsibilities,
  including automated backup, monthly Excel, restore and settings
- Independent clean-machine x86/x64 Portable/Installer acceptance before
  any decision to redirect customer packaging from DesktopHost to native WPF

Tests-first: NativeAutomaticSchedulerPhase4Tests exercise exactly-once
start, awaited cancellation/drain, disposal without start, blocked restart
and startup failure. NativeAttendanceReviewPhase4Tests exercise no
unauthorized read, nonmutating selection, canonical preview, mismatched
person rejection, human-approved commit, immutable-ID retry after lost
reply, session swap, cancellation, 100-person bound and stale late preview.
Both Windows Core and Release execute an additional negative-path Phase 4
source/XAML contract before compiling and running all existing tests,
real Windows WebView2 E2E, four original customer package acceptances and
independent SHA-256 checks.
\n## Phase 5 — reconciliation of overlapping PR #12 and PR #13\n\nPR #13 was merged first after both Windows Core and Windows Release passed on\nits exact source SHA, including all four original DesktopHost packages and\nindependent SHA-256 audit. PR #12 independently passed the same gates but\nproposed overlapping native date-picker implementation and duplicate preview\ncontracts. The safe reconciliation keeps the tested PR #13 UI and backend as\nthe **single** implementation, without duplicating the date policy or any\nSQLCipher writer. The additional PR #12 guarantees are retained as targeted\nregression tests, an explicit Phase 5 fail-closed source/XAML contract in\n**both** Windows workflows, updated native register guidance, and this\ndocumentation. PR #13's protection against reopening an unresolved approved\noperation remains in force. The original Windows customer packages are still\nWebView2/DesktopHost until native production parity and real-machine UAT.\n\n## Phase 6 — daily attendance, slice 1: native roster read and filters\n\nThe previous disabled daily-attendance placeholder is replaced with a real\nWPF RTL read-only roster connected to the already-verified SQLCipher\nNativeSqlCipherDashboardReader. Its canonical DailyMonthlyReadService\nDailyRosterAsync and DashboardSummaryAsync handle pagination, site and\nattendance-status filters, unprepared/automatic/transfer status filters,\nsearch by name or service number and configured custom columns. The native\nrank column shows **only** a real visible custom field captioned الرتبة/رتبة;\nif the authoritative schema has no such field the cell remains blank rather\nthan inventing personnel ranks. Remaining custom fields are appended once.\n\nSecurity: 100 rows/page, read-only DataGrid; original native nonce and role\nverified before and after SQLCipher reads; changed session and logout wipe\npersonnel immediately; stale/in-flight async results cannot repaint; invalid\nfilters and malformed response echoes fail closed. Daily navigation triggers\na real read, not a scheduler run or hidden write. Six test-first xUnit cases\nand the additional negative-path Phase 6 contract run in both Windows CI\nworkflows. No new SQL, tables, migrations, alternative scheduler or token.\n\n**Still pending for this route:** native explicit initial attendance or\nrevisions for selected people via audited preview/confirm, allowed-status and\nclosed-day controls, operator receipts and full original-route parity. The\ncustomer x86/x64 Portable/Installer remain original DesktopHost/WebView2.\n\n**The 69-route migration matrix remains NOT MIGRATED** until whole route\nbehavior and clean-machine acceptance are independently verified.\n

## Phase 7 — native monthly attendance, read-only archive pilot

The previously disabled monthly preview is replaced with a genuine RTL WPF
month-by-month **read-only** grid. This view reuses the existing SQLCipher
`DailyMonthlyReadService.ArchivePeriodsAsync` and `MonthlyGridAsync` services,
with server-authorized session checks before and after each read. The canonical
history provides date-indexed attendance symbols, labels, saved identity/site
snapshots and movement/separation/return notes; missing dates remain empty.
The grid allows archived periods only (plus the current month), historical
name/service number search, site filtering and 100-person pages. Native
columns display الرقم، الرقم (ع)، الرتبة، الاسم، الموقع followed by the
numbered days and extra configured custom columns. Visible rank and custom
fields reflect **current custom-field values** because the authoritative
projection currently does not store dated custom-field snapshots; they must
not be confused with archived names and attendance.

Three safety boundaries remain unchanged: the native SQLCipher session and
role policy, immutable PersonId for historical identity, and the original
audited attendance writer. No new SQL or schema, no synthetic statuses,
no monthly data mutations, no export route or claiming 69-route parity.
Six test-first xUnit tests plus a negative-path Phase 7 contract run in
both Windows Core and Release before packaging. Physical desktop keyboard,
DPI 100/125/150%, installer and archive acceptance are still required
before the pilot can be considered production-ready.

**Still to implement in the monthly route:** approved monthly cell details
interaction, archive-close/reopen and Excel export where permitted by
the original functional routes. All four existing release packages remain
DesktopHost/WebView2 until verified native parity.

 
## Phase 7 — slice 2: canonical monthly day details (read-only)

Native WPF monthly day columns now use accessible click/keyboard buttons
to open the **original** `DailyMonthlyReadService.MonthlyCellDetailsAsync`
through `NativeSqlCipherDashboardReader`. A fresh verified live SQLCipher
principal is required both before and after every historical detail request.
The original service enforces historical site perspective. Each response
must echo the immutable PersonId and exact day selected in the current
native month/page. Forged rows, old page references, future/out-of-range
days, session swaps, filter changes, late responses and logout all fail
closed without displaying another person's data.

The read-only RTL dialog displays dated identity/name/service number/site,
committed attendance status, original attendance source, movement or
separation/return, and up to 100 actual historical revisions. If no
attendance record exists it explicitly says no attendance was recorded:
**no missing status is inferred**. Close/navigation/refresh invalidates
pending detail reads; the overlay never mutates attendance or site data.

Four test-first xUnit cases cover canonical snapshots, forgery/stale
day rejection, nonce/logout cancellation and invalid response echo.
The existing Phase 7 static negative-path contract now also protects
this detailed read in BOTH Windows Core and Release.

This is not equivalent to full monthly Excel/export, close/reopen or
all 69 original routes. Customer packages are still DesktopHost/WebView2
until native functional parity, physical keyboard/DPI (100/125/150%)
and clean-machine x86/x64 portable/installer approval.

 
## Phase 7 — slice 3: monthly Excel export with explicit operator review

The native monthly WPF page offers **معاينة تصدير Excel** only for a
live SQLCipher-authorized session, currently applied search term,
the selected archived/current month and valid site. Opening the modal
does not create any files. The authoritative
`MonthlyExcelExportService.PreviewAsync` returns the actual matching
historical person count, chosen site, filename and number of days;
the user separately presses **تأكيد تصدير Excel** to export.

The SAME original `MonthlyExcelExportService.ExportAsync` handles
file creation, local preconfigured `OutputDirectorySettings` validation,
non-overwriting file names, authenticated site captions, Arabic RTL XLSX,
500-row export-only SQLCipher pagination and atomic .part completion.
If all sites are selected, canonical export creates a consolidated
workbook plus separate relevant site files, and reports the resulting
count and primary path. The native UI does **not** accept a filesystem
path or create a second XLSX implementation.

A monthly search draft must be applied before a preview can open.
A frozen period/site/search and live nonce are rechecked before
confirmation and after export. Logout, navigation, page refresh, or
modified filters revoke the in-flight intent, suppressing stale
results. A failed or ambiguous export cannot be retried from an old
preview; inspect the configured reports directory before manually
starting a new preview. Preview is a point-in-time count, not a promise
that SQLCipher rows will remain unchanged while a long export runs.

Five test-first xUnit cases cover zero pre-confirm writes, site and
search propagation, multi-file all-sites behavior, logout/nonce changes
during awaited operations, and malformed preview/receipt rejection.
The same Phase 7 negative-path contract runs in BOTH Windows CI gates.

**Production caveat:** Existing x86/x64 Portable/Installer still package
the original DesktopHost/WebView2 application. Native WPF export relies
on the currently configured local reports directory; a complete native
output-directory settings UI, remaining 69-route parity and real
Windows keyboard/DPI acceptance must precede switching production.

 
## Phase 8 — slice 1: Native WPF administration personnel register (read-only)

The Administration placeholder is replaced by a real RTL WPF **سجل الأفراد**
bound to the ORIGINAL SQLCipher `PersonRosterService.QueryPersonsAsync`
and `GetPersonSummaryAsync`. The list supports current organization status
(active, externally transferred, separated, archived or all), current site,
name/service number search, bounded 100-person pages, stable PersonId,
rank/custom columns, site and status. When a manager selects a person, a
separate read-only dialog presents their current name and service number
plus up to 50 saved historical identity revisions. Archived users are
only included when an explicit organization-state filter requests them.

Only the original role policy's General/Ordinary Administration roles can
navigate to the native management page or read its canonical data.
`NativeSqlCipherDashboardReader` checks the SQLCipher nonce and role
BEFORE and AFTER every read. The view model rejects stale PersonId
references, mismatched page filters, altered row revisions, canceled
reads, invalid role changes, forged service echoes and duplicate ids.
Logout immediately scrubs rows and profile data. No independent SQL,
fake roster, direct import, create, edit, restore, separation or
transfer execution exists in this first native slice.

Six test-first xUnit cases cover unauthenticated/supervisor denial,
real rank/service-number/site projection, search/site/status/page
behavior, forged/stale PersonId and nonce changes, immutable historical
profile review and async logout/malformed data. A dedicated Phase 8
static negative-path guard runs in BOTH Windows Core and Release
before C# compilation and all four customer package jobs.

**Not yet converted:** personnel create/update/delete and their audited
preview/confirm flows, internal/external moves, dismissal/return, site
and status CRUD, roster Excel import/export, users, reports, backups
and settings, as well as full 69-route parity and real Windows clean
machine keyboard/DPI approval. Customer binaries remain the original
DesktopHost/WebView2 until parity is verified.

 
## Phase 8 — slice 2: native personnel create and identity correction

The WPF administration people list now has two authorized actions:
**إضافة فرد** (new permanent PersonId) and **تعديل اسم أو رقم الفرد المحدد**.
Both use a separate RTL preview/confirmation dialog. No WPF SQLite
writer, direct SQL, replacement identity store or destructive edit
path was introduced. Only the existing canonical audited services
`ArchivedReturnService.PreviewAsync`,
`PersonRosterService.PreviewPersonIdentityUpdateAsync`,
`CreatePersonAsync` and `UpdatePersonIdentityAsync` are used.
General/Ordinary Administration role and the exact live SQLCipher
actor/nonce must pass before AND after every service operation.

**Create:** The original archived-identity preview checks active-number
uniqueness and all name/number collisions with transferred, separated
and force-archived people; an existing active site is required.
A missing/unspecified site is a distinct explicit choice.
If even one archived identity candidate exists, native confirmation
is blocked; the existing legacy identity-resolution/return route must
be used, without pretending a new PersonId represents the same human.
The canonical create transaction re-checks collisions and assigns a
fresh PersonId with audit and immutable initial identity snapshot.

**Edit:** The UI binds exactly the current canonical page row's
PersonId/RowVersion, not the visible name as a key. The original
preview checks identity number collisions and returns the old/new
snapshots, a token and the effective local date. The separate human
confirmation includes the reason, frozen row revision, date, and
one immutable operationId. SQLCipher's original atomic edit preserves
the previous identity-history interval, the original attendance and
audited change reason. Stale revisions or changed page/role/nonce
invalidate the approval.

No save happens just by typing or previewing. Any input change
revokes a previous preview. The UI sends the write only once and
does NOT retry after an ambiguous error, logout or cancellation,
because the canonical transaction may already have committed.
The operator should inspect the roster and audit log before trying
again; a different authenticated session is required to clear the
ambiguous-write lock. Closing a successful receipt refreshes the
canonical directory.

Six test-first xUnit cases cover no-session/supervisor denial, no-write
previews, archived collision fail-closed, stable PersonId/revision/
reason confirmation, cancellation/nonces and no automatic retries.
A separate static negative-path contract is executed in BOTH Core and
Release before compiling, and the original test-first four-package
x86/x64 Portable/Installer gate remains unchanged.

**Limitations:** This slice intentionally does not migrate choosing
same/different archived identity, dismissed-number reuse, restoring
persons, external/internal transfers, separation, status/site CRUD,
Excel personnel import, full reports or native configuration.
The production packages continue to use DesktopHost/WebView2 until
all 69 routes, keyboard/DPI testing and clean-machine acceptance
are completed.

 
## Phase 8 — slice 3: native internal/external personnel transfer (one person)

A manager can choose **نقل داخلي** or **نقل خارجي** for one CURRENT
person from the native WPF personnel directory. The source site's
canonical **SiteId must first be explicitly selected in the directory
filter**, and the chosen row's current visible site name must agree
with that site's canonical catalogue entry. Transfers are not offered
from "all sites", from an archived/separated person, or from a
supervisor session. The list remains read-only; movement happens only
from a separate RTL preview/confirm overlay.

The typed WPF adapter delegates BOTH phases strictly to the original
`PersonnelMovementService.PreviewAsync` and `CommitAsync`, using
`BridgeSharedServices.ResolveSessionAsync` and exact actor/role/nonce
checks before and after each call. Source site, active PersonId,
original number, name, RowVersion and source assignment are verified
against the canonical server preview. Internal destinations must be
a distinct active site (enforced by the original service); external
transfers require an explicit 2–150 character target organization.
The original SQLCipher transaction rejects changes to an old day,
a duplicate movement that day, stale assignments and changed
revisions, and atomically records the movement history, new/closed
assignment, audit evidence and one-use preview token. External moves
also use the existing account suspension policy.

Merely opening the form or previewing NEVER mutates data. Editing
the destination revokes preview approval. The operator must separately
confirm, which sends a single immutable operationId. A lost or
ambiguous commit reply must NOT trigger an automatic retry; inspect
the movement archive and operations journal first. Leaving the
page, changing source filter, logout, stale person row or changed
session cancels pending approval and suppresses delayed responses.
Successful approval is followed by a fresh original roster query.

Six test-first xUnit cases cover permissions, mandatory source site,
no-write internal preview, named external transfer, changed input
revocation, forged/stale person snapshot, nonce and logout, and
no double-send after an ambiguous result. A Phase 8 fail-closed
security contract executes in parallel Windows Core AND Release,
prior to x86/x64 Portable+Installer packaging, real Windows package
acceptance and independent SHA-256 audit.

**Limitations and deliberate exclusions:** this initial native slice
moves **one person at a time**. The canonical movement service
supports 1–100 people per operation, but the native multi-select UX
and bulk preview are not yet implemented or tested. Archive search,
details, separation, return/restoration, site/status administration
and remaining functionality still require migration. All customer
installer/portable packages remain the approved DesktopHost/WebView2
product until full native 69-route parity and physical Windows
keyboard/DPI/clean-machine acceptance.


## Phase 8 — slice 4: native read-only historical movement archive

The existing native administration directory offers **أرشيف التنقلات**
as a separate authenticated, Arabic RTL modal. This slice is read-only.
The original `PersonnelMovementService.ArchiveAsync` and
`DetailsAsync` remain the sole source for historically saved movement
snapshots, sorted and paged in SQLCipher. Type filters are `all`
(internal, external and return), `internal`, `external` and `return`;
search by historical name/service number is applied on the server, with
a hard bound of 50 movements per page. Separation remains in the
original separate archive and is **not** incorrectly included.

Each archive listing/detail call revalidates the exact SQLCipher
General/Ordinary Administration actor and session nonce both before and
after invoking the original canonical service. The WPF view checks the
original immutable movement ID, PersonId, dated name, number, origin,
destination, type and UTC commit timestamp against the selected row.
Forged or stale responses, unexpected pages, unauthorized sessions and
late asynchronous replies fail closed. Closing the archive, logout,
navigation and a personnel directory refresh discard pending reads and
erase historical rows. No SQLite writer, audit mutation, schema change,
new index, copy of the historical data, or alternate archive source
is introduced.

Six C# xUnit regressions were committed **before** implementation,
including read authorization, exact bounded pages and history, filters,
invalid input, logout cancellation and forged detail rejection.
A separate Python source/XAML negative-path contract runs with its own
immediate exit-code guard in BOTH Windows Core and Windows Release. The
existing nine full Release shards, real Windows WPF/WebView2 tests,
x86/x64 Portable and Installer packaging/acceptance and independent
SHA-256 audit remain mandatory on the exact final source SHA.

**Still not native:** batch transfer (up to 100), personnel separation,
archived-person identity resolution/return, site/status CRUD, full
settings, historical reports and the remaining 69-route parity. The
four customer packages still use the original complete
DesktopHost/WebView2, not this experimental WPF pilot. Real Windows
keyboard/DPI checks at 100%, 125%, 150% and independent clean-machine
acceptance remain necessary before any production switch.


## Phase 8 — slice 5: native one-person separation (preview, 5-second approval, commit)

The WPF personnel directory adds **فصل الفرد المحدد** for managers, and
only for ONE currently active person in an explicitly selected canonical
source-site filter. The current person must match the original page's
`PersonId`, `RowVersion`, site name and manager SQLCipher session.
Separation from "all sites", inactive/archive rows, a supervisor session
or stale page context is deliberately prohibited.

The Arabic RTL dialog requires a **5–1000 character explicit reason**.
Typing or opening the modal never writes to the database. A preview
calls the original `PersonnelSeparationService.PreviewAsync`; the
canonical response includes the live name, number, site, assignment,
revision, today's date, reason and one-use preview token. All are checked
against the frozen selected row. The UI waits at least **five seconds
after the preview is received** before enabling the separate confirmation.
The original SQLCipher service independently enforces its five-second
minimum from token issuance; the UI cannot bypass that server rule.

Only explicit confirmation can invoke the existing audited
`PersonnelSeparationService.CommitAsync` with one immutable operation
ID. The canonical atomic SQLCipher transaction closes the current
assignment, sets separated organizational status, stores a dated
movement, audit and idempotency receipt, and suspends linked eligible
user sessions; it does NOT physically delete the person, attendance
history or audit records. Any stale identity, changed day, invalid
token, day/month closure or previously recorded movement is rejected by
the canonical service. Logout, navigation, reason change, session/nonce
change and altered roster selection cancel pending preview and the
local confirmation delay. An ambiguous write outcome is **never
automatically retried**: the operator must consult the historical
separation archive and operations journal first.

Six C# xUnit regressions were committed before the implementation:
authorization, exact source, reason/nonmutating preview, mandatory five
seconds, forged identity, cancellation, and a lost commit response.
A separate negative-path structural contract runs with an immediately
checked exit code in BOTH Windows Core and Windows Release. The original
nine Release shards and canonical SQLCipher integration tests must
finish before building all four customer artifacts; real packaged
x86/x64 Portable/Installer acceptance and independent SHA-256 audit
must also succeed on the same final head SHA.

**Limitations:** Only one person at a time is exposed in native WPF;
the original distinct dismissal archive UI, archived identity return
and recovery, multi-person transfers, site/status administration,
remaining 69-route parity and real Windows 100/125/150% keyboard/DPI
and clean-machine UAT are still separate migration milestones. The
four customer binaries continue packaging DesktopHost/WebView2; there
is NO native production switch in this slice.


## Phase 8 — slice 6: immutable canonical separation archive in native WPF

Native **أرشيف الفصل** is a distinct manager-only read-only dialog in the
personnel administration screen. Its source of truth is the ORIGINAL
`PersonnelSeparationService.ArchiveAsync` and `DetailsAsync`, not
current roster status or a mutable UI cache. Records preserve the
historical name, number, source site, separation reason, effective local
date, actual UTC commit time and auditor identity from SQLCipher.
Search (name/number) and source-site filters use the original parameterized
queries. Every page is bounded to 50 rows, and the exact page metadata,
unique movement IDs, history fields and detail identity are verified.
The native modal exposes no update, delete, restoration or reactivation
button and issues no SQL or account mutation commands.

Authorization is revalidated before and after each SQLCipher read using
the exact original manager session nonce. Switching users or navigating
away scrubs pending page/detail operations and the displayed snapshots.
Results from an obsolete asynchronous read cannot leak into a new login
or replace historical facts. The detail view cross-checks every
immutable field, including the original separation reason and actor
ID, against the selected archive row.

Six test-first C# xUnit regressions cover forbidden roles/no session,
historical snapshots and paging, filtered search/site, delayed reads
on logout, forged detail payloads and malformed pages. A negative-path
structural guard runs independently with immediate exit checks in BOTH
Windows Core and Windows Release. The nine full Release shards,
pre-package WPF/WebView2 E2E, all four real x86/x64 package acceptances
and independent SHA-256 audit remain mandatory before merging.

**Not included:** an action to return separated individuals to active
service, which requires its own business-rule preview/commit review and
test-first migration. Customer packages still use the existing DesktopHost
WebView2 entrypoint. Native UI full route parity and clean-machine/DPI
manual approval have not been certified.


## Phase 8 — slice 7: audited native archived-person return (explicit SAME identity)

The native WPF personnel directory exposes **إعادة الفرد المؤرشف للخدمة**
only for one CURRENT SQLCipher roster row whose canonical state is
externally transferred (2), separated (3) or force-archived (4) with
ActiveFlag=false, RowVersion>=1 and a manager-only exact session nonce.
It NEVER activates a current active individual. The archived row's
immutable `PersonId`, name, service number, last-known organization
status and revision are frozen; selecting a different UI row cannot
change the intended identity. An explicit destination site is required,
and the original service checks that the destination remains active.

The WPF dialog calls **only** the original
`ArchivedReturnService.PreviewAsync` and shows the complete original
candidate list (up to 50) returned for the archived name and service
number, including each person's previous site, exit category and date.
The preview must contain exactly the selected person's existing
PersonId, name, number, version, organizational status and both
normalized name/number match indicators. No local or server-side guess
from a matching NAME alone is sufficient. A *separate unchecked
checkbox* requires the operator to certify this is the SAME person
before the confirmation button is enabled. A changed destination
invalidates the preview and clears the attestation.

Only that human-confirmed, one-time action calls original
`ArchivedReturnService.CommitReturnAsync` with the original
actor-bound preview token, the **same** PersonId, explicit `decision:
"same"` and a unique operationId. The canonical service revalidates
archived row version/status, historical assignment closure, future-day
continuity, day/month locks, conflicting active/archived numbers,
site activity, overlapping movements/assignments, and token ownership.
Its SQLCipher transaction appends a dated RETURN movement and audit
record, opens the new assignment and reuses the original PersonId. Old
attendance, identity and exit history are preserved; no duplicate
person or schema is created.

Both previews and writes revalidate the live General/Ordinary
Administration SQLCipher principal and session nonce before and after
the original service. A logout, route change or changed page invalidates
pending previews and hides stale responses. A missing or uncertain
write receipt does not auto-resend, and that same authenticated session
cannot reopen the workflow; operators must first examine the roster,
movement archive and operations audit.

Eight C# xUnit test-first cases cover role/session denial; archived
selection; explicit destination; nonmutating preview; multiple
candidate disclosure and same-person checkbox; duplicate archived number refusal; forged row revision;
stale responses; one successful write; and uncertain-response
no-retry. A dedicated negative-path source/XAML contract with an
immediately checked error status is added to BOTH Windows Core and
Windows Release. The nine Release shards, WPF/WebView2 E2E, two x86
and two x64 customer packages, real four-package acceptance and
independent SHA-256 provenance remain merge prerequisites.

**Production limitations:** This is ONE PERSON per action, NOT an
automatic resurrection of archived accounts or historical attendance
and NOT the identity correction/new-person feature. Full account
management, bulk moves, site/status CRUD, import/export,
reports/settings and 69-route parity are separate work. The shipped
customer installers and portable binaries continue using the original
DesktopHost/WebView2. Native WPF is NOT yet production-approved;
independent physical 100/125/150% DPI, accessibility, keyboard,
clean-machine and authenticated return UAT remain required.


## Phase 8 — slice 8: native manager site listing, creation and name history

The native **إدارة المواقع** dialog now uses the original
`BridgeSharedServices.ListSitesAsync(includeInactive:true)` to display
both active and retired site IDs, names and optimistic RowVersion.
The system-protected `SITE-UNSPECIFIED` cannot be renamed. A site row
can only be selected from the **current live** authenticated catalogue;
forged row references or stale page results are never trusted.

**Create:** the manager enters a validated 2–100 character name,
reviews a separate local, explicitly non-writing summary, and only a
distinct confirm press calls the canonical
`AdminConfigurationService.CreateSiteAsync`.
**Rename:** a current active site row provides immutable SiteId and
RowVersion; the new name goes through the same explicit review, then
calls original `AdminConfigurationService.RenameSiteAsync` with
`expectedRevision`. This is a local UI review and NOT a server-issued
preview token: the original canonical SQLCipher transaction is the
authoritative decision about duplicate names, protected sites, name
history collision within a day, stale row versions, and audit history.
Both actions use one operationId, matching audit receipts, server-side
session + manager role checks before and after the original service.
An ambiguous write is never auto retried, and the manager must consult
the catalogue and operations journal before any subsequent attempt.
Successful completion refreshes the administration roster catalogue.

No direct native SQLite/SQLCipher writer is introduced. Site deletion,
deactivation, automatic reassignment and historical movement rewriting
are expressly NOT implemented in this slice. The original
`RemoveSiteAndReassignCurrentPersonsAsync` remains unchanged until a
separate safety review and test-first implementation. Attendance
statuses, bulk personnel movement, Excel import and other native admin
routes remain future slices.

Eight test-first C# xUnit regressions cover the manager-only opening,
actual active/retired rows, protected site, new-site validation and
nonwriting review, exact original SiteId and revision on rename, changed
input invalidation, delayed read after logout, forged commit receipt
and no retry after unknown outcome. A negative-path fail-closed guard
runs before expensive Windows jobs in BOTH Windows Core and Windows
Release; all nine Release shards, real WPF/WebView2 E2E, all four
x86/x64 Portable/Installer package acceptance jobs and SHA256
provenance audit remain mandatory before merging.

**Production limitation:** the four customer binaries continue to
ship the ORIGINAL DesktopHost/WebView2 executable. Manual Windows
clean-machine, keyboard/accessibility and DPI 100/125/150% acceptance
and complete native 69-route parity remain required before any native
package switch.


## Phase 8 — slice 9: native attendance-status catalogue (create, edit, deactivate)

An Arabic RTL WPF **إدارة حالات التحضير** overlay is attached to the
authenticated administration page. The status list delegates **only** to the
original `BridgeSharedServices.ListActiveStatusesAsync` and shows canonical
`StatusId`, name, symbol, `#RRGGBB` color, `RowVersion` and the canonical
count used TODAY. It does not invent an inactive-status report or copy the
historical attendance definitions into native storage.

All three actions are explicitly reviewed locally before any write:
**Create** requires a 2–75-character name, a 1–5-character symbol and a
6-hex-digit color; a distinct confirmation calls the original
`AdminConfigurationService.CreateStatusAsync` with one operationId.
**Update** freezes the actual selected live row's immutable StatusId and
base revision; changes to name, symbol or color cancel a prior review;
confirmation calls original `UpdateStatusAsync` with
`expectedRevision`. The SQLCipher service independently rejects duplicate
normalized name/symbol, stale row, and same-day historical name-interval
overlaps and appends a dated snapshot/audit event.

**Deactivate** is logical, not destructive: only a live selected active
status can be reviewed; the summary includes today's canonical usage count.
An additional **unchecked checkbox** certifies the operator understands
the action removes the status from future options but does not delete
past AttendanceRecords or immutable snapshots. Confirmation calls only
original `AdminConfigurationService.DeactivateStatusAsync` with the exact
StatusId, base revision and operationId. The original SQLCipher transaction
independently **forbids deactivating the default automatic attendance
status**, revalidates version and writes the audited deactivation while
preserving existing historical records. The canonical deactivate receipt
does not expose a RowVersion; the WPF adapter reports the revision implied
by the successful version-checked original UPDATE, not a fabricated
server version field.

No write occurs on opening, typing, reviewing, navigation or changing
the selected item. Both read and write calls validate the exact live
General/Ordinary Administration role, SQLCipher session nonce and principal
before/after the original service. Closing, logout or switching pages
removes stale data and cancels previews. Uncertain write results, stale
identity or malformed receipts cause a same-session write lock; **no
automatic retry** is attempted. The operator must inspect the original
status catalogue and operations audit first.

Nine C# xUnit test-first cases cover no-session/supervisor refusal,
canonical active status projections including today's count, nonmutating
create review, exact original StatusId/version update, explicit logical
deactivation, changed field invalidation, duplicate/forged rows,
late response after logout, and forged/uncertain write response no-retry.
Both Windows Core AND Windows Release execute an immediate fail-closed
negative-path contract prior to the full C# tests. Merge still requires
nine deterministic Release shards + real WPF/WebView2 pre-package E2E,
followed by genuine x86/x64 Portable/Installer packages, four independent
package acceptance jobs and SHA256 audit **all on the final head SHA**.

**Limitations:** The native pilot deliberately does not expose raw status
deletion, a second SQLite writer, retroactive edits to any attendance
history, or protected-default bypass. Inactive status history and any
advanced status reactivation are separate future work. Remaining native
features include site retirement and personnel reassignments, batch
transfers, Excel personnel import, native reports, backups and settings,
plus remaining 69-route parity and independent Windows keyboard,
accessibility, clean-machine and 100/125/150% DPI UAT. The **four shipped
customer variants still use original DesktopHost/WebView2** until this
full production parity gate is explicitly approved.


## Phase 8 — slice 10: native WPF site retirement and safe reassignment

The original `AdminConfigurationService.RemoveSiteAndReassignCurrentPersonsAsync`
already implements an **atomic soft retirement**, not an SQL DELETE: it
deactivates a non-system site and moves only its current **open and
eligible** person assignments to the protected system site
`SITE-UNSPECIFIED` ("غير محدد"). It retains existing PersonIds,
historical site/name/identity snapshots, old dated assignments,
attendance records and prior movements; all new assignments and audit
events are in one original SQLCipher transaction.

**No destination is selectable:** unlike a standard person transfer,
site retirement has exactly one canonical destination. The native
sites catalogue now exposes a separate `إيقاف الموقع المحدد ونقل انتساباته`
command only for an actual **selected current active non-system site**,
with manager-only role and server-resolved live session nonce. System
site `SITE-UNSPECIFIED` and forged/stale list rows are denied.

A newly added **read-only canonical impact preview** method
`AdminConfigurationService.PreviewSiteRetirementAsync` reports the
original active site's immutable SiteId, name and RowVersion; exact
count of open assignments; effective local date; the fixed
`SITE-UNSPECIFIED` destination; and clear eligibility/blocking
reasons. It never writes to SQLCipher. It preflights the original
service's no-retirement rules for inactive or invalid open assignments,
same-day newly opened assignments, closed DAY/MONTH periods, and an
individual's attendance or movement on the effective date. Invalid
protected/missing/stale sites reject. Previews are advisory only;
the original commit rechecks ALL version, count, closure, assignment
and date constraints atomically, refusing change rather than rewriting
past records.

The modal discloses site name, stable ID, revision, active assignment
count, specific effective date and system destination. The operator
must separately tick an unchecked consent: **إيقاف الموقع ونقل
انتسابات جميع الأفراد إلى غير محدد مع الحفاظ على التاريخ**. Without
eligibility and consent, no commit is possible. Any stale/rejected
preview fails closed. The single explicit confirm calls ONLY original
`RemoveSiteAndReassignCurrentPersonsAsync` with actor-bound
`siteId`, `expectedRevision`, the exact preview
`expectedActiveCount`, `confirmed:true`, and one unique
`operationId`. The full canonical receipt must match original
SiteId/name, new RowVersion, exact reassigned count and date and must
report `active:false`.

No native direct SQL writer or schema migration is introduced.
The site catalogue and administration roster refresh after successful
close. Logout, page navigation, source row change and stale replies
invalidate a pending review. If a commit response is lost or malformed,
the same session is blocked from replaying the action; the operator
must inspect original sites, personnel assignments and audit events.
There is no silent retry and no workaround for a closed day.

**Tests-first:** Eight C# native view-model xUnit tests were
committed *before* implementation, covering no-session/supervisor,
protected site and forged-row denial; non-writing preview with
immutable source/version/count/fixed destination; blocked/stale
previews; explicit one-time consent; stale day/count/identity;
logout-late-response; unknown write no retry and nonselectable
destination. Two additional integration regressions in the existing
synthetic SQLCipher site-retirement suite verify the side-effect-free
count read and protected/closed-day behavior alongside existing atomic
reassignment/history tests. A structural negative-path source/XAML
contract runs with fail-closed immediate exit in BOTH Windows Core
and Windows Release before costly builds.

**Merge gate remains unchanged:** same-head green Core and Release,
nine disjoint C# Release shards (1,162+ unique tests), true pre-package
Windows WPF/WebView2 E2E, two 32/64-bit builds only AFTER tests, all
four real Portable/Installer acceptance jobs, then independent SHA-256
audit. Manual clean-machine Windows, keyboard/accessibility and
100/125/150% scaling evidence remain separate production requirements.
The four published customer packages continue to use original
DesktopHost/WebView2 until ALL native 69 routes and manual acceptance
are proven. Future native administration slices: batch movement,
import personnel Excel, reports and settings; this slice does NOT
substitute for the original person transfer features.


## Phase 8 — slice 11: native WPF internal batch transfers, selected current page ONLY

The original `PersonnelMovementService.PreviewAsync` and
`CommitAsync(external:false)` already support **1–100 PersonIds in ONE
atomic SQLCipher operation** using an actor-bound one-use preview token,
identical mutation idempotency and a single transaction for all new
movement records, effective-dated assignments and audits. The canonical
service independently validates current active status/assignment,
original stable PersonId and RowVersion, source site, destination site
activity and absence of any previous movement on the effective date;
any stale member rejects the ENTIRE batch. It does NOT rewrite an old
attendance snapshot or retroactively alter the person's earlier site.

The new Arabic RTL WPF `نقل جماعي داخلي — الصفحة الحالية` command is
available only to the live manager in administration with an
**explicit source-site filter** and active-person status filter.
Selection is NEVER inferred from the site's total count or from
unloaded pages. Only the at most 100 verified live rows in the CURRENT
visible directory page are available, all initially unchecked. The
operator ticks individual people, chooses a distinct active destination
site, and presses the separate **nonmutating canonical preview**.
Every returned person must match the selected immutable PersonId,
display name, number (ع), RowVersion, original source site and
source AssignmentId; the date must equal today, destination name must
match and the actor-bound one-use preview token must be a 64-digit hex
value. A forged, missing or extra member invalidates the **whole**
preview. Changing any selection or destination clears the old token
and the human attestation.

The preview shows every selected person's original name, number (ع)
and immutable PersonId, exact total and explicit source/destination
for review. A separate unchecked checkbox requires the manager to
certify the exact list and destination. Only after this consent does
one call to the ORIGINAL `PersonnelMovementService.CommitAsync` occur
with original one-use preview token, `external:false` and one
unique operationId; it is NEVER a loop of individual writers. The
canonical SQLCipher transaction independently rechecks the entire
batch, persists each immutable movement/assignment, and stores one
matching receipt for the whole action.

Both preview and commit validate live role, SQLCipher principal,
unchanged authenticated session nonce and the current page
identity before and after the operation. Navigation, logout,
page refresh or a changed destination/checkbox invalidate pending
previews; unknown outcome, lost response or malformed receipt locks
the same manager session from an accidental retry. The operator must
verify the roster, original movements archive and operations audit
before any new attempt. No silent resend of a possibly persisted
batch, no attendance-history edits and no direct native SQL writer.

**Test-first:** Nine C# xUnit regressions were added to the independent
feature branch BEFORE the implementation: RBAC/logout denial, wrong
source and stale/duplicated rows, manual selection of ONLY visible
people, non-writing preview, forged/missing candidate, selection or
destination invalidation, explicit one atomic write, cancellation of
late preview on logout, lost/forged receipt no-retry, and roster
replacement. The original SQLCipher
`PersonnelMovementIntegrationTests` continue to validate atomic
multi-person movement, replay idempotency, transfer after attendance
and preservation of prior monthly/attendance history. A fail-closed
negative-path structural contract executes separately in BOTH Windows
Core and Windows Release before C# tests and packaging.

**Boundaries:** This slice transfers INTERNAL personnel only;
EXTERNAL batch transfer must be treated as a separate sensitive slice
because it may revoke linked accounts/sessions. Batch selection does
not cover hidden roster pages or automatically select a site's full
strength. Site management, attendance, archived identities and
reports must not be silently affected. The shipped four customer
variants continue using the original DesktopHost/WebView2 host.
Production adoption of native WPF still requires all 69 route
equivalents plus clean-machine Windows, keyboard/accessibility,
100/125/150% DPI acceptance. The exact-head merge gate still
requires two green parallel workflows, nine disjoint C# Release
test shards and genuine WPF/WebView2 E2E BEFORE building x86/x64
Portable+Installer, four package acceptances and independent SHA256.


## Phase 8 — slice 12: external batch movement and linked-account safety

The native Arabic RTL `نقل جماعي خارجي — الصفحة الحالية` dialog adds
the original **external** operation to the separate internal batch
slice, without modifying the canonical `PersonnelMovementService`.
This is a higher-impact personnel exit: in its original ONE SQLCipher
transaction, `CommitAsync(external:true)` moves all selected active
people from their source assignment to an external destination,
marks each Person's status as externally transferred and inactive,
records individual immutable movements/assignment closure/audits,
**suspends every account linked to each exited PersonId and revokes
its sessions** using the existing
`AccountLifecycleService.SuspendAccountsForPersonnelExitAsync`.
Returning a person to active status later does **not** silently
reactivate any previously suspended account. Independent founders
with `LinkedPersonId = NULL` remain protected.

Selection is manual, initially zero and from the current visible,
authenticated source-filtered personnel page ONLY (1–100 rows maximum).
No hidden page, no entire site default, no batch written as a loop
of individual transfers. An explicit external organisation/destination
name (2–150 characters) is entered, not a native site ID. An original
`PersonnelMovementService.PreviewAsync(external:true)` issues an
actor-bound one-use token containing exactly the selected original
PersonIds, name, service number (ع), RowVersion, assignment ID, source
site and local business date. The WPF adapter and view model check
**every** returned person against its corresponding selected current
row, the token's 64-hex-digit envelope, exact external destination,
date and count. A missing member, modified row or replaced page rejects
the **entire preview**, without any write.

A visibly highlighted caution explains the real account/session
effect. Two separately **unchecked** operator acknowledgments are
required **after preview**, first for identities and destination,
second for **linked-account suspension and session revocation**.
Changing any selection or external destination clears BOTH approvals
and invalidates the original preview. Only a second explicit confirm
issues ONE original SQLCipher `CommitAsync(external:true)` request
with that preview token and a new unique operationId. The canonical
service revalidates every PersonId, row revision, source assignment
and absence of a prior same-day transfer in its own atomic transaction.
One failed member means **no one** is moved, no account is suspended
and no session is revoked. Canonical original idempotency protects
against duplicate movements at the storage layer. The WPF interface
does not automatically retry a possibly persisted batch; uncertain
writes or forged/missing receipts lock the same manager session until
the administrator reviews original movement archive, users, sessions,
roster and audit events.

Test-first: nine new native xUnit tests were committed before any
external interface/implementation, including manager-only RBAC,
duplicate/forged row refusal, explicit selection, 100-person cap,
forged identity/count/preview envelope rejection, invalidated
double approval, genuine two-person single atomic commit, stale
response after logout and uncertain no-retry. Two additional
**original SQLCipher integration tests** were committed before the
implementation: two independently linked accounts and sessions are
both suspended/revoked exactly once in a two-person batch, and a stale
second member causes a complete rollback leaving a first member's
linked account enabled. Existing integration tests still verify
single-person linked-session revocation, the unrelated founder,
historical attendance invariance and true transactional idempotency.

A separate negative-path structural contract now runs in **both
Windows Core and Windows Release**, before expensive .NET builds.
The untouched release workflow still requires both Windows workflows
green on the final PR head, all nine disjoint C# Release test shards
and real WPF/WebView2 E2E **before** building 32/64-bit Portable
and Installer (four customer variants), all four acceptance jobs,
and independent SHA-256 provenance. The manual clean-machine,
keyboard/accessibility and 100/125/150% Windows DPI gate remains
separate from GitHub CI. The four production customer variants
continue shipping the original DesktopHost/WebView2 executable
until complete native 69-route parity and manual approval.


## Phase 8 — slice 13: additive-only local Excel XLSX personnel import

A new RTL native WPF **استيراد كشف أفراد Excel** overlay can be opened
only from the authenticated manager's administration screen. A Windows
OpenFileDialog accepts a **local** `.xlsx` file (max 160 KiB, the original
bridge envelope). The bytes are passed in memory to the **original
`ExcelPersonnelImportService`**, never to a second parser, SQL command,
new schema, remote upload or untrusted database filename. Its original
`SelectAsync`, `AnalyzeAsync`, `PreviewAsync`, and `CommitAsync`
run with the **exact current authenticated SQLCipher actor** and role
verified before/after each stage; the file-picking code zeroes the file
byte array after staging.

**Additive-only guarantee.** This WPF slice always stages the workbook
with `updateExistingCustomFields:false` and commits with
`approveCustomUpdates:false`. It NEVER edits names, existing service
numbers, assignments, custom columns or past attendance for known
PersonIds. Original normalized service-number uniqueness and archived
identity checks reject duplicates into the original saved issues
report. Similar Arabic names are **only warnings**, NEVER evidence of
same-human identity, merge or a reason to automatically reopen an
archived person. An untrusted, incomplete or inconsistent source preview
is rejected before any commit. No direct native SQL writer exists.

The source parser's limit is 500 analysed rows; this initial native
pilot deliberately requires **at most 100 ACCEPTED new persons** and
displays each one before authorization. This is stricter than the
existing DesktopHost import, which still supports the original higher
limit of 500. Every rejected row and its Arabic explanation, all
proposed new sites, and **all** same-name warning candidates are visible
in the preview (at most 40 candidate groups are supported by the
original advisory API; otherwise native preview refuses to commit and
the operator uses the original DesktopHost importer). Every accepted
row's name, exact service number (ع), worksheet, row and target site
is rendered in WPF. The original parser preserves text leading zeroes,
validates numeric cells, rejects Excel formulae, detects repeated
numbers and provides original signed, one-use approval tokens.

Three separate, initially unchecked approvals are presented:
(1) review all new people and all rejected rows; (2) explicitly allow
the original import to **create any listed missing sites** in the
same atomic transaction; (3) explicitly acknowledge *all* shown
same-name warnings without merging identities. The latter two are
mandatory when corresponding sites or name hints exist. Selecting a
new file clears previous approvals and invalidates its original
one-use plan. No data is written by opening, choosing, selecting,
analyzing or previewing a workbook.

A single explicit confirm calls ONLY original
`ExcelPersonnelImportService.CommitAsync` with the signed plan token,
one operationId, `approveCustomUpdates:false`, actor's original
user ID and username. Original SQLCipher independently re-checks
accepted rows, all duplicates, custom fields, site catalog drift,
plan expiry, session-bound token and all required constraints **before
any inserts**. New PersonIds, dated identity history, assignments,
optional new sites, rejected-row report, batch receipt and audit are
committed in one original transaction, or rejected without partial
writes. The WPF adapter validates the returned original batch ID,
counts, custom-update count **zero** and site creation count.
Lost responses, stale session or forged receipts lock this manager's
same session from any automatic re-import. Review original import
history, roster, sites and audit before a new attempt. The original
application's request-idempotency remains untouched.

**Test-first:** nine xUnit regression tests were committed before
implementation, exercising role refusal, local file limits, review
without writes, independent site/name consents, duplicate and
historical-person issue handling, all accepted people displayed,
rejection of existing-custom-field updates, new-file invalidation,
late result after logout and unknown write no retry. Existing true
SQLCipher integration tests exercise all 4 original import stages,
same PersonId safety, duplicate number rejection, automatic site
creation, formula isolation, name-collision advisories, archived
person rejection, lost-reply idempotency, multi-sheet mapping and
historic attendance preservation. A new fail-closed structural guard
runs in BOTH Windows Core and Windows Release before .NET tests.

**Production and merge:** Native WPF remains a development pilot;
customer x86/x64 Portable/Installer packages still ship the original
DesktopHost/WebView2 UI with its larger importer. Merging the slice
requires the exact final SHA to pass BOTH parallel Windows Core and
Windows Release, all nine Release C# test shards, real prepackage WPF/
WebView2 E2E, then both x86/x64 package builds, all FOUR packaged
acceptance jobs and independent SHA256 audit. Clean-machine Windows,
keyboard/accessibility and DPI 100/125/150% manual UAT remains
separate. Legacy screen/route parity, export, historical import
results and custom-field updates will be handled in later slices.


## Phase 8 — slice 14: safe multi-worksheet XLSX import, single WPF workflow

After reconciling competing PRs #33 and #34, **#33 is the sole
approved native import implementation**, merged into main at
`29f14b594d23a9f185acd8bf4bc2a9c049492cac`. Do not merge PR #34
unchanged: it offers a tempting 500-addition approval while displaying
only the first 100 accepted identities, and duplicates the original
import modal/view model/adapter. Its multi-worksheet option is ported
here as an incremental change to the existing original SQLCipher
import, **without** introducing another importer.

The original WPF import overlay now has an explicit Arabic checkbox
`استيراد جميع أوراق العمل`. It defaults **unchecked**, so
first-worksheet import and all earlier callers/tests are unchanged.
The operator can opt in *before selecting* a local XLSX; the
existing `INativeExcelPersonnelImportBackend` has a safe optional
overload carrying `bool allSheets`, and an unsupported provider must
throw rather than silently import only the first sheet. The existing
SQLCipher adapter passes the flag to the **original**
`ExcelPersonnelImportService.SelectAsync` as `allSheets:true`,
which parses all worksheets using the original workbook relationships,
headers, duplicate/identity/site validation, signed actor-bound
workbook token and one-time import preview token. The adapter
independently validates the original `selectedWorksheets` allowlist
and requires every accepted, rejected and same-name-collision row to
belong to a selected worksheet.

**The critical limit is on accepted people, not merely Excel rows.**
At most 500 source rows are inspected, with every rejected row/issue
visible. The original parser now exposes all 1–500 accepted people
in its canonical `acceptedPreview` rather than silently truncating
at 100. All accepted people across ALL selected worksheets must appear
with immutable name, number (ع), site, worksheet and row before approval.
Never approve 500 additions based on a truncated 100-person display;
a file containing 501 or more data rows must be rejected without writes. The single original SQLCipher transaction
continues to enforce `updateExistingCustomFields:false` and
`approveCustomUpdates:false`: no existing PersonIds, identifiers,
site assignments or historical attendance are modified.

Changing the sheet-mode checkbox invalidates any staged original
review, one-time preview token and *all* prior unchecked consent
flags; the operator must choose and analyze the XLSX again.
Logout/navigation cancels late previews. A failed/unknown write
response is not retried automatically: inspect original import
batches/roster/audit before doing anything else. The four
production variants remain the original DesktopHost/WebView2
until full 69-route WPF parity and clean-machine acceptance.

**Test-first:** the seven original xUnit cases preceded the multi-sheet
implementation; additional 500-row boundary and truncated-preview tests
were committed before the 500-row extension (default first sheet, explicit two-sheet accepted
list, mode-change invalidation of three approvals, prevention of
truncated accepted identities, forged/custom-update refusal,
late logout response cancellation, no-session/supervisor denial).
Existing 9 unit tests for safe native XLSX imports remain in place,
alongside real SQLCipher multi-worksheet/relationships integration
tests. A new fail-closed structural negative-path contract now
executes in BOTH Windows Core and Release before all C# tests.
Exact final-head success is mandatory for BOTH Windows workflows;
nine disjoint Release test shards and real WPF/WebView2 E2E BEFORE
building x86/x64 Portable and Installer; all four package acceptance
jobs and independent SHA-256 provenance audit. Manual clean-machine
Windows, keyboard/accessibility and 100/125/150% DPI evidence remains
a separate production-gate requirement.


### Clarification — 23 November 2026: import limit

The native WPF importer accepts **up to 500 rows/names in one local XLSX**,
including an explicitly selected multi-worksheet workbook. The canonical SQLCipher
preview now returns **every accepted new identity**, not only the first 100,
so a manager can verify all names, service numbers, worksheets and sites before
individually approving creation. A workbook with 501 or more rows is rejected
without writes. Existing identities, rejected rows, and audit/idempotency
protections remain unchanged. The required first-test regressions include 500
accepted/committed atomically, 501 rejected, and a forged truncated 500-row
preview denied. This change does not relax the separate name-collision hint
safety gate: when complete collision evidence is unavailable, import is denied
rather than allowing an unseen approval.

## Phase 8 — slice 15: read-only XLSX import outcomes and rejected-row review

The native Administration window now provides a separate RTL WPF modal
**سجل دفعات استيراد Excel** after the original, unchanged import action.
It reads only the existing `ExcelImportOutcomeService.QueryAsync` and the
original encrypted SQLCipher tables. The canonical service restricts each
list and detail query to committed import batches whose `CreatedByUserId`
is the actual server-authenticated user. Consequently, this screen shows
the most recent 30 batches belonging to the currently signed-in manager;
it is not a global cross-account audit view. A selected batch displays its
saved rejected rows and Arabic reasons without reconstructing them from
the source workbook or from a transient import preview.

The adapter verifies the real manager's SQLCipher session/nonce and role
before and after each read. It checks canonical batch counts, committed
status, dates, distinct identifiers and the exact number of saved issues.
The MVVM requires that selection come from the currently displayed list,
matches the fetched immutable batch to the selection and fails closed on
truncated or mismatched evidence. Refresh, navigation, logout, cancellation
and changes to the active identity invalidate any in-flight list/detail read
and clear cached personnel/import evidence. No new database schema, ad-hoc
SQL, export, import-plan replay, or writes are introduced. Existing 500-row
XLSX import, complete approval preview and historical person integrity
remain unaffected.

Seven independent test-first xUnit regressions cover anonymous/supervisor
denial, original owner-scoped list and detail, forged batch mismatches,
duplicate batches, stale async results after logout and refresh/close
cancellation. The canonical `ExcelImportOutcomeIntegrationTests` continue
to exercise the original SQLite owner filter and rejected-row evidence.
A dedicated negative-path structural guard is required independently by
**both** Windows Core and Windows Release. The standard nine Release shards,
real WPF/WebView2 E2E, 32/64-bit Portable+Installer packaging, all four
package acceptance jobs and SHA-256 audit must pass on the exact PR SHA
before merge. Manual clean-machine 100/125/150% DPI and keyboard UAT still
blocks any claim that the experimental WPF shell is production ready.

Next slice: expose the original `ExcelImportOutcomeService.ExportIssuesAsync`
only behind an explicit audited export action, with verified local output
directory and no retry after uncertain file-write results. Then continue
native screen/69-route parity before switching production hosts.


## Phase 8 — slice 16: export committed Excel rejection evidence as XLSX

This increment completes the next route after slice 15 without replacing any
legacy production screen. The existing Arabic RTL WPF **سجل دفعات استيراد Excel**
modal displays a new explicit **تصدير الصفوف المرفوضة إلى Excel XLSX** action
only inside the reviewed details of a committed import batch owned by the
currently authenticated manager. A separate unchecked acknowledgement of
the rejected evidence is mandatory. There is no automatic file generation
while browsing the history, selecting a row, or opening details.

The native MVVM sends **only the verified original batch identifier**,
never a chosen report filename, directory or workbook body, through
`INativeImportOutcomeHistoryBackend.ExportIssuesAsync`. Its SQLCipher adapter
checks the live authenticated role/session before and after the operation
and calls ONLY the already-existing
`ExcelImportOutcomeService.ExportIssuesAsync`. That service independently
verifies `CreatedByUserId=$actor AND Status='COMMITTED'`, loads the actual
persisted rejected rows, and uses the configured and validated output
directory from settings. The canonical XLSX writer uses inline strings to
avoid formula injection, a non-overwriting new .part file, verified flush,
and a final atomic move. The original 500-name import limit and existing
person/attendance data are unchanged.

The returned receipt is accepted only when the exact selected batch,
rejected-row count, XLSX format, and an absolute output path with a matching
filename agree. A missing, late, cancelled, mismatched or failed response
is treated as **uncertain**, never retried automatically; the same manager
session must inspect the configured report directory before any new export
attempt. Closing, refresh, navigation, or logout revoke any in-progress
acknowledgement and stale UI result. A session that became uncertain
cannot silently retry merely by reopening the native modal. Output files
are not uploaded or placed inside GitHub.

The slice retains the current visual treatment and RTL layout. Seven C#
xUnit regressions were committed ahead of UI integration for authorization,
no export-on-read, mandatory explicit approval, no empty report,
exactly-one invocation, mismatched receipt, logout late results and
lost-response no replay. A dedicated fail-closed structural guard runs in
**both** Windows Core and Windows Release, on top of the full native and
original SQLCipher tests. Before merge: both workflows must be green for
the **exact PR head**, with all nine disjoint Release test shards and real
WPF/WebView2 E2E before the x86/x64 Portable and Installer packaging,
then all four packaged acceptance jobs and independent SHA-256 audit.
The separate clean-machine DPI 100/125/150%, keyboard and accessibility
manual UAT is still required before switching the customer DesktopHost.

**Next:** continue mapping original remaining routes and screen behaviors
into native C#/WPF in small test-first increments. Do not switch the
production entry point until all 69 routes and manual UAT are satisfied.


## Phase 9 — slice 1: first read-only native view of unified personnel report (screen_025)

This incremental native C#/WPF slice begins **the existing single unified
`screen_025` report inside Administration / Force Management**. It does not
introduce a second Reports section, a competing report engine, any SQL writer
or a new database table. The operator chooses exactly one person from the
currently displayed authenticated Administration roster page. The selection
must remain the same in-memory source-row object and the administrator must
retain a real, matching, authorized SQLCipher nonce/role. The screen remains
read-only.

The WPF adapter calls **only**
`PersonnelReportService.ReportAsync({personId, attendancePage, movementPage,
identityPage})`, using immutable `PersonId`, not person name or
reusable service number (ع). The original report already reads effective
historic attendance status/site snapshots, dated identity revisions,
internal/external transfers, dismissal/return movements and their original
executor attribution. It supports a bounded 100-row page for each of the
three displayed streams. The native display shows historic attendance
**name and number snapshots only when recorded**; missing source history is
explicitly shown as `غير موثق تاريخيا` and never replaced with the
person's current display identity.

The first screen slice displays complete aggregated attendance-status
counts and independently paged (up to 100 source rows at once) historical
attendance, movement/return/dismissal facts and identity changes.
Previous/Next only query the canonical service using the original
page parameters. The returned `PersonId`, page indexes, 100-row bound,
total counts, has-next flags and all visible rows are validated before
display. No selected-row list is used as an attendance source or to
reconstruct historic identity. Stale responses after logout, navigation,
a roster refresh, role/session change, cancellation or changed selected
person cannot publish an earlier person's report.

**Not yet native:** the unified report's group mode, its XLSX export,
site-history, monthly detail, revisions and full audit panes. These
remain available in the original complete DesktopHost/WebView2
implementation. Accordingly, `screen_025` is **not declared fully
migrated** within the original 69-route matrix, and the customer
x86/x64 Portable and Installer outputs still use the existing original
production host. This is a guarded functional increment, not a launch
or a claim of full UI parity.

Seven focused C# xUnit tests were committed **before** the adapter and
WPF UI implementation. They cover manager-only authorization, current
row-reference selection, original immutable person identity, explicit
missing historic identity evidence, forged identity/page rejection,
100-row attendance pagination, logout-late results and closed state
cleanup. A separate fail-closed Python structural negative-path guard is
registered independently in both Windows Core and Windows Release.

**Merge gates:** both Windows pipelines must pass on the identical final
PR head SHA, including real SQLCipher and WPF/WebView2 E2E before
packaging, the nine disjoint C# Release shards, x86/x64 Portable+Installer
builds, all four customer package acceptance jobs and independent SHA-256
audit. Real clean-machine UI/keyboard/accessibility validation at
100/125/150% DPI remains a separate manual production gate.

**Next slices:** extend the exact same report using the existing
canonical SQLCipher service to show the remaining original individual
history panels, then group mode and original XLSX report export, before
claiming `screen_025` functional parity or changing the production host.


## Phase 9 — slice 2: native effective-dated site history and attendance corrections

Builds on merged Phase 9 slice 1 (PR #38), inside the **same**
`screen_025` individual report and the **same** original
`PersonnelReportService.ReportAsync` SQLCipher source. The original
read-only report returns `PersonAssignments` with the effective-dated
site-name snapshot from `SiteNameHistory`, and append-only
`AttendanceRevisions` with original before/after status, original
effective date, explanation, authorization method, saved execution
timestamp and executor's original audit attribution. No data migration,
historical re-labeling, new SQL queries, duplicate reporting engine or
write operation was introduced.

The WPF view now includes two more independent, bounded 100-row
history lists: **previous sites / site memberships** and
**approved attendance corrections**. Each list has its own Previous/
Next controls and report parameter (`sitePage` or `revisionPage`)
while all existing attendance, movement and identity paging retains
the previous source request indices.

The native adapter verifies the current SQLCipher administrator nonce
and role before and after the original service read, checks the exact
`PersonId`, page echoes and source data. The presentation layer
independently checks total counts, next-page flags, all returned row
counts, required original historic fields and current selected-row
ownership, failing closed rather than displaying mismatched history.
Logout, navigation and a roster refresh invalidate the pending read;
the app does not present or fabricate historical evidence.

A new test-first xUnit class asserts isolated page transitions,
immutable site-name and correction executor snapshots, rejects
forged page indexes, totals, has-next flags, row counts and
unauthorized/stale roster selections, and verifies late-response
invalidation. A new fail-closed negative-path structural guard runs
in both Windows Core and Windows Release, in addition to the
previous Phase 9 tests.

**Still not fully migrated**: the original unified report's
monthly-status detail, full audit timeline, grouped reporting,
advanced report filters and XLSX export. All those remain in the
production DesktopHost until an equivalent native implementation
passes complete route/role/functional parity. Neither the 69-route
acceptance matrix nor the production packaging host is switched
by this incremental slice.

**Required PR merge gates**: success of BOTH Windows Core and
Windows Release at the same exact final SHA, all nine C# Release
test shards, pre-package Windows WPF/WebView2+SQLCipher E2E,
x86/x64 Portable and Installer builds, four package acceptance jobs
and independent SHA-256 verification. Manual clean-machine
Windows and DPI 100/125/150% acceptance remains a separate
production gate.


## Phase 9 — slice 3: original monthly status totals and individual audit timeline

Extends merged Phase 9 slices 1–2 in the SAME unified `screen_025`
native C#/WPF report under Administration. The only source continues
to be the canonical `PersonnelReportService.ReportAsync` using
immutable `PersonId`, original encrypted SQLCipher storage and real
signed-in admin role/nonce verification before and after service calls.

**Monthly status summary:** the original service returns
`monthlyTotals` grouped from every saved `AttendanceRecords` day by
`yyyy-MM`, immutable `StatusId` and historical status-name snapshot.
The native report renders all original month/status rows, not totals
inferred from the visible attendance page. It verifies that source
periods are calendar-valid, status names/IDs are present, counts are
positive, no historical month/status key is duplicated and the sum
equals the original individual `attendanceTotal`. If the original
non-paged monthly output exceeds a documented 5,000-row
client safety bound, the native view **fails closed** and explicitly
reports that the original evidence cannot be verified; it never
silently truncates a historical report.

**Original saved operations:** the same service supplies audit events
from the historic `AuditEvents` table in independently paged 100-row
`auditPage` increments. The view shows original Arabic operation,
effective date, UTC execution timestamp, original executor login/full
name snapshots, saved description and reason, not the current operator
or a reconstructed personnel identity. Audit paging retains the
positions of all other independent histories. Exact page echo,
100-row count, source totals and has-next consistency are verified
before rendering. The live authorized session and source-row ownership
are rechecked after every read, with cancellation and stale-response
invalidation on logout, roster refresh and navigation.

New xUnit tests were committed FIRST for month-status evidence,
audit source paging, original executor snapshots, forged totals
and page indexes, role restrictions, old-row rejection and late
response suppression. The original slice-one 101-day test fixture
was updated to include its expected month/status aggregate,
making cross-aggregate consistency independently testable.
Additional fail-closed Python structural negative-path checks run
in both Windows Core and Windows Release, supplementing all
existing native checks.

**Deferred (NOT native parity):** advanced report date/site/status/
movement filters, group reports, original XLSX export and its
progress/audit remain hosted by the original production DesktopHost
until separately migrated and accepted. This slice does NOT change
the 69-route inventory state or switch customer x86/x64 package
entry point to NativeDesktop.

**Required gates before merging this PR:** same final head SHA passes
Windows Core plus Windows Release; real Windows WPF/WebView2/
SQLCipher pre-package E2E, all nine C# Release test shards,
x86 and x64 Portable/Installer builds, all four real package
acceptance jobs and independent SHA-256 audit. Clean-machine
Windows keyboard/DPI 100/125/150% manual acceptance remains a
separate pre-production gate.


## Phase 9 — slice 4: native individual historical date range filter

Follows merged Phase 9 slice 3 (PR #40), adding **from/to inclusive
Gregorian local business dates** to the SAME `screen_025` individual
WPF report. No second report engine, new SQL, migration, write operation,
date rewrite, or production host redirect was introduced.

The RTL view has two explicit `YYYY-MM-DD` fields, an Apply action
and a Clear action. Empty lower/upper bounds are supported. The native
ViewModel rejects invalid/nonexistent Gregorian dates, non-ISO digits
or date notation and inverted ranges **before** contacting the backend.
Draft filters never masquerade as already applied report results:
`AppliedDateRangeLabel` shows ONLY the original returned and verified
date boundaries for the currently displayed history.

Applying a valid range resets **all** separate individual history
pagers to page 1, then requests a fresh original canonical
`PersonnelReportService.ReportAsync` read by immutable `PersonId`.
The original SQLCipher service applies date bounds (inclusive) to
attendance, historic monthly/status totals, movements, audit events
and attendance revisions according to their original effective-date
semantics. The identity-change timeline and effective-dated site
assignment history intentionally remain FULL lifetime context: the
original canonical service does not apply the date filters to those
two record streams, and the native UI states this distinction. WPF never filters only the displayed 100-row
page or recomputes historical values. The adapter verifies live
admin/role/session before/after query and exact original
`dateFrom`/`dateTo` source response echoes, person ID and
all independent pagination. The ViewModel verifies the same echoes,
current selected roster row, month-total consistency and pagination
counts before displaying the result. In-flight older range responses
are cancelled/discarded by generation; logout and route changes
invalidate any remaining response.

Seven test-first xUnit methods (including theory variants) cover valid
inclusive dates, open-ended and one-day ranges, invalid and reversed
dates, reset of every individual pager, clearing the filter to issue a
new real unbounded query, forged server echoes, stale in-flight reads,
role revocation and source-row changes. A separate fail-closed
structural negative-path guard runs in BOTH Windows Core and Release,
in addition to all previously adopted xUnit/SQLCipher/WPF tests.

**Not yet full screen_025 / 69-route native parity:** historical
site/status/movement filters, full multi-person group report,
original XLSX individual/group export and clean-machine WPF
keyboard/DPI acceptance. The packaged customer x86/x64 Portable and
Installer remain the existing complete DesktopHost/WebView2 product.
The operator must use real Windows acceptance (100%/125%/150% DPI)
before any change to the native production entry point.

The branch shall merge into `main` only after both Windows Core
and Windows Release pass at its exact head SHA, including nine
disjoint C# test shards, real Windows WPF/WebView2 + SQLCipher
pre-package E2E, four customer package acceptance jobs and
independent customer artifact SHA-256 audit.


## Phase 9 — slice 5: native movement-type filtering for the same unified report

This increments merged Phase 9 slice 4 (#41) in the existing native
`screen_025` individual historical report; no second SQLCipher query
engine, new database schema, data modification or production host
replacement. Original `PersonnelReportService.ReportAsync` already
supports `movementType`: exact canonical codes **0 = all**,
**1 = internal transfer**, **2 = external transfer**, **3 = separation**,
**4 = return to service**. The existing `PersonnelMovements` filter
`($moveType=0 OR MovementType=$moveType)` applies to the movement
count and rows only. The WPF selector explicitly labels this restriction
as **movement history only**, so attendance totals, monthly statuses,
identity histories, site membership history, revision records and audit
evidence are not incorrectly presented as movement-filtered.

The report ViewModel retains the currently committed inclusive
`dateFrom`/`dateTo` bounds, checks numeric type in the finite 0..4
range, resets only the **movement** page index and re-reads the
canonical encrypted SQLCipher service by immutable `PersonId`.
Clearing the filter performs a new real unfiltered movement read.
Applying new date bounds resets all history page indices but **preserves
the already applied movement type**, avoiding silently broadening the
operator's movement query. A separate source-verified display label
shows the filter actually represented by visible rows.

The authenticated native adapter verifies the exact source-echoed
`movementType` against the request, while continuing to validate
the live authorized admin session before and after the read.
Page/index/count checks, selected original roster-row ownership,
explicit first-person IDs and stale-response cancellation remain
fail-closed. Draft values never masquerade as an applied filter.

Test-first focused xUnit coverage adds valid canonical numeric codes,
invalid code denial before the first SQLCipher read, independent
movement paging, attendance/month integrity, precise result echo,
clearing a movement filter with retained period, preserving movement
filter when applying a new date range, unauthorized or stale
selection prevention and superseded asynchronous result rejection.
A new structural negative-path guard is run by BOTH Windows Core
and Windows Release, in addition to all earlier tests and full
Windows acceptance matrix.

**Remaining report work:** historical site and attendance-status filter
selectors backed by original evidence, full group reporting, grouped/
individual XLSX and separate Windows 100/125/150% physical acceptance.
The WPF pilot remains experimental. Customer x86/x64 Portable and
Installer still build original complete DesktopHost/WebView2; no
69-route parity claim or route matrix state change.

**Merge gate:** latest exact PR SHA must pass Windows Core and
Windows Release, Release nine xUnit test shards, actual Windows
SQLCipher/WPF/WebView2 pre-package E2E, all x86/x64 Portable and
Installer acceptance checks plus the independent four-package
SHA-256 audit. Manual clean-machine acceptance remains independent.


## Phase 9 — slice 6: immutable person site and attendance-status filters

This extends merged slices #41–#43 using the SAME read-only original
`screen_025` historical report and canonical SQLCipher
`PersonnelReportService.ReportAsync`. No schema migration, second
report writer, new route, permissions change, or production host switch.

The native report now has dropdowns for **historic site** and
**historic attendance status**, as well as Apply/Clear. The choices are
issued by the original source, exclusively for immutable `PersonId`,
and contain stable `SiteId` / `StatusId` keys with a remembered
display-name snapshot. No names are used as identity. The source looks
at the FULL lifetime of original attendance, assignments, movement
and attendance-correction evidence, independently of date/site/status
filters and 100-row pagination. Site choices also include locations
present only in movement source/destination records; status choices
include before/after correction snapshots. This avoids losing a
legitimate archived choice when filtering to a period with zero
matching attendance.

Each selector is bounded to at most 500 distinct IDs, and the canonical
service rejects requests that would require truncation instead of
silently concealing historic options. The native adapter requires
all original arrays and their PersonId scope, validates unique
nonempty IDs and bounded historical labels, matches the original
source echoes of both requested filters, and re-verifies current
manager/admin authorization before and after the canonical read.
The VM additionally checks that the requested IDs belong to the
supplied person-scoped lists, prevents stale/forged replies and resets
attendance, movement and correction pagers on filter changes.

The **site** predicate applies to historical attendance, movements
and attendance revisions. The **status** predicate applies to
attendance and attendance revisions, but **not** to movements.
Source status/monthly totals naturally follow the attendance filters.
Identity history, site membership history and the audit trail remain
unaltered by the site/status selectors, in accordance with original
service semantics. Date and movement-type filters remain active when
site/status filters are applied or cleared.

C# xUnit tests were committed before implementation for accepted
canonical IDs, unknown/poisoned IDs, clearing to a real unfiltered
service read, preserving dates and movement type, independent
pagination, stale in-flight replies, forged response echo, duplicate
source choices, live-role denial and original roster selection.
A separate fail-closed source-contract guard runs in **both** Windows
Core and Windows Release, before any customer packaging.

**Still remaining:** full group report WPF flows, individual/group
XLSX exports, route-by-route native functional acceptance and actual
clean Windows machine (100/125/150% DPI, keyboard, RTL) acceptance.
The four current customer packages remain the complete original
DesktopHost/WebView2 production app; native WPF remains a pilot until
all 69-route parity and independent manual acceptance are proved.
The branch merges only after both current-head Windows pipelines,
nine distinct Release test shards, real E2E, x86/x64 Portable+Installer
acceptance and independent four-package SHA-256 audit pass.


## Phase 9 — slice 7: read-only native WPF group history (screen_025)

This slice adds the **first actual native WPF group report** to the existing
administration register, alongside the previously merged native individual
report. Both use the **same original** `PersonnelReportService.ReportAsync`
on encrypted local SQLCipher. No new reporting SQL, persistence table,
database migration, external service, write action, file export, or new
route is introduced.

- The user opens **التقرير الجماعي** from the authenticated, authorized
  administration roster and explicitly multi-selects 1–100 individuals
  from the **current loaded roster page**. Selecting nothing never sends
  a request. A person is identified only by immutable `PersonId`,
  never the mutable name, service number or row number. Over-100 roster
  pages, malformed/duplicate IDs, unknown references and reloaded roster
  objects fail closed. Cross-page selections are intentionally deferred.
- `NativePersonnelGroupReportViewModel` owns selection, cancellable
  in-flight reads, inclusive ISO date range, bounded 0–4 movement
  filter and canonical daily status paging of 100 source rows. It
  resets the daily page on new group/filters, ignores late responses,
  wipes all sensitive rows when closed, and denies reads after session
  replacement, role revocation, a roster reload or leaving the
  administration route.
- The native SQLCipher adapter validates the live administrator session
  **before and after** calling the original `ReportAsync` with an exact
  `personIds` array. It verifies the canonical `mode=group`,
  selected PersonId order/cardinality, date/movement/page/filter echoes,
  count bounds, per-person and group attendance/movement totals and
  status totals; no current-roster summary can masquerade as historic
  evidence.
- The Arabic RTL WPF window displays the exact source person summaries,
  historical attendance and movement totals, original saved status
  totals, and paged daily status snapshots with both count and
  distinct-person count. No 100-row screen page is used to recalculate
  lifetime or period totals.
- C# xUnit tests were committed **before** implementation for explicit
  selection, rejected forged/stale/unknown identities, malformed dates,
  changing filters, 100-row summary paging, cancellation/revocation and
  group total integrity. Both Windows Core and Windows Release execute
  a negative-path group-source guard before C# build and test.

**Deliberately incomplete:** native individual/group Excel export;
cross-page group selection beyond the current 100-person roster page;
site/status group filter selectors; full 69-route native functional
parity; Windows clean-machine, DPI 100/125/150%, Arabic keyboard
and offline installed-app UAT. The existing shipped x86/x64 Portable
and Installer packages continue to include the complete original
DesktopHost/WebView2; no cutover to experimental WPF is authorized.

**Merge gate:** both Core and Release must pass at identical head SHA;
Release nine xUnit shards, Windows WPF/WebView2/SQLCipher E2E, original
four Windows x86/x64 Portable/Installer packages and their four independent
acceptance jobs, and final SHA-256 provenance audit must all succeed.
The manual clean-machine evidence gate remains separate and is never
misrepresented as a passed CI test.


## Phase 9 — slice 8 (#46): canonical group-history Excel export for WPF

This slice is explicitly **group Excel only**. The existing
`MonthlyExcelExportService` produces a fundamentally different monthly
roster and is not repurposed as a historical individual or group report.
Instead, `PersonnelGroupExcelExportService` reads the **same original**
`PersonnelReportService.ReportAsync` in its group mode. The native desktop
adapter verifies the live manager session, immutable selected `PersonId`
array and date/status/site/movement filters. No new SQL report projection,
database schema, attendance mutation, browser-selected output path or
independent business-source cache is introduced.

The operator first runs and validates a WPF group report for the current
selected roster page, then requests a separate Excel preview. Preview is
strictly read-only. Explicit confirmation supplies the same `PersonId`
order, period and filters plus the SHA-256 canonical group summary
fingerprint. The service re-reads every daily status page (100 rows per
canonical page), verifies the same source fingerprint and exact echoes,
bounds the daily report to **20,000** rows and fails rather than silently
truncating beyond that limit. It reconciles the sum of all original daily
counts against the canonical full-period attendance total; subsequent
source drift, invalid/duplicate IDs or expired authorization aborts
export. A fresh preview is mandatory after any unknown export failure;
the UI never auto-retries and cancels on navigation, session or group
selection/filters change.

The genuine offline `.xlsx` workbook has four RTL Arabic worksheets:
**الأفراد** (immutable IDs/current labels and two historical totals),
**الحالات** (group historical status counts), **الملخص اليومي**
(full bounded source-paged daily status/count/distinct-person evidence)
and **حالات الأفراد** (saved per-person historical status breakdowns).
All cells are Office Open XML inline strings, not executable formulas.
The renderer reuses `ExcelReportLayout` and
`ReportWorkbookCommit.VerifyFlushAndMove`, with the existing
`OutputDirectorySettings` local folder policy. The filename includes a
unique generated suffix, no preexisting workbook is overwritten, and
untrusted paths are never accepted from the WPF layer. Temporary partial
files are deleted on failure; interrupted post-commit authorization is
handled as a failed export and deletes this attempt's new file.

The C# test-first suite checks two-step approval, forged previews and
receipts, reordered/stale/duplicate identity selection, role and token
revocation, cancellation and no automatic retries. Another test
inspects a REAL four-worksheet OOXML ZIP, Arabic names, RTL sheet views,
unmodified immutable PersonId, XML safety and absence of any formula
cells. Both Windows Core and Release preflights execute the negative-
mutation guard before C# tests and, in Release, before all four customer
packages.

**Remaining:** individual native historical XLSX; optional historical
site/status group-filter selectors; group selection across multiple
roster pages; physical offline Windows 100/125/150% DPI acceptance and
remaining 69-route parity. The original WebView2 customer host remains
the shipping app. This source branch is safe to merge only after BOTH
exact-head Windows workflows, nine disjoint test shards, prepackage WPF
E2E, x86/x64 Portable and Installer, four package acceptances and
independent SHA-256 audit succeed; the skipped manual clean-machine gate
must never be reported as an automated pass.


## Phase 9 — group selection safety follow-up (before additional filters)

Base: `d9dfdb23e5f40d8fb169d098f67230a082cdd7dc` (merged #46).

A rejected group selection previously invalidated the displayed report and
Excel preview but retained the prior selected rows. A subsequent Run could
therefore read the previously selected individuals rather than requiring
explicit reselection. The fix clears the selection before invalidating all
in-flight results and Excel approval. No database schema, report projection,
role policy, packaging workflow or valid-selection behavior changes.

Regression tests were committed before implementation: invalid replacement
with a duplicate or foreign row after a successful report, and invalid
replacement during a pending report. They assert zero retained selections,
no additional canonical reads, no late report repaint, and successful
recovery by valid explicit reselection. This safety correction is not a
performance optimization; no measured speedup is claimed. Valid requests
retain the original query path; rejected requests must issue zero additional
SQLCipher report calls.

Both Windows workflows on the final PR head, all existing release test and
package gates, and SHA-256 audit remain mandatory before merge. Individual
historical Excel, group site/status selectors, cross-page selection, route
parity and physical Windows acceptance remain unfinished.


## Phase 9 — individual history Excel, part 1: complete-workbook renderer

Base: `ef7c6fb66e7f97378550b2b1850a3d7691c13422` (merged #47).

This is the pure workbook layer, not a connected WPF export command yet.
It projects the canonical individual report into nine RTL OOXML worksheets:
identity/summary, status totals, monthly totals, attendance, identity history,
movements, revisions, visible audit records and site membership history.
The existing group workbook's package/layout writer is reused without
changing its four sheet projections. All cells remain inline strings;
historical null identities are blank, never replaced by current identity.

Each of the six history arrays must match its canonical count in full,
with an explicit 20,000-row per-history bound and 5,000-row per-summary
bound. The status and monthly counts must both reconcile to attendance.
Missing/oversized tables, malformed fields and invalid XML text fail
before ZIP creation. Raw audit old/new JSON and current custom columns
are not included in this first visible-history projection.

Test-first xUnit cases verify real OOXML, nine RTL sheets, leading-zero
IDs and formula-like names as literal text, null historical identity,
six incomplete histories, missing tables, inconsistent monthly totals
and unsafe characters. Existing group workbook tests remain in place.
No database change, optimization claim or production package switch.
The next part must assemble and validate complete canonical source pages,
verify authorization and source stability, then integrate a separate
operator preview/confirm and atomic local file publication. No UI export
availability or full individual report parity is claimed yet.

Required: both Windows workflows on the exact final PR SHA, all automated
release gates and four-package SHA-256 audit. Physical Windows acceptance
remains separate.


## Phase 9 — individual history Excel, part 2: canonical complete-source reader

Base: `75aae47a17267a386688721c5da4ebd5616b0c57` (merged #48).

The new PersonnelIndividualExcelSource calls the existing
PersonnelReportService.ReportAsync, never an alternative SQL projection.
It requires an explicit immutable PersonId and exact date/site/status/
movement filters. In each request it advances the six history page
indices together, checking all six echoed indices, page size, counts and
has-next flags, even for streams already exhausted. The maximum stream
length determines the number of source calls per sweep. Status/monthly
totals must independently reconcile with the attendance count.

Before and after each original canonical call, a caller-supplied live
authorization callback must succeed; cancellation stops further reads.
The reader assembles the full visible projection and independently
re-reads every page to detect observed drift, including changes with
unchanged totals. SHA-256 covers the complete assembled report, not only
aggregate counts. The two sweeps are not a database transaction and do
not prove snapshot isolation under concurrent changes; confirmation must
re-read the complete source and compare its fingerprint. Raw old/new audit
JSON is excluded from exported evidence. Safety limits: 20,000 rows per
history, 5,000 rows per aggregate, 64 MiB serialized visible page evidence.
Excess or inconsistency is a failure, never silent truncation.

Test-first xUnit cases cover six independent streams with 0/1/2/100/101/
201 rows, exact row ordering, wrong person/filter/page/count/has-next,
partial pages, unchanged-count drift, summary mismatch, revoked
authorization and cancellation. No database schema or canonical SQL
change, no file writes and no UI export button yet. This is a correctness
feature, not a measured performance optimization: two verified sweeps
intentionally cost extra reads. The next slice must wire actual native
authorization, preview/confirm, full fingerprint revalidation and atomic
local workbook publication, then expose the WPF controls and receipts.

Both exact-head Windows workflows and all automated four-package gates
remain mandatory before merge. Physical Windows acceptance is separate.


## Phase 9 — individual history Excel, part 3: preview and safe publication

Base: `e07fdf9ba811dc098f702cca76fa41828f646b68` (merged #49).

The backend PersonnelIndividualExcelExportService now composes the canonical
complete-source reader and nine-sheet workbook. Preview performs authorized
reads and checks the configured local directory without creating a file.
Its approval fingerprint binds the complete report and the resolved folder.
Confirmation rereads all histories, requires the same fingerprint, checks
the local directory policy, generates a unique filename and writes only a
new temporary file. It rechecks the configured folder and authorization
before the existing ReportWorkbookCommit verifies, flushes and publishes
without overwriting. Authorization and cancellation are checked again after
publication. Failure cleanup targets only files created by this operation;
filesystem refusal can prevent cleanup, so it is not a guarantee of erasure.

Four test-first SQLCipher integration tests exercise preview without files,
real nine-sheet publication, identity isolation, changed filters and data,
revocation after publication, preservation of existing exports, cancellation
and invalid approval. No new SQL/schema, production entry point or bridge
action. The native adapter must still supply real role/session checks and
one-use approval, record export audit metadata, and connect WPF preview,
confirmation and receipt. The fingerprint alone is not an authorization
token. The service remains unexposed until those parts are implemented.
Physical Windows acceptance remains pending; no measured speedup claimed.

Both Windows workflows on the exact final PR SHA and four-package acceptance
and SHA-256 audit must succeed before merging.


## Phase 9 — individual history Excel, part 4: native authorization and audit

Base: `1e5e2a46af52a83aa9fa92e4e0e266ee50a32afb` (merged #50).
The native adapter now implements INativeIndividualExcelBackend. Preview
requires the existing SQLCipher manager-session resolver, validates the
canonical identity and filter echoes and issues a random in-memory token
bound to the precise actor/session and immutable request. The approval
expires after two minutes, is consumed under a lock before confirmation,
and is invalidated by a new preview or explicit cancellation. Reuse,
changed scope, expired approvals and concurrent duplicate confirmations
are denied. A failed attempt requires a fresh preview.

The export service accepts a publication audit callback; the native adapter
uses the existing transactional BridgeAuditWriter to record export metadata
without names, session secrets or historical row content. Audit failure
prevents a success receipt and invokes best-effort cleanup of the new
file. This is not a distributed transaction across filesystem and database.
Existing callers of the backend-only service retain their signatures via
the optional callback. No database schema or bridge action changes.

Test-first approval cases cover session/person/filter/token mismatch,
replacement, invalidation, expiry and concurrent single consumption.
The WPF view-model and controls still need to invoke the new backend and
cancel stale requests; no claim of UI availability or physical acceptance.
Both exact-head Windows workflows and all four package acceptance/SHA-256
gates remain mandatory before merge.


### PR #51 corrective architecture follow-up

Both original CI runs (45576044300 Release, 45576044256 Core) failed
the unchanged Phase 3 reader contract on `ExecuteInWriteTransactionAsync(`
inside NativeSqlCipherDashboardReader. The nine Release test shards and
pre-package Windows E2E passed but packaging was correctly skipped.
The audit transaction now belongs to PersonnelIndividualExcelExportService
.ExportAuditedAsync; the native adapter resolves the exact live principal
and delegates to that service. No direct audit/transaction call remains
in the reader. No guard or workflow is weakened. Integration regressions
cover metadata-only audit persistence and changed principal after
publication with cleanup. New full Core and Release evidence is required
on the corrected head; the original green shards are not sufficient.


## Phase 9 — individual history Excel, part 5: native WPF/MVVM workflow

Base: `9503a9547efcb7dc9020d4e2575645d6a037c4a5` (merged #51).

The existing native individual report now attaches an independent
NativeIndividualExcelViewModel when its reader implements the audited
INativeIndividualExcelBackend. A verified current report, manager session
and fully applied filters are required before preview. The RTL panel
displays the identity, six history counts and approved directory; a
separate explicit confirmation sends only the backend-issued one-use
approval token and exact immutable request. No UI file writing or SQL
is introduced. Draft/filter/report changes, paging and closing invalidate
the preview, cancel pending work and clear the sensitive result. The VM
validates the identity and all six counters against the displayed
snapshot, and the receipt against the approved fingerprint, request,
nine-sheet count and configured directory. Uncertain or failed
confirmation never automatically retries.

Five test-first xUnit cases exercise explicit confirmation, context
changes, forged preview/receipt, a late preview after closure, and
failed-confirmation retry prevention. The existing architectural guards
and Windows workflows remain unchanged. This provides the native pilot
UI path; it does not claim full parity for the 69 routes or customer
release readiness. Real Windows manual accessibility/DPI/offline
acceptance and remaining report parity (including legacy custom columns)
still need evidence. No production host switch or database change.
Both exact-head Windows workflows and four-package gates remain required.

## Phase 9 — individual history Excel, part 6: cancellation and late-result isolation

Base: `34674b1de3fe172e11495d9f6ca1f5f3551eb216` (merged #52).

Three test-first xUnit cases cover a pre-cancelled preview, a pre-cancelled
confirmation, and a late export receipt arriving after another report has
been opened. The view model now rejects an already cancelled preview
without opening a panel or calling the backend; an already cancelled
confirmation invalidates its pending approval without invoking the export
backend and requires a fresh preview. The late-receipt case protects the
existing generation guard and ensures a new preview is not overwritten.
The backend remains authoritative for live authorization and cancellation
races during publication. No database, host, workflow, or architectural
guard changes. This is a bounded correctness slice, not completion of
legacy custom-column parity or real Windows manual acceptance. Both exact-
head Windows workflows and automated four-package acceptance and SHA-256
audit must pass before merging.

## Phase 9 — individual history Excel, part 7: applied export scope

Base: `1672bfeb603e65857e81ead2c073e8d4b1ac2318` (merged #53).

Three test-first xUnit regressions cover verified applied date, movement,
site and status filters, explicit unrestricted scope, and removal of stale
scope when the report changes, closes or confirmation consumes the preview.
The native RTL confirmation panel now shows the accepted request's scope
using the verified report's filter option names and shared movement labels.
Unrestricted bounds are explicit; unknown labels fall back to their IDs,
never to an unrestricted label. The display is not derived from draft inputs.
The scope explanation preserves the existing history/filter semantics.
No backend request, authorization, publication, database, host, workflow or
architectural guard changes. Legacy custom-column parity and manual Windows
acceptance remain pending. Require both exact-head Windows workflows and all
four package acceptance/SHA-256 gates before merge.

## Phase 9 — group history: per-person status breakdown parity

Base: `208c2b389abb63c90037983f50dedfd8b5fc6a51` (merged #54).

The existing native group report now exposes the canonical per-person
historical status totals through read-only WPF row details. Selection is
of one displayed report row; it does not alter the selected report group
or execute another query. Counts and saved status names remain original
source values. The VM reconciles individual and group breakdowns for each
exact status ID and historical label pair, rejecting duplicate pairs or
inconsistent distributions even when the grand total agrees. Historical
renames are not collapsed. Three test-first xUnit cases cover immutable
person separation despite shared display numbers, forged distributions,
and duplicate pairs. No SQL, schema, export contract, CI or host changes.
Group historical site/status selectors, cross-page selection, custom-column
parity and manual Windows acceptance remain pending. Both exact-head
Windows workflows and four-package acceptance and SHA-256 gates must pass.

## Phase 9 — group historical site and status filters

Base: `f652f7614ae5cd813bc0c444b1b445a628116717` (merged #55).

The canonical group report exposes bounded historical site/status choices
for the selected immutable PersonIds, independent of date, page and active
filter. It reuses the individual SQL choice templates with parameterized
group IDs; no native SQL, schema or alternate data source is introduced.
The native adapter shares the existing strict selector parser. The WPF
screen first loads the group's report, then offers its historical choices.
Changing a draft invalidates the report and any export preview; a new
explicit run applies the filter IDs to the canonical request. Paging and
Excel carry the same applied IDs. Selection changes reset the choices and
filter drafts. Unknown choices and mismatched returned catalogs fail closed.
The site filter restricts attendance and movements; status restricts
attendance only, matching the original group service.
Three new test-first scenarios cover real SQLCipher lifetime group choices,
filter application/paging/clearing, and selection changes/foreign IDs.
No workflow or host change. No measured speedup is claimed; group catalog
reads add work and must be assessed on real datasets. Cross-page selection,
custom-column parity, and clean-machine manual Windows/DPI acceptance remain
pending. Both exact-head Windows workflows and the four package acceptance
and independent SHA-256 audit must succeed before merge.

### Compatibility correction — Release run 45627366962

The r01-excel lifecycle test failed at R01WireShapeSnapshot.Verify because
unconditional group selector fields changed the frozen legacy bridge shape.
The original two-argument ReportAsync contract now delegates with the new
catalog disabled; only the native WPF adapter explicitly opts in. This also
avoids unnecessary selector queries during legacy group exports and their
paged source reads. The integration regression checks that removing only
the two opted-in fields yields an identical legacy JSON payload. The frozen
wire-shape snapshots, lifecycle assertions, CI and package gates are unchanged.
The correction requires new exact-head Core and Release results before merge.

## Phase 9 — group report current custom-field parity

Base: `5f741b45165723209f7b77611938dcc5d4a1f088` (merged #56).

The canonical group response already contains visible current custom-field
metadata and per-person values. The native adapter now carries these
existing fields without changing the application service, legacy wire
contract, SQL queries or workbook. The ViewModel rejects inconsistent
metadata, duplicate IDs or misaligned per-person field projections.
The native RTL report shows a rank column only from an actual configured
rank field (blank if absent) and current custom fields in selected-row
read-only details. Current values are explicitly distinguished from saved
historical status totals; immutable PersonId and field ID remain the keys.
Three new test-first scenarios cover reused displayed personnel numbers,
missing values and invalid field mappings/metadata. No schema, host or CI
changes. Custom-field workbook parity and cross-page group selection
remain pending, as does manual clean-machine Windows acceptance.
Require both exact-head Windows workflows, four package acceptances and
independent SHA-256 audit before merge.

## Phase 9 — group XLSX current custom columns

Base: `ee48d405ac988ab3826dc5ac461dc710440ec55f` (merged #57).

The existing four-sheet native group workbook appends the canonical visible
current custom fields to its persons sheet in metadata order. Captions
explicitly identify current values; absent values remain blank. Immutable
field IDs map cells, and duplicate metadata, unknown IDs, malformed values,
and unsafe XML text fail closed before ZIP creation. The group export
fingerprint now includes custom column metadata as well as the existing
per-person values; changes during approval or paging abort export. The
preview verifies the projection before approval and explains current values.
Five new test-first scenarios cover actual OOXML, safe literal formula-like
text, malformed projections and metadata/value fingerprint changes.
No canonical SQL, legacy response shape, workbook sheet count, database
schema, host or CI changes. Existing fixed columns retain their order.
Individual workbook custom-column parity, cross-page group selection and
manual Windows acceptance remain pending. Both exact-head workflows and
all four package acceptance and independent SHA-256 gates must pass.

## Phase 9 — individual XLSX current custom-column parity

Base: `9a4eacbb1c4de5aff5fb427e47565cf32a0e480f` (merged #58).

The individual export now retains canonical current custom-column metadata
in its verified source header. Both complete source sweeps compare that
metadata and existing current values, and the approval fingerprint covers
both. The individual identity worksheet appends current values in canonical
metadata order through the same validated projection used by group Excel.
The other eight sheets and existing fixed columns are unchanged; current
values are never substituted for historical records. Unknown field IDs,
malformed metadata and unsafe values are rejected before workbook creation.
Three new test scenarios cover literal OOXML cells, unknown IDs and
metadata drift between source sweeps. No new SQL, schema, wire contract,
workbook sheet count, host or CI changes. Cross-page group selection and
manual clean-machine Windows acceptance remain pending. Both exact-head
Windows workflows, four package acceptances and SHA-256 audit must pass.

## Phase 9 — multi-page group selection

Base: `190a5323d4dc21abe0bab2301bf8c1f72ac2f822` (merged #59).

The native group picker reads additional pages through the existing authorized
personnel directory reader using the original site, search and organizational
status. Parent directory refresh, session replacement or an invalid page
closes the picker. The explicit selection basket accepts only verified row
references, deduplicates immutable PersonIds, preserves selection order and
limits the entire group to 100. Page highlighting alone never adds people.
Changing the basket or paging revokes prior report and Excel approval.
Observed roster total changes or incomplete pages fail closed; this is not a
transactional snapshot of concurrent roster changes. No new SQL, schema,
legacy wire response, packaging or workflow changes. Four test-first cases
and strengthened existing static guards cover multi-page selection, removal,
forged rows, limits and revoked/late results. Manual Windows acceptance is
still pending. Both exact-head Windows workflows and all four package gates
must pass before merge. Next: daily attendance mutations and monthly parity.

## Phase 10 — daily attendance reviewed-scope isolation

Base: `1eab3e4ceddf41f6acf3bde60eeb1140c6b834b6` (group selection #60).

The existing native daily single-person and bulk status changes already use
the canonical reviewed attendance pipeline. This slice freezes the parent
roster filters, search, pagination and manual refresh during a review,
including an uncertain commit, rather than introducing a second writer.
Only a verified successful receipt triggers the internal refresh; the
receipt remains visible until the operator closes it. Logout and changed
session still clear sensitive state. Three test-first scenarios cover
scope freeze, verified receipt refresh and uncertain-response replay using
the same operation ID. The existing fatal static guard is strengthened.
No SQL, schema, application service, host or packaging workflow changes.
Remaining: verify native closed-day exception and initial/revision parity,
monthly lifecycle controls, and manual Windows acceptance. Both exact-head
Windows workflows and all four package gates are required before merge.

## Phase 10 — initial versus revised daily attendance

Base: `7e536647549031c275462d40a5b8435c85966766` (merged #61).

The native daily roster now carries the canonical null saved status and
transfer-day flag; initial attendance is not inferred from an Arabic label.
Only homogeneous non-transfer selections enter the existing reviewed
pipeline. Initial preview uses mode initial and SubmitAttendance; revisions
retain mode revise and ReviseTodayAttendance. Preview validates the mode
and previous revision/status; the commit response must match the operation
mode. No automatic split, fallback from initial to revision, or new writer.
The native dialog labels the actual operation. Three new regression cases
and strengthened existing fatal guards protect initial submit, mixed-group
rejection and incorrect preview mode/previous status. Existing revision
entry points remain compatible. Both exact-head Windows workflows and four
package acceptance/SHA-256 gates are required before merge.
Closed-day and monthly lifecycle parity and manual native Windows acceptance
remain pending. No database, SQL, legacy response or packaging changes.

## Phase 10 — single closed-day correction, review foundation

Base: `566bdf3ed1d73ab6ef369fee4a2694f036c72da1` (merged #62).

The native presentation now contains a typed single-day correction review
state and an explicit adapter to the existing ClosedDayCorrectionService.
Only an authorized administration principal and the exact current historical
cell with saved attendance can initiate this review. A 10–400 character
reason, matched preview, explicit confirm and stable operation ID are
required. The canonical service retains authority for the enabled policy,
closed day, historical assignment, revision and audit/idempotency checks.
The adapter checks live principal and action permission before and after
requests and rejects range-shaped previews. Four new xUnit regressions and
stronger existing preflight guards cover role, context, preview identity,
reason, receipt and uncertain-response replay. No SQL, schema, policy switch,
legacy wire contract or release workflow change.

This is the foundation only: no correction button or monthly-page lifecycle
binding is exposed yet. Next: wire the monthly view, active status catalogue,
session/navigation invalidation and receipt refresh, including late-response
and unverified-intent safeguards, before enabling the workflow. Historical
range and monthly lifecycle parity remain separate. Both exact-head Windows
workflows and four-package acceptance/SHA-256 gates must pass; manual Windows
acceptance is still pending.

## Phase 10 — single closed-day correction in native monthly WPF

Base: `6193e13669669ffa59818f39d5b27f651bedc9e2` (merged #63).

The selected authenticated historical cell now opens the guarded single-day
review using the original active status catalogue and correction service.
The WPF detail view shows the reason, canonical before/after preview and
explicit confirmation. The parent period/site/search/page and navigation
remain frozen during review, including an uncertain commit. The same
preview token and operation ID are retained for explicit replay; closing a
verified receipt refreshes the current archive scope. Logout/session reset
revokes local review state and late status results. The canonical service
still decides whether the policy is enabled and the day is actually closed;
visibility of the candidate button is not authorization to write.
Two new monthly integration regressions and strengthened static preflight.
No SQL, schema, canonical policy, legacy response or packaging changes.
Historical range correction and monthly lifecycle parity remain pending,
as does manual acceptance on clean Windows. Both exact-head workflows and
all four package acceptance/SHA-256 gates must pass before merge.

## Phase 10 — historical range atomicity prerequisite

Base: `218dcbb28e6063648392d2ec67fe790b8e3d3ce4` (merged #64).

Before exposing historical range correction in native WPF, inspection found
that the original ClosedDayCorrectionService consumed its token and wrote
individual days before validating subsequent days. ExecuteInWriteTransactionAsync
commits a normally returned BridgeResponse, even an error response, so a late
stale day could commit preceding days while reporting failure. This slice
validates every sealed day within the same write transaction before token
consumption and any mutation. It checks chronological uniqueness, bounds,
revision/existence, assignment/site and status snapshots. The subsequent
mutation loop uses the verified states; concurrency write failures still
throw and roll back. No changes to the original allowed range, roles,
policy, SQL statements, schema, wire format, legacy UI or package workflow.
Two SQLCipher integration cases exercise a changed final-day revision or
status snapshot, proving the expected rejection without earlier inserts,
audit events, receipts or consumed token, followed by fresh successful
preview/commit. The existing fatal Windows preflight protects validation
ordering. These tests require CI confirmation; native range UI and monthly
lifecycle integration remain next, after the prerequisite passes.
Manual Windows acceptance is still pending. Both exact-head workflows and
all four package acceptance/SHA-256 checks are mandatory before merge.

## Phase 10 — native historical range contract and canonical adapter

Base: `9852c8bf87256e93ee3f64dbd11d8de8ad5feb36` (merged #65).

Add a distinct typed native historical range boundary for the existing
ClosedDayCorrectionService range mode, preserving the original inclusive
62-day limit, allowed end date (today), and canonical role/transaction rules.
The native request requires a clear reason; the preview validates person,
range, target status, reason, ordered unique actual changed days, previous
revision/existence, historical assignment/site and revision checksum. Days
omitted by the canonical service remain omitted, not treated as writes.
The original range receipt carries the start date and the final changed
day's revision (including revision 1 for a newly prepared day), not the
number of changed days. The adapter validates that exact receipt and passes
only the original token and operation ID to the canonical writer.
Four test-first contract regressions and strengthened existing fatal guards.
No SQL, schema, canonical service, legacy response or workflow changes.
This slice does not expose the range operation to the WPF page yet: the
next slice wires reviewed period selection, per-day preview, same-intent
retry, session revocation and refresh. Manual Windows acceptance remains
pending; both exact-head workflows and all four package gates are required.

## Phase 10 — native historical range review UI

Base `e4498fb7fcae7c77be7137595e3b159e4b4ffce3` (merged #68).
Connect the existing range contract and canonical adapter to the monthly cell details panel. The distinct period review supports 1–62 days up to today, including unprepared days when the canonical service permits them. Immutable PersonId and live authenticated identity anchor the operation; historical name/number changes across dates are allowed and canonical preview identity is displayed. Preview lists only eligible changed days with dates, historical sites, before/after status and omitted-day count. Explicit confirmation, same-operation retry on uncertain outcome, cancellation/late-response isolation, mutual exclusion with single-day correction, frozen scope/navigation and one refresh after verified receipt. No separate database writer, policy/schema change, legacy UI change or package workflow change. Four lifecycle tests plus one monthly integration test and strengthened fatal static checks. Default development build must pass both workflows, real x86 Portable acceptance and independent SHA; full four-package acceptance and physical Windows UAT remain required for final release.

## Phase 10 — administrative seven-day missing-attendance catch-up foundation

Base `c9240727f71cfbffc84584a1cf428b6ec8d2567c` (merged #69). Verified the historical range missing-record sentinel against the actual SQL projection: `__UNPREPARED__`.
The original administration settings expose a separate catch-up command for one of the seven previous local dates. It is distinct from per-person correction and daily submission; it considers all eligible historical assignments and must never overwrite committed attendance. This slice adds typed request, preview and receipt validation plus an explicit native adapter to the existing AdministrativeAttendanceCatchUpService. Both manifest actions require the actual authenticated administration identity and session revocation checks before and after the service call. The request requires a trimmed 10–400 character reason. The preview must echo date/reason, exact token and fingerprint, eligible and pending counts, explicit confirmation. Commit submits only approved token and stable operation ID; receipt must match date and pending count, with 0–pending actual applied records and canonical summary. Preserve canonical exact idempotency replay after date expiry; no local policy substitute or database writer. Four unit regressions and extended existing real SQLCipher preview/receipt/replay assertions, plus fatal static guard. No UI entry point yet: next wire an independently guarded review and authorized administration/settings control, including all-sites scope warning and session/uncertain-receipt handling. No new schema, dependencies, workflow or release distribution changes. Both development workflows and real x86 Portable acceptance/SHA remain required. Full release and physical Windows acceptance are not established.

## Phase 10 — administrative catch-up native review and settings entry

Base `18dd7285db216a8b35cafa18465854d69409af63` (merged #70). Enable the original administrative seven-day catch-up in the native settings page with an explicit all-sites scope notice, date and reason, authoritative pending/eligible preview, separate confirmation and actual applied count/summary. The same approved operation ID is retained for uncertain receipts; logout/session changes clear and cancel the review; navigation is blocked until it closes. Only real administration roles may open the review; the adapter still revalidates manifest authorization and canonical SQLCipher service responses. Other settings remain disabled. Refresh dashboard on return so prior counters are not silently reused. Four unit regressions and fatal static checks, no schema, service, dependency or CI changes. Native real-machine acceptance and full four-package release remain outstanding.

## Phase 10 — explicit closed-day correction permission review foundation

Base `062ee00730754e0ab0f86e1ce45fbccc6ba950b8` (merged #71). The original administrator settings include a separate enable/disable action for exceptional correction of closed days. Add a typed native setting request and local two-step intent review, not a server preview. Preserve optional trimmed reason (when nonempty, 10–400 characters), canonical manifest authorization, explicit target and operation ID, verified boolean receipt, frozen uncertain intent and exact retry, cancellation and session isolation. The adapter calls the existing ClosedDayCorrectionService.SetPolicyAsync only after explicit confirmation, with real principal and revocation checks; the existing audit and SQLCipher receipt remain authoritative. A receipt describes the last confirmed operation, not proof of current setting state. Four unit regressions plus strengthened real SQLCipher replay receipt test and fatal static guard. No automatic policy change, new SQL, schema, dependencies or CI change. No UI entry yet; next bind enable/disable controls and keep policy review mutually exclusive with catch-up, navigation and logout safeguards. Development Core/Release and x86 Portable acceptance remain required; full release and physical Windows acceptance remain outstanding.

## Phase 10 — closed-day policy controls in native settings

Base `c5be8ce595f98f1c1b120732029646d796cb7c56` (merged #72). Connect explicit enable and disable commands to the existing reviewed policy intent and canonical authorized adapter. Show optional reason, explicit local review and confirmation, actual receipt for the last confirmed operation (not a live policy status), and exact-intent retry when outcome is uncertain. Prevent opening either settings review while the other is open; block navigation out of settings while a review remains open; clear both on logout/session revocation. Two new settings integration unit regressions and strengthened fatal contract guard. No automatic change to the setting, no additional database writer, schema, dependencies or CI change. Other settings remain pending. Require green exact-head development Core and Release, actual x86 Portable acceptance and independent SHA256; full four-package and physical Windows acceptance remain separate.

## Phase 10 — distinguish live current month from explicit current-month archive

Base `3835630104a41ab7f49ef971ce041a620ff124a0` (merged #73). The original monthly UI has distinct live-current and explicitly selected archive modes, even for the same current month. The canonical SQL query excludes externally moved/separated personnel only in live-current mode. Native WPF previously inferred archive mode solely from year/month, losing access to the same-month historical population. This slice adds an immutable explicit archive request flag, separate current-live/current-archive commands and visible mode label; selecting other catalogue periods is archive mode, and returning to live month is explicit. Preserve selected site/search, reset page, invalidate prior reads/overlays, reject stale session, freeze during correction and active Excel export. Existing historical export semantics remain unchanged (canonical export always uses archive scope). Two new unit regressions and strengthened mandatory static guard. No SQL, schema, dependency, service or CI changes. Phase 10 still requires review and successful CI before closure; do not start Phase 11 without notifying the operator. Full customer release remains gated separately.

## Phase 10 — preserve historical monthly cell color and movement annotation

Base `1ecbbc9e43ae05856511ab95fda7913a761c0dd8` (merged #74). During final monthly parity review, the native grid was found to discard historical color snapshots and the canonical movement kind. Keep the original SQLCipher grid response; preserve valid opaque RGB status colors with contrast-aware foreground, expose return/internal transfer/external transfer/separation markers from the explicit canonical movementKind only, retain description and detail click, and leave unrecorded cells empty. Do not use today's mutable status catalogue or infer movement from labels. Reject invalid color as neutral display. Test-first theory cases and a grid projection regression, strengthened existing fatal preflight guard. No write path, schema, services, dependency or package workflow changes. Development acceptance remains required on the exact head. Phase 10 closure must be reported to the operator before Phase 11 starts; full parity and physical Windows acceptance remain separate final gates.

## Phase 10 — direct historical person/period correction foundation

Base `64baaa2c4a8ed947c9a03002b4b8e5282c5bc1fe` (merged #75). Legacy administration supports direct name/service-number lookup and reading an inclusive period before historical correction. Native correction previously required a monthly grid cell. Add a bounded historical person search (up to 50 canonical candidates, including archived persons), a typed complete 1–62-day read-only period projection from the existing individual report service and strict identity/date/filter/count/revision/duplicate validation. A missing saved record is explicitly displayed as absence of evidence, not eligibility for mutation. Extend the same existing reviewed range operation with a separate reference-bound period context; preserve existing monthly-cell entry, freeze read dates for the new context, reject stale or foreign evidence, keep explicit canonical preview, confirmation and exact operation replay. Test-first coverage for search/request/evidence and context-bound confirmation; strengthen mandatory static guard. No new SQL, writer, schema, dependency, workflow or policy change. UI search/results and settings entry are the next slice; Phase 10 is not yet closed. Full parity, physical Windows acceptance and four customer packages remain final gates. Stop before Phase 11 and notify the operator.

## Phase 10 — direct historical search and period review lifecycle

Base `028169204ba624acb191330752608d3b295d9689` (merged #76). Add a native read-only review view model for the already-authorized canonical historical reader. Require a live administrative identity, explicit search of 1–100 trimmed characters, at most 50 distinct valid candidates, reference-bound selection, strict ISO dates and a complete 1–62-day evidence response. Invalidate evidence on search, candidate or date edits; reject stale, malformed or mismatched responses; clear and cancel on session teardown. Missing attendance remains evidence absence, not authorization to correct. Test-first lifecycle coverage and stronger mandatory static guard. No additional writer, SQL schema, dependency, authorization policy or CI workflow changes. This is an intermediate presentation slice: settings entry, WPF search/results controls, mutually exclusive review coordination, and connection to the existing range-review confirmation remain to be completed in the next slice. Require exact-head Windows Core and exhaustive Release, real development x86 Portable acceptance and independent SHA-256. Do not start Phase 11 before Phase 10 closure is reported. Four final customer packages and physical Windows acceptance remain separate final gates.

## Phase 10 — direct historical correction in native WPF settings

Base `9c64ccb8eec06a2f661fdc404158d08fa999e058` (merged #77). Connect the canonical historical reader, correction catalogue and existing range operation to the authenticated native settings page. Add explicit name/service-number search, archived-person candidates, inclusive 1–62 day evidence table, frozen selected identity and dates during correction, status and mandatory reason, canonical per-day preview and distinct confirmation. Missing saved records are not eligibility. Prevent concurrent catch-up, policy and historical reviews; preserve existing shell navigation freeze and clear both reviews on logout or session revocation. Keep uncertain commits locked for exact-operation retry; invalidate old evidence and reread only after a verified receipt when closing correction. Test-first settings integration coverage and strengthened fatal static guard. No duplicate SQL writer, schema, dependency, role policy or CI workflow change. Require exact-head Windows Core and exhaustive Release, real development x86 Portable acceptance and independent SHA-256. Review remaining Phase 10 parity and notify the operator before starting Phase 11. Final four customer packages and physical Windows acceptance remain distinct final gates.

## Phase 10 — direct historical evidence freshness before correction

Base `9634c8217abadd93115a0a8b90027095d490ed1c` (merged #78). Final parity/safety review identified that a direct historical period read and the later canonical correction preview can observe different saved attendance revisions. Compare the saved-record presence and previous revision of each actually proposed day with the exact read evidence. Do not infer eligibility for omitted or missing days, and do not alter the monthly-cell entry or canonical authorization, transaction, token or idempotency rules. A mismatch discards the preview, blocks confirmation and further preview of that stale evidence, and asks the operator to close the review to reread the period; old evidence is invalidated before reload. Exact successful receipt refresh and uncertain-operation retry remain unchanged. Two theory cases and one settings integration regression, stronger mandatory static guard. No new database writer, schema, dependency or CI workflow change. Require exact-head Windows Core, exhaustive Release, real development x86 Portable acceptance and independent SHA-256. Phase 10 closure remains subject to parity review; report to operator before Phase 11. Four final customer packages and physical Windows acceptance remain distinct final gates.

## Phase 10 — direct single saved closed-day correction

Base `909c60d1f97f7ca13d47fcf70c9aef34d3e8ece6` (merged #79). Comparing the original `admin-settings.js` closedCorrection screen found a distinct direct single-day preview/commit action in addition to the historical range operation. Restore that action in native settings for exactly one past date with a saved record, using the existing NativeClosedDayCorrectionReview and canonical single-day service, not the range writer. Bind the exact period evidence and live identity, verify canonical preview request, saved revision, historical site and status, display canonical name/number and before/after state, require explicit confirmation and retain same-operation replay. Missing records and today cannot enter single-day correction; the original service still enforces policy, closed-day and movement eligibility. Freeze the read context, prevent overlapping range/catch-up/policy reviews and navigation, clear on logout, and invalidate/reload after verified receipt or stale-preview rejection. Three test cases and strengthened fatal static guard. Existing monthly cell path, SQL schema, dependencies, authorization policy and CI workflows unchanged. Require exact-head Windows Core and exhaustive Release, development x86 Portable acceptance and independent SHA-256. Administrative navigation parity and physical native acceptance remain to be reviewed; no Phase 11 until operator notification. Final four customer packages remain a separate gate.

## Phase 10 — administrative navigation to historical correction

Base `8e41af0bbdc28842ea567ecdf79af68fcaec082b` (merged #80). The original administration toolbar includes direct "تعديل تمام سابق". Restore an equivalent entry in native administration, routed through the shell's existing navigation and the same settings historical review, not a second correction screen or writer. Require the live authorized administration role, current administration page, connected historical services, no open personnel review or unresolved identity commit, and existing shell navigation guards. Requery on review, page and authentication changes; deny supervisors and unauthenticated sessions. Historical review still freezes navigation, clears on logout, and uses exact evidence and separate single-day/range confirmation. Test-first coverage for both administration roles and supervisor denial, logout, profile and group selection protection. Existing mandatory static guard strengthened. No SQL, schema, dependencies, role policy, legacy UI or CI workflow changes. Both exact-head Windows workflows, real x86 development Portable acceptance and independent SHA-256 required before merge. This addresses the identified administrative entry-point gap; manual native Windows parity/visual acceptance and final four-package release remain outstanding. Report Phase 10 status to operator before starting Phase 11.

## Phase 11 — audit log read foundation (screen_050)

Base `30a7f29bf400539a41e3027cec7d6f66f9a5e1c0` (merged #81). Operator approved continuation from Phase 10. Start with the canonical UserAuditService read path, matching the original Phase 11 audit-history acceptance suite and action manifest. The native audit filter supports general search, actor, target, operation, inclusive UTC date filters, and explicit hidden-entry visibility. Preserve original role policy: GA/OA/Supervisor may read visible entries; only GA/OA can include tombstoned entries. Use the existing AuditOverlayService with the verified durable principal before and after query; no new SQL, no overlay writes, no replacement evidence. Preserve canonical actor snapshot, visible/raw descriptions, operation, target, timestamps, outcome, hash and overlay version. Enforce fixed 50-row pages, bounded requests, echoed page/count, sequence, uniqueness, total and hidden-row validation; inconsistent concurrent counts fail closed rather than silently display partial results. Test-first six cases (including three role cases); strengthen the existing mandatory Windows monthly/audit contract guard. No schema, dependency, policy, workflow or legacy UI changes. This is the typed read adapter only; next wire authenticated read-only list, search/filter/paging state and WPF navigation, then entry details/hash-chain and overlay history, then separately authorized preview/confirmation for presentation edits and hiding, plus remaining original account-management operations. No change to 69-route migration matrix until full parity and physical acceptance. Both exact-head Windows workflows, exhaustive tests, development x86 Portable acceptance and independent SHA256 required before merge; four final packages and manual Windows acceptance remain separate.

## Phase 11 — native audit list, explicit filters and navigation (screen_050)

Base `0706f0a5318a0aa4e2e970e4726fbe6804a32da9` (merged #82). Add a seventh native pilot navigation section for the original audit list; existing six section identities and numeric values remain unchanged. Authenticated GA/OA/Supervisor may read visible entries; only the two administration roles can opt in to hidden entries. Bind the existing INativeAuditReader, no independent SQL or writer. Provide RTL read-only WPF table, canonical sequence, operation, actor snapshot, target, visible description, execution timestamp, outcome and hidden marker; search by term, actor, target, operation and UTC date bounds. Draft changes cancel reads and invalidate rows; explicit search resets to page one, paging uses validated 50-row canonical pages, malformed responses fail closed, and late responses cannot repaint after filter, session or navigation changes. Clear audit rows and filters on leaving page, logout or revoked session. The audit shortcut respects existing shell navigation guards and does not leave an open personnel review. Test-first five list cases and two shell navigation cases; extend the existing mandatory guard. No SQL, mutation, schema, dependency, authorization, CI workflow or legacy route changes. The 69-route matrix remains unchanged pending full parity. Next: read-only entry detail and verified hash-chain evidence, then authorized overlay history and separate edit/hide confirmation. Require exact-head Windows Core and exhaustive Release, x86 development Portable acceptance and independent SHA-256 before merge; four final packages and manual acceptance remain separate.

## Phase 11 — canonical audit entry details (screen_050)

Base `f8198f7dbf3576519830c049b9be61281bd08836` (merged #83). Add a typed read-only detail contract over the existing AuditOverlayService.GetAuditEntryDetailsAsync. Verify the durable session before and after reading, reject hidden entries for supervisors even if the list row was formerly visible, validate contiguous overlay revisions and exact selected row identity, immutable event hash, operation, target, original description, reason, timestamps and presentation revision. Do not expose full overlay history yet. Preserve canonical before/after JSON, actor and target identifiers, correlation ID, current/prior hashes (including GENESIS), and the canonical chainValid result; false is explicitly a warning, never reported as successful verification. Require the reference-bound current row; discard stale detail results after filter edits, paging, close, navigation or session change. Show an RTL read-only detail panel without changing the parent list, with explicit close. Test-first five cases and stronger mandatory Windows guard. No writes, new SQL, schema, dependency, authorization policy, CI workflow or legacy route changes. Next: separately authorized overlay history, reviewed edit and hide operations and remaining account management. Both exact-head Windows workflows, exhaustive tests, development x86 Portable acceptance and independent SHA256 required before merge. Physical Windows parity, full migration matrix and four final customer packages remain separate gates.

## Phase 11 — reviewed visible audit description edit (screen_051)

Base `61a899dc1e6feab10fd61e1818a6421ccb3ca3dc` (merged #84). Restore authorized visible-description editing from the exact current audit detail. GA/OA only; supervisor denied. In this slice only visible entries with a valid canonical chain result are editable; hiding and hidden-entry history are separate slices. Require changed trimmed description (up to 2000 chars), mandatory trimmed reason (up to 400 chars), local explicit preview of exact before/after evidence, then distinct confirmation. The original service has no preview endpoint; canonical expected overlay version is checked in its transaction. Invoke AuditOverlayService.UpdateAuditPresentationAsync with the original version and frozen operation ID; no duplicate SQL or audit writer. Verify target ID, distinct immutable meta-audit ID, exact before/after states, next version and rawEvidenceUntouched receipt. On ambiguous response freeze intent and retry only the same operation; definitive matching stale-version response requires reload. Block navigation, filter edits and detail closure during review; clear session-local state on teardown and reload list after verified receipt or stale rejection. Five test-first cases including page integration and strengthened mandatory guard. No schema, dependency, role policy, legacy or CI workflow change. Next: separately reviewed hide action and authorized presentation history, then account management. Both exact-head Windows workflows, all test shards, real x86 development Portable acceptance and independent SHA256 required before merge. Four final customer packages and physical native acceptance remain separate.

## Phase 11 — reviewed audit entry hiding (screen_052)

Base `7941d610a318489b70876236c95714aa11562ba5` (merged #85). Restore the distinct authorized hide action using the existing shared native overlay review rather than duplicate state or database writers. GA/OA only, exact current visible row with verified canonical chain and expected overlay revision. Require a reason and explicit local preview then confirmation; the description cannot be edited during hide. Invoke the canonical AuditOverlayService.DeleteAuditPresentationAsync with the same frozen operation ID and expected revision, omitting correctedDescription; verify exact before and after state, unchanged description, next revision, tombstone flag, distinct meta-audit receipt and rawEvidenceUntouched. Preserve immutable AuditEvents. Prevent overlapping edits, navigation, filter changes and closing during unverified commits; retry only the exact original operation, clear on session teardown, reload after verified success or definitive stale rejection. Three added regression tests and stronger mandatory guard. No schema, dependency, SQL, authorization policy, legacy or CI workflow changes. Next: dedicated authorized overlay history (screen_053) with original and before/after states, then account management and full parity review. Both exact-head Windows workflows, exhaustive test shards, real development x86 Portable acceptance and independent SHA256 required before merge. Four final customer packages and physical acceptance remain separate.

## Phase 11 — native modified and hidden audit history (screen_053)

Base `5462367103393589513136a16c77c94b31d58ae6` (merged #86). Read all immutable presentation overlay versions through canonical AuditOverlayService.QueryAuditPresentationChangesAsync. General and Ordinary Administration only, real session verified before and after query. Global history and exact selected-entry history, 50-row pages, original description, before/after description and visibility, version, operation, editor identity, UTC timestamp and reason. Validate page/count, request scope, unique entry/version keys and exact before/after state shape, including unchanged description on hide. Read-only RTL grid, no writes or duplicate SQL. Cancel and scrub pending history on close, navigation or session teardown; prevent overlapping mutation review and list filter changes. Original endpoint does not supply total/hasNext: a full page permits probing next page, which may be empty; no invented total. Five new regression cases and expanded mandatory guard including XAML parse. No schema, dependency, authorization policy, legacy or CI workflow changes. Next: native account management and permissions, then comprehensive parity review. Both exact-head Windows workflows, exhaustive test shards, real development x86 Portable acceptance and independent SHA256 required before merge. Four final customer packages and physical acceptance remain separate.

## Phase 11.08a — native account list and permission foundation

Base `94153c40b56d71971f26d34a7f74385519904f0c` (merged #87). Add a dedicated eighth native navigation section for user accounts, preserving existing seven enum values and canonical legacy routes. Use UserAccountManagementService.ListAsync and real durable principal checks before/after read. General Administration sees its permitted account list; Ordinary Administration sees supervisors only; Supervisor cannot navigate or query. Validate exact page, total/count, distinct IDs, ordinal indexes, role scope, immutable founder/person linkage, row revisions and exact canModify against policy (including self restriction). Show role, identity, active flag, creator, creation timestamp, allowed creation roles from the central policy and 50-row pagination. Search by name, username or service number. Cancel and scrub stale data on query changes, navigation and logout. No password, hash or credential fields in the read contract. Read-only Arabic WPF grid and scrollable navigation. Six regression cases plus three navigation role cases and mandatory guard. No new SQL, schema, dependency, role policy or workflow changes. Next: 11.08b eligible active-person search and reviewed account creation with PasswordBox, then 11.08c password change and deactivation/reactivation with optimistic revisions, canonical idempotency and session revocation. This is a partial implementation of 11.08, not full native account lifecycle parity. Both exact-head Windows workflows, exhaustive tests, x86 development Portable acceptance and independent SHA256 required before merge; physical parity and four final customer packages remain separate.

## Phase 11.08b — native reviewed account creation

Base `c932b88440c78026373002f2797a61d1b2b34b6c` (merged #88). Reuse the canonical active-person search (activeOnly:true, at most 50 results) and UserAccountManagementService.CreateAsync. Require a reference-bound current active roster selection, stable PersonId, username, role from central authorization policy, explicit non-secret review, and matching passwords validated by PasswordPolicyValidator. General Administration can create Ordinary Administration and Supervisor; Ordinary Administration can create Supervisor only. Never create another founder. Use unbound WPF PasswordBox controls, clear them before awaiting the service, on hiding/unload and on completion; no password fields in the ViewModel or reviewed intent. Pass credentials only to the canonical call and remove password fields from the transient request afterward. Existing canonical service checks active roster eligibility and username/person uniqueness transactionally, performs Argon2id hashing, and appends audit and idempotency receipt. Verify exact target, username and role on response. On ambiguous result preserve the operation ID and non-secret intent, require re-entry of the original password for canonical replay; a changed payload cannot be treated as a success. Block navigation and conflicting queries during review; scrub data on session teardown and reload the list on verified success. Six added regression cases and mandatory guard with XAML parsing. No schema, SQL, dependency, role policy or CI workflow changes. The search candidate revision is displayed as evidence in the typed model; the canonical create service revalidates active eligibility and stable linkage, not a compare-and-swap on the roster revision. Next: 11.08c password change and deactivate/reactivate with optimistic account revisions and session revocation. Physical acceptance and final four customer packages remain separate; require both exact-head Windows workflows, all test shards, development x86 Portable and independent SHA256 before merge.

## Phase 11.08c — reviewed native account lifecycle

Base `29e7f39222693ab4eae3d319a982129f1dfc4e8b` (merged #89). Connect ChangeUserPassword, DeactivateUserAccount and ReactivateUserAccount through canonical UserAccountManagementService; no new SQL, credential storage, schema, dependency or authorization policy. Bind each action to the exact current account row, live principal, expected revision and role, prohibit self mutation, and protect the unique founding administration from activation changes. Change password only for active accounts, using unbound PasswordBox with confirmation and existing password policy; clear controls before awaiting, on hide/unload and completion. Disable active accounts; reactivate inactive linked accounts only after explicit reason (5–400 characters) and canonical active roster/assignment and uniqueness validation. Preview then confirm; canonical services audit changes and revoke prior sessions for password change/deactivation, without restoring revoked sessions on reactivation. Verify exact user ID, next revision and activation state. Freeze the operation ID and intent for retry on ambiguous outcome; a rejection after an uncertain attempt is not proof of no commit (reactivation eligibility can be checked before replay). Review remains locked until a verified receipt or session teardown; after logout review the account and audit history before any new action. Refresh current list after verified success or first canonical rejection. Seven regression cases and mandatory guard, including XAML and password isolation. No changes to CI workflow. 11.09 remains comprehensive audit/account parity and regression review; physical Windows native acceptance, final four customer packages and formal route migration remain separate gates. Require exact-head Core and exhaustive Release, real x86 development Portable and independent SHA256 before merge.

## Phase 11.09 — audit and account parity review

Base `886dcdc30417e4006c4db28df3f6018d4eba9476` (merged #90). Exact-head Core run 45736503607 and Release run 45736503508 succeeded, including nine disjoint test shards, independent TRX evidence, real Windows integration, x64 compilation and development x86 Portable acceptance/hash. This is development evidence, not owner acceptance.

| Legacy route | Native implementation reviewed | Canonical operation |
|---|---|---|
| screen_046 Users | NativeAccountsPageViewModel and accounts grid | ListUserAccounts |
| screen_047 AddUser | NativeAccountCreateReview / PasswordBox | SearchActivePersonsForAccount, CreateUserAccount |
| screen_048 ChangePassword | NativeAccountLifecycleReview | ChangeUserPassword |
| screen_049 DeleteAccount | NativeAccountLifecycleReview | DeactivateUserAccount, ReactivateUserAccount |
| screen_050 AuditLog | NativeAuditPageViewModel list and details | QueryAuditLog, GetAuditEntryDetails |
| screen_051 EditAuditEntry | NativeAuditEditReview | UpdateAuditPresentation |
| screen_052 DeleteAuditEntry | NativeAuditEditReview hide mode | DeleteAuditPresentation |
| screen_053 ModifiedDeletedAuditEntries | NativeAuditHistoryViewModel | QueryAuditPresentationChanges |

Review: role policy remains centralized, exact actor/session and row revision gate reads/writes, active roster eligibility and uniqueness stay canonical, account passwords remain unbound controls, deactivation/password change revoke sessions, audit edits/hides are append-only and require explicit review. Audit history is administrator-only and is read-only. Found and corrected an inherited presentation mismatch: a hidden overlay has a NULL corrected description, so the list, search and mutation before-state formerly lost the latest prior corrected description. Select the latest non-null corrected description independently of the latest visibility/version; original immutable evidence remains unchanged. Use a deterministic audit history tie-breaker. Native detail validates contiguous before/after presentation states and exact final description/version/visibility against the selected row. Added real SQLCipher regression and unit evidence plus mandatory guard. No schema change, no new dependency, no new role or write path. Existing historical immutable audit events are never rewritten.

Limitations: the eight routes have implementation evidence, but the formal SCREEN_MIGRATION_MATRIX remains unchanged pending owner visual/functional acceptance. The native pilot deliberately disallows editing an already hidden entry; the existing authorized legacy service permits a later edit, tested here only for canonical consistency. History pagination uses the original bounded endpoint without total count. The final four release packages and clean-machine/physical Windows acceptance are still separate gates. Do not claim production replacement of WebView2. Require successful exact-head Core and Release before approving this review.

## Phase 12.01 — native settings overview (read-only)

Base `f516289b5d89f6c38f3062f15e0a07dc34473d73` (merged #91, Phase 11 implementation complete). Reuse SettingsReadBackupService.OverviewAsync for all three standard authenticated roles, with exact durable principal checks before and after reading. Display the persisted account identity, role, backup directory and current directory usability, saved daily backup time and enabled flag, retention count, last recorded automatic backup success date/failure and saved theme. Validate exact actor, canonical time/date, retention and theme. Cancel and discard obsolete reads on refresh, navigation and session teardown. No new SQL, storage, configuration writes or scheduler. The enabled flag is a saved setting, not proof that the backup scheduler runs in the native host. Existing historical correction controls are preserved. Seven regression cases and mandatory guard. Native settings overview is a partial slice of screen_054, not formal route acceptance.

Proposed remaining Phase 12 order: 12.02 verified manual backup and destination selection; 12.03 automatic backup settings and reuse of original durable scheduler; 12.04 encrypted backup inspection and restore preview; 12.05 atomic restore and recovery/session lifecycle; 12.06 reset rescue and exclusive General Administration reset; 12.07 program information, appearance and diagnostics; 12.08 parity, regression and clean-machine evidence. Keep canonical authorization, encryption, retention and recovery gates. Do not switch production packages or mark the formal migration matrix complete without the required acceptance. No change to CI workflow; both exact-head Windows workflows and development x86 Portable/hash must pass before merge, with four final customer packages a separate release gate.

## Phase 12.02 — reviewed native manual encrypted backups and output folder

Base `46bafde4c4451e5a5a1edf82b452c928f1bb64cc` (merged #92). All three authenticated standard roles retain canonical permission to select an output folder and create a verified manual backup. Use the native Windows OpenFolderDialog and explicit confirmation; cancel does not write. Clearly disclose that saving a folder changes the shared backup/Excel location and enables the persisted automatic-backup flag, as in the original service. Reuse OutputDirectorySettings.SaveAsync and reread the persisted path. The original local/existing/writable directory restrictions remain canonical. Create via SettingsReadBackupService.BackupAsync with an optional expectedDirectory check before any file creation, preserving legacy callers. Reuse BackupInspectionService.VerifyAsync after creation: require the registered catalog entry, compatible schema, encrypted verification, exact output directory/ID, positive file size and matching SHA-256. No success shown for incomplete or inconsistent evidence. Review blocks conflicting settings actions and duplicate submissions; suppress stale receipts after session teardown. Because the existing canonical manual-backup service does not expose a durable replay receipt, an ambiguous result is NOT retried; log out and inspect the folder and audit log before creating another backup. No new database schema, storage engine, dependency, or CI workflow. Six focused unit cases and one real SQLCipher integration regression (destination stale rejection, encrypted file and catalog/hash verification); mandatory structural guard. Next: automatic backup configuration and original durable scheduler reuse (12.03). Do not claim active native automatic backups or restoration until separately implemented and tested. Require both exact-head Windows workflows and development x86 Portable/hash before merge; final four packages and physical acceptance remain separate gates.

## Phase 12.03a — reviewed automatic backup configuration

Base `4c2f81d69b23f4aa57fb6342f91b5d071ac2b0a6` (merged #93). Use the existing SettingsReadBackupService.ConfigureBackupScheduleAsync / AutomaticBackupService.ConfigureAsync, not a separate settings store. General and Ordinary Administration only. Exact live session and reference-bound overview; verify reviewed destination against persisted folder before invoking canonical service. Validate HH:mm, retention 0 (all) or 2–365 and usable destination when enabling; allow disabling with unavailable destination. Explicit before/after preview and retention warning; no immediate pruning or backup execution on opening the view. Confirm sends stable operationId and verifies enabled/time/count receipt. Ambiguous outcome freezes the intent; rejection on retry does not prove earlier failure. No duplicate settings workflows, refresh while review is open, or late receipt after session teardown. Five regression tests and mandatory contract guard. Canonical configuration has no optimistic settings revision; this is a reviewed snapshot and directory precheck, not an atomic compare-and-swap. No change to database schema, scheduler lifecycle, dependencies or CI. The saved setting is not proof of a running scheduler. Next 12.03b: link original AutomaticBackupSchedulerService and validate single start and stop/drain before disposing SQLCipher, including retention safety. Both exact-head Windows workflows and development x86 Portable/hash required before merge; four final packages remain a later gate.

## Phase 12.03a — automatic backup configuration replay safety follow-up

Base `4c2f81d69b23f4aa57fb6342f91b5d071ac2b0a6` (merged #93). Before exposing configuration writes in the native UI, preserve canonical durable UpdateBackupSchedule receipts when the backup drive becomes unavailable. The existing folder usability probe still blocks a new enable request, but its failure no longer masks a committed receipt or an operation-ID payload conflict. A receipt describes the original committed operation, not necessarily the current schedule; the native UI must reread the current canonical settings after confirmation. Pausing remains possible with a disconnected drive. Add a real SQLCipher regression covering disconnect, exact replay, mismatched intent, new enable rejection, pause, historical replay without re-enabling, and receipt count. No schema, dependency, authorization, retention policy, scheduler execution or workflow changes. Native reviewed configuration was merged in #95; Phase 12.03b remains durable scheduler host integration. Do not claim it is implemented here. Require exact-head Core and Release tests and the existing development package evidence before merge.

## Phase 12.03b — native host ownership of the original automatic backup scheduler

Base `0f07c05d61f3c6f2255fa01389e1cfb19e054e04` (merged #94 after #95). Compile the exact original DesktopHost AutomaticBackupSchedulerService source into the native pilot, with one adapter and one NativeAutomaticSchedulerGate over the existing recovered SQLCipher database. Start once after native initialization alongside the attendance scheduler, independent of login/navigation; reread persisted settings every minute, including same-day startup catch-up. Preserve the original output directory, encryption, verification, audit, durable per-date deduplication and retention policies. The shared OS mutex remains the single writer guard. Concurrent stop callers share the same drain task and observe failures; request both scheduler stops and dispose the database only after both complete successfully. A failed drain blocks normal close rather than claiming successful shutdown. Settings text distinguishes the saved flag and last recorded result from successful execution; selecting a folder may activate a due automatic backup under the original policy. Two new shutdown gate unit cases, real SQLCipher integration through the exact original scheduler (startup catch-up, repeated start, drain, catalog and verification), mandatory positive and negative structural checks. No new schema, dependencies, CI workflow or production package switch. Physical native Windows acceptance and all four final packages remain separate. Next 12.04: read-only encrypted backup inspection and restore preview; actual restore is not enabled by this change.

## Phase 12.04 — native read-only encrypted backup inspection and restore comparison

Base `a7a785c98a7a647bdb2ef800cc5a6d8b251dfceb` (merged #96). Use the Windows OpenFileDialog for canonical encrypted .dbbackup/.db candidates; reject invalid paths, and perform inspection explicitly through the existing BackupInspectionService.VerifyAsync and SQLCipher inspector. All three authenticated standard roles can inspect; General and Ordinary Administration only can request a restore comparison. Verify live durable identity before and after canonical calls; validate exact selected path, SHA-256, schema, size, catalog status and nonnegative record counts. Preserve the distinction between a valid independent backup and one registered in the live catalog. An incompatible schema cannot be previewed. PreviewRestoreAsync rereads the candidate with the exact inspected SHA-256; the native result must echo path, hash, schema and candidate counts and must explicitly be preview-only with restore disabled. Show current versus incoming counts for people, attendance, audit and users, not a promised merge result. Cancellation, closure and session teardown discard late results; no overlapping settings review or refresh. Four unit regression cases, real SQLCipher replacement-at-same-path regression, existing read-only integration cases and mandatory structural contract checks. No actual restore, database switch, key recovery, new SQL, schema, dependencies or CI changes. Other-device backups still require the existing appropriate key; this slice does not introduce portable key recovery. The current counts can change as normal work continues. Next 12.05: reviewed atomic restore and recovery/session lifecycle. Require both exact-head Windows workflows, all test shards and the development x86 Portable/hash before merge; four final customer packages and native physical acceptance remain separate gates.

## Phase 12.05a — native operation admission and shutdown drain prerequisite

Base `e01b3fb0e2de2e1b473dced16034f70aca333ea4` (merged #97). Before enabling native atomic restore, the host must prove no foreground native SQLCipher operation can survive database disposal or admit new work after shutdown. Introduce a host-owned NativeOperationDrainGate shared by the authentication backend and dashboard/settings adapter. Cover all 62 async and 16 task-forwarding native reader entrypoints, including explicit interface implementations, as well as provisioning, sign-in, session resolution, renewal and revocation. A lease lasts until completion, cancellation or failure; stop is permanent and concurrent drain callers share one completion. The host disables input and new timer admission during close; after a failed drain it never resumes the old UI. Request both original scheduler stops and await all admitted native requests before database disposal; the original shared OS mutex and startup reconciliation remain unchanged. Four focused unit regressions and mandatory positive/negative structural guards. No restore activation, password prompt, new storage, schema, dependency, CI workflow or package switch. The canonical native restore coordinator currently restricts actual activation to General Administration, notwithstanding the older bridge manifest's broader disabled action. Do not change that audited restriction implicitly. Next 12.05b: native reauthentication and final approval integrated with the coordinator, reviewed preview hash, safe lifecycle transition, encrypted rescue and restart/reconciliation tests. Require exact-head Windows Core and Release plus test shards and development x86 Portable/hash before merge; final four packages and physical acceptance remain separate.

## Phase 12.05b — reviewed native atomic restore activation

Base `9ea51ee82057a4cf2438e4c96a1bdbf75959ea4f` (merged #98). Physical WPF restore action only after a successful inspection and completed hash-bound comparison; exact live General Administration identity and same review objects. Ordinary Administration retains read-only preview and Supervisor retains inspection only. Preserve the canonical coordinator's actual activation role restriction, not the disabled bridge action's broader manifest. Compile the original NativeRestoreConfirmationDialog source; fresh administrator password stays in native code, with independent default-No final approval after verified encrypted preparation rescue and stage. Reuse original NativeRestoreActivationCoordinator and protected Windows key, including catalog verification, short-lived reauthentication, same-byte revalidation, atomic switch, rollback and durable startup reconciliation. The host disables input during the attempt and blocks normal close. Publish the irreversible quiescence boundary before STA dispatch, stop new foreground admission, await all active leases, revoke the current durable session, await both original schedulers and dispose SQLCipher before offline replacement. Do not acquire a native operation lease around the coordinator itself. Never resume the old UI after quiescence; retain mutex if drain cannot be proven, close after verified drain and require a fresh process/login. Startup revokes restored orphan sessions. Three new review regressions, actual SQLCipher integration with native admission drain and restored-session revocation, existing coordinator failure/recovery regressions, mandatory structural checks. No new database schema, dependencies, bridge mutation, workflow or production package switch. Native interactive clean-machine acceptance remains outstanding; no customer data has been restored during development. Next 12.06 full reset/rescue and portable key recovery controls. Require both exact-head Windows workflows and development x86 Portable/hash before merge; final four customer packages remain separate.

## Phase 12.06a — native protected recovery-key export

Base `88d2bab702afeb84366083c293b831af69aacad3` (merged #99 after the external Microsoft download retry succeeded). Reuse the original native WPF credential dialog and NativePortableRecoveryExportService, with a physical SaveFileDialog, new local canonical .altrecovery destination, exact current General Administration identity and independent confirmed 16–1024 character passphrase. No secrets in presentation state, no raw key export, no overwrite or remote UNC path, no automatic key creation. Canonical service reauthenticates and validates the protected DPAPI key and SQLCipher database, then creates the encrypted package. Host blocks competing restore, logout, close and timer/input work during the native dialog and export; operation lease covers the whole export. Verify current session when returning. Four focused unit methods (seven cases) plus existing real Windows DPAPI/SQLCipher export tests and mandatory structural checks. No reset, key import, schema, dependencies, CI workflow or production package switch. Next 12.06b: review and implement full reset with verified rescue, current founder reauthentication, explicit destructive confirmations, stale preview rejection and safe post-reset session lifecycle. Require both exact-head Windows workflows and development x86 Portable/hash before merge; final four packages and physical native acceptance remain separate.

## Phase 12.06b.1 — session-bound native reset authorization and verified rescue prerequisite

Base `4fe4a16073013a204567e6cdfdd638a7175b116c` (merged #100 after Core recovery E2E rerun passed). The canonical reset engine previously bound its preview token to the account, not the exact live session. Introduce distinct native preview and commit entrypoints with a SHA-256-derived session-scoped operation identifier, without storing the raw nonce in preview metadata. Enforce active, unexpired, unrevoked General Administration session and matching account/name/role at preview, before rescue, and inside the final reset transaction; reuse the existing native password/lockout gate. Keep legacy bridge entrypoints and behavior unchanged, including the mandatory five-second delay, exact confirmation phrase, dual explicit consent, current-state fingerprint, one-use token, verified encrypted rescue, transaction rollback and protected seeds. Four new real SQLCipher integration tests cover forged/revoked sessions, cross-session and legacy-token isolation without changing revision-covered tables, repeated wrong passwords/lockout with no rescue, successful reset with verified rescue and invalidated sessions. Mandatory structural positive/negative checks in both CI paths. No native destructive UI activation in this prerequisite, no customer data reset, no new schema, dependencies or production package changes. Next 12.06b.2: physical WPF reset review/confirmation and exclusive host admission/scheduler drain before commit; after the boundary do not resume the old session, dispose and restart for first setup. Require exact-head Windows Core and Release, all shards, development x86 Portable and independent SHA-256 before merge. Physical acceptance and final four packages remain separate.

## Phase 12.06b.2 — physical native full reset and safe process restart

Base `e37fd91ce44125c0231f5392c762ebf8b3e5a01a` (merged #101). General Administration only, no other review active. Native typed preview validates exact session, canonical token, revision, seven nonnegative counts, bounded backup file names, required phrase and five-second delay. Physical WPF dialog shows impact, starts a monotonic five-second countdown, keeps both destructive consents unchecked, makes Cancel the default, requires exact phrase and fresh password. No passwords bound to presentation state. After approval close input and detach UI, permanently stop foreground admission, await both canonical schedulers and all admitted operations, then resolve live principal and call the already audited session-bound FullDataResetService. No new direct SQL write path. If an admitted operation changed state, canonical revision rejects reset. Share the existing drain between normal disposal and reset, preserving disposal after drain and reset commit. Any outcome after permanent boundary requires fresh process; failed drain retains mutex and disabled old UI. Display verified rescue path and retained backup count on successful receipt; startup handles first setup and revokes orphan sessions. Four focused unit methods (eight cases) and one real SQLCipher stale-during-drain regression, existing reset/rescue/password/session tests and structural checks. No new schema, dependencies, workflow or production package switch; no real customer data reset. Native interactive acceptance remains pending. Require both exact-head Windows workflows and development x86 Portable/hash before merge. Next 12.07 program information, appearance and diagnostics. Final four packages remain separate.

## Phase 12.07a — native program information and read-only database diagnostics

Base `20918340210009d14df7717e865d88e47b32fc26` (merged #102). All three canonical standard roles may explicitly read actual native pilot assembly version, process architecture, .NET runtime and supported database schema version. Explicit integrity command calls the existing SettingsReadBackupService.Integrity on a worker thread; only canonical encrypted/ok receipt yields Passed, canonical BackupIntegrityFailed yields Failed, and unavailable/malformed/expired results never display success. Both adapters hold native operation admission and check exact live session before/after execution. Presentation clears pending evidence and blocks stale results on navigation/logout; diagnostic work blocks competing settings reviews, reset and restore, with no recursive notification. No new SQL, storage, external network, dependencies, schema, CI workflow, or production package switch. Five test methods (seven cases) cover roles, explicit check, failure versus unknown, stale session, malformed metadata and review exclusion. Mandatory structural guard covers adapter session admission and original integrity service. Phase 12.07b remains: complete coherent native appearance and persistence using original audited Theme service; do not claim dark-mode parity merely from the saved preference. Require both exact-head Windows workflows, all shards, dev x86 Portable and independent SHA256 before merge. Physical acceptance and final four packages remain separate.

## Phase 12.07b.1 — canonical audited appearance preference

Base `b1f76cf62acd03c1c40b6068c62dfb29a37bfba9` (merged #103). Add explicit light/dark saved-preference controls to native settings, available to the same three authenticated roles as the legacy canonical SetTheme operation. Use existing AppSettings.Theme and THEME_CHANGE audit with real principal, linked session-revocation cancellation, one operation lease and exact canonical receipt plus readback. No duplicate preference store, no direct SQL, no schema, dependencies, workflow or production package change. A pending save excludes other settings reviews and navigation; stale results cannot populate a new session or cleared view. Unknown receipt clears the uncertain snapshot and requires refresh. Four focused unit methods (seven cases), existing canonical ThemeSettingsTests, and structural positive/negative checks. This is persistence only: the native UI explicitly discloses that full dark rendering remains pending. Next 12.07b.2: coherent semantic resource dictionaries across native shell, pages and dialogs, restore stored preference on startup, verify readable controls/status colors and clean native acceptance. Require both exact-head Windows workflows, development x86 Portable and independent SHA256 before merge. Final four packages and physical acceptance remain separate.

## Phase 12.07b.2 — native semantic appearance resources and persisted preference application

Base `ce661e4870640dc87c830cca4f0fec9d709bfed2` (merged #104 after both workflows and independent x86 development package hash audit). Replace repeated static presentation brushes across the 27 native shell/view XAML files with 31 matching semantic brush keys in light and dark resource dictionaries. Shared styles for buttons, fields, checkbox/radio text, grid backgrounds/cells/headers and native modal windows. Keep dynamic domain/status colors, bindings, commands, RTL, layouts and credential safety behavior unchanged. Shared legacy credential dialogs use native warning brushes only if supplied by the native owner; legacy fallback remains. Canonical program-wide Theme read (appearance only) under native admission before authentication; verified saved settings snapshot triggers resource dictionary replacement on dispatcher, without recreating views. Startup theme failure defaults to the light palette; no extra store, direct SQL in WPF, dependencies, schema, or workflow/package switch. Static contract checks both palettes and XAML references and contrast pairs (>=4.5:1); actual calculated minimum 4.996 light and 5.473 dark for tested pairs. Add canonical SQLCipher startup preference/read-only audit regression. OS-owned controls and dialogs retain system appearance where necessary; no claim of universal visual parity or physical acceptance. Next 12.08: real Windows native visual/interaction parity, regression audit, clean-machine acceptance and final distribution gates. Require exact-head Windows Core and Release, all shards and independent development package SHA256 before merge. Final four customer packages remain separate.

## Phase 12.08a — source inventory and safe native navigation

Base `b5d07cecc63cedd2de55051715efe60c973bd860` (#105, both Windows gates and independent SHA-256 passed). Review found a cross-section lifecycle gap: leaving Administration for several destinations could force-cancel an open review, and reselecting an active page could restart its load. Test-first guard now requires Administration.CanLeaveForHistoricalReview for **every** destination outside Administration and makes selecting the current page a no-op, retaining explicit Refresh and Close actions. Existing audited review APIs, logout/revocation, all eight sections and role policies remain unchanged. Two new navigation regressions and mandatory structural negative guards.

`PHASE12_ROUTE_REVIEW.json` maps all 69 canonical route identities to source evidence and an explicit review status: 56 implementation candidates, 10 partial scopes, 3 gaps (screen_044/045 roster layout editor, screen_066 shared drafts). These are source-level classifications, not migrated routes or proof of parity. Dedicated Reports landing remains disconnected even though individual/group reports are available through Administration. General roster export, shared picker/confirmations/conflicts/notifications, complete scheduler/settings comparison and original removal workflow require further verification. All 69 remain unverified in the authoritative migration matrix. No production package switch, schema or dependencies. Next: close evidenced functional gaps and perform real native Windows x86/x64 UI, DPI, session and database acceptance with synthetic isolated data; four final customer packages remain blocked pending acceptance and owner approval. Both exact-head Core and Release must pass before merge.

## Phase 12.08b — authorized Reports entry

Base `22af0d41b85e9667799c6c3c247968da962297f0` (#106, both Windows workflows and independent SHA-256 passed). Replace the disabled Reports landing with two operational navigation entries: individual/group historical reports through the existing administrative personnel picker, and monthly attendance/Excel through the existing monthly view. Require actual attached report/roster/export adapter capabilities, current Reports page, nonbusy shell, and the original CanNavigate authorization and review guards. The administrative link cannot elevate a supervisor. No report query, selection, preview, file creation or confirmation occurs automatically on entry. Reuse existing report ViewModels, SQLCipher services and audited export flows; no second engine or new storage/schema/dependencies. Four new navigation test cases and mandatory structural positive/negative guards. This closes the disconnected landing gap only, not general roster export or full native route acceptance. The 69-route source review remains a historical baseline; all routes remain unverified for physical parity. Next: roster layout/custom column editor and shared drafts, then remaining partial scopes and isolated Windows acceptance. Both exact-head Windows gates and SHA256 must pass before merge.

## Phase 12.08c.1 — native roster layout read-only foundation

Base `2afe5a8bf024c8360d87e67fa9166932e2f6d29f` (#107, both Windows workflows and SHA-256 passed). Add manager-only native roster definition inventory from the canonical RosterColumnStructureService.ListAsync(includeInactive=true), with actual live principal, linked revocation, admission lease, exact returned total and validated immutable IDs, technical keys, type, order, protection, visibility, active state, stored value count and snapshot. The four canonical protected definitions remain read-only; custom definitions are not changed. Read-only native administration overlay closes/clears on logout, prevents conflicting review/navigation while open, and discards stale async results. Four unit test cases plus required structural negative checks. No new SQL, database schema, storage, dependency, workflow or production packaging changes. The legacy action manifest permits standard roles for these actions, but the native Administration entry retains its existing stricter manager policy; do not silently expand permissions. Next 12.08c.2: explicit reviewed create/update/hide/deactivate, immutable snapshot and operation-id replay protection via existing service, verified readback and roster refresh; preserve stored values and reject protected-column or unsafe type changes. No claim of completed screen_044/045 parity. Both exact-head Windows gates and independent package SHA256 before merge.

## Phase 12.08c.2 — reviewed native roster column mutations

Base `923af79f6296e7ab5585ec492d2cfdaee6930141` (#108, both Windows workflows and independent SHA256 passed after correcting the unsupported clock property and preserving the Phase 7 guard). Reuse canonical RosterColumnStructureService.CreateAsync/UpdateAsync/DeactivateAsync and read-only ListAsync; no extra SQL or schema. Manager-only exact live session, session-linked cancellation and one native admission lease cover fresh catalogue evidence, reviewed immutable request and canonical read-back. Protect the original four definitions and immutable ColumnId/TechnicalKey, reject type changes with stored values, validate exact previous snapshot and count, and require explicit human preview/confirmation. One operationId per attempt, no automatic replay. Failed or ambiguous receipt clears displayed catalogue and locks mutation for that session until logout; user must check original definitions and audit history. Successful read-back checks returned identity, metadata, fingerprint and retained value count. Refresh personnel directory after explicit close. UI exposes add, edit, order, visibility and deactivate; deactivation retains values, no deletion. Five new xUnit cases plus mandatory positive/negative structural checks. Original canonical service remains the authority for normalized title duplicates, transactional ordering and audit/idempotency. The prior static marker is updated to the shared private canonical reader under the caller's lease; prior navigation predicate retained. Physical Windows parity and general roster export remain unverified. No dependency, schema or production package switch. Next: native shared drafts and remaining parity gaps after both exact-head Windows workflows succeed.

## Phase 12.08d.1 — native owner-only attendance draft catalogue

Base `0aa56201be7af45eeac731876457510e4c73b68f` (#109; exact-head Core and Release, nine shards and independent SHA256 passed). Implement the original screen_066 read-only owner catalogue in daily attendance using the canonical BridgeSharedServices.ListDraftsAsync. Resolve and compare the real live session, use the durable principal's UserId exclusively, one native operation admission lease and revocation-linked cancellation, then revalidate session and immutable draft metadata. Reject malformed, duplicate and excessive catalogue results without displaying stale data. The catalogue is limited to 10,000 entries, with 1–100 distinct person IDs per draft; no unverified partial listing. Native metadata displays original stable IDs, date, scope, count and saved time without guessing current labels. Overlay freezes daily scope and navigation, with explicit close and synchronous logout scrubbing. Eight xUnit cases, including shell lifecycle and stale responses, and mandatory Phase 6 positive/negative source guards; stale mutation-target detection retained. No changes to canonical persistence, schema, dependencies, attendance writers or release packaging. Save, delete and safe restoration/review of drafts are separate remaining slices: legacy draft metadata does not record initial/revision mode or date ranges, so do not infer or automatically commit them. Physical native Windows acceptance still pending. Both exact-head Windows gates and independent SHA256 required before merge.

## Phase 12.08d.2a — explicit native attendance draft save

Base `2fb4addde07913a35d8997677b8ae15466bc37ce` (#110; both Windows workflows, all nine Release shards, development x86 Portable and SHA256 passed). Implement daily-review save only through canonical owner-scoped BridgeSharedServices.SaveDraftAsync and ListDraftsAsync, with exact live principal, one native admission lease, revocation-linked cancellation, fresh immutable draft ID, current business date, bounded unique person identities and canonical exact read-back. No attendance preview or commit is triggered by save. One save attempt per opened review; ambiguous response never displays success or retries automatically. Navigation/close blocked during save; logout discards delayed UI results. The existing draft schema cannot represent leave/permission ranges; those statuses remain unavailable for temporary save, and restoring an existing draft must revalidate current roster/mode/status and demand new preview and explicit confirmation. Deletion and restoration remain separate next slices. Five xUnit cases and mandatory Phase 6 positive/negative checks; checked 26 related mutation targets and preserved the Phase 5 commit guard. No schema, dependency, workflow or production package change. Require both exact-head Windows gates and SHA256 before merge; physical native Windows acceptance remains pending.

## Phase 12.08d.2b — explicit-mode native draft restoration

Base `8aa442d6f307b28ae97b7a5786c0c7539745e873` (#111; both exact-head Windows workflows, nine Release shards, development x86 Portable and SHA256 passed). Restore only a selected reference from the live owner catalogue; re-read canonical owner-scoped metadata and require exact saved identity, date, scope, target status, update timestamp and person IDs. Reject stale dates, incomplete legacy range drafts and changed/missing evidence. Explicit initial/revision choice is mandatory because the old schema does not store mode; never guess or switch modes automatically. Reuse the existing attendance review backend and canonical AttendanceCommitService preview, which checks current active personnel, site/assignment, prior attendance, active status, date and cutoff; no commit, draft overwrite or deletion occurs on restore. On success hand off the verified preview for a separate human confirmation; on failure or cancellation discard the temporary review and leave the catalogue available for refresh. Logout discards delayed results. Eight xUnit cases and mandatory Phase 6 positive/negative checks; verified 38 related mutation targets and scoped call order. No schema, dependency, workflow, production package or canonical attendance writer change. Draft deletion and full range-draft representation remain pending; general roster exports and physical Windows parity still outstanding. Both Windows exact-head workflows and SHA256 required before merge.

## Phase 12.08d.2c — explicit reviewed owner draft deletion

Base `442937e186078f6a6e3962bea5e0504e7834c782` (#112; exact-head Windows Core and Release, nine shards and independent development package SHA256 passed). The native draft catalogue now stages a live selected row for separate cancel or confirm; no delete occurs on selection. Refresh, restore, close and duplicate confirmation are disabled during review/operation; logout clears the selection and discards delayed results. A single native admission lease and exact live principal authorize a conditional canonical delete. Owner, ID, date, site, status, last update and ordered saved-person JSON must match atomically in the existing write transaction; stale/missing evidence is rejected. The legacy delete API is unchanged. An exact canonical receipt and validated owner catalogue without the selected ID are required before showing success. Ambiguous/cancelled outcomes clear the catalogue and require explicit refresh; no automatic retry. Five focused unit cases and mandatory positive/negative source guards in both workflows. No changes to attendance records, database schema, dependencies, workflows or production packaging. Date-range draft representation and general roster exports remain next; full native physical parity and final four production packages are not yet approved. Require both exact-head Windows gates, all nine shards and independent development SHA256 before merging.

## Phase 12.08d.3a — exact native range draft evidence prerequisite

Base `13b59e182adcf82c46aa25b486526002fc29b281` (#113; both Windows workflows, nine shards, development x86 Portable and independent SHA256 passed). The current SQLCipher V016 draft table does not preserve range dates or initial/revision mode. Establish a typed native range evidence contract with exact canonical dates, explicit mode, the existing bounded attendance range policy, and lossless matching in the owner catalogue. Legacy incomplete drafts remain visible and labelled as lacking evidence; no guessed dates or mode, no restoration. Invalid ranges or range evidence on ordinary statuses invalidate the catalogue. Legacy deletion remains available for legacy rows but rejects any row carrying the new evidence until the atomic persistence comparison includes it. Existing save and restore range blocks remain intact. Thirteen focused unit cases plus mandatory positive/negative source guards in both workflows. No schema change, no new database writes, dependencies, workflow or production packaging changes. Next: inspect all V016 migration/backup/restore and schema-version consumers, add and test forward-only range persistence with backward-compatible legacy behavior and exact delete evidence; only then activate range save/restore and fresh canonical preview. General roster exports and remaining native parity follow. Require both exact-head Windows gates, nine shards and independent development SHA256 before merge.

### Phase 12.08d.3a — release download resilience correction

Release run 46057132363 passed compilation, nine deterministic shards, aggregate test evidence and pre-package E2E. The x86 packaging job 140705165535 failed at the single-attempt official Microsoft WebView2 download with HTTP response termination (ResponseEnded); independent package hash and acceptance were consequently not reached. Replace that one-shot transport with a shared bounded four-attempt download, exponential delays, unique same-directory partial files, mandatory minimum size, Microsoft Authenticode publisher validation and SHA256 before no-overwrite publication. Never retry authenticity failures; cleanup partials on every exit. Offline mock regression and parser checks run in both Windows workflows, covering interrupted/truncated transfers, exhausted attempts, x86/x64 official URLs and untrusted signatures/publishers. No changes to application behavior, database, release acceptance requirements or final package policy. All gates must pass again on the new exact head.

## Phase 12.08d.3b.1 — isolated SQLCipher storage migration rehearsal

Base `6b1610d257a76d15ed68a65dbcf5c99d8e743df6` (#114; Core, Release, all nine shards, actual WebView2 download and independent development package SHA256 passed). Prepare the additive V017 draft range evidence SQL as a test-only embedded fixture, not a canonical migration. All old drafts retain unknown (NULL) evidence; no invented dates or mode. Complete evidence requires both exact calendar dates, explicit initial/revision mode, a supported range status, start equal to business date and a bounded 366-day inclusive interval; completed rows cannot be silently overwritten by the legacy upsert. Twelve focused SQLCipher xUnit cases cover encrypted-copy rehearsal, original backup hash/legacy row preservation, nine rejected invalid combinations, and two valid range/mode cases. Require the focused evidence in Core as well as the full Release suite. Local SQLite 3.46.1 syntax/constraint simulation passed; actual SQLCipher Windows results remain the CI gate.

The existing restore inspection/staging/activation and startup recovery contracts require exact current schema. Registering V017 immediately would make existing V016 backups incompatible with restore. Therefore the production schema remains V016, the fixture is embedded only in the test project, and range save/restore remains disabled. Next: prepare a verified isolated forward-upgrade path for V016 backup copies without modifying original backup bytes or the live database; audit the restore authorization, SHA binding, pending recovery and version consumers before activating V017. Do not weaken the existing same-version restore checks, do not migrate released SQL files in place, and do not claim native draft range completion before end-to-end save/restore/deletion and both Windows gates pass.

## Phase 12.08d.3b.2 — isolated encrypted backup forward-upgrade foundation

Base `fd60d67aa9f00989923f5ac8e880812bf299f787` (#115; both Windows workflows, twelve SQLCipher rehearsal cases, nine Release shards and independent development package SHA256 passed). Add an Infrastructure-only preparation method for the immediately preceding canonical schema, bound to a separately supplied exact source SHA256. Copy the standalone encrypted source under a shared read handle without opening it in SQLite; refuse sidecars, mismatched SHA, non-adjacent versions, bad migration history and cancellation. On the private copy, reuse the canonical migration runner and mandatory encrypted rescue from InitializeAsync. Verify migrated snapshot encryption, integrity, foreign keys, schema pins, protected record counts and final SHA before no-overwrite publication. Produce a new independently selectable backup, never an activation marker or implicit restore approval. Six focused real SQLCipher cases in both Core and Release cover prior-version migration, original/live preservation, hash mismatch, tampered history, unsupported versions, sidecars and cancellation. Current production schema remains V016; tests exercise V015 to V016 using existing migrations. V016 to V017 and the owner-facing authorized preparation path must be tested after registration; no existing restoration validation or backup selection rules are bypassed. Windows CI is required before merge; no claim of completed range draft persistence or final application parity.

### Phase 12.08d.3b.2 — Windows rescue-path correction

Run 46062376618, job 140719460729: 104 passed, two failed in the other shard. Both exceptions were SQLite Error 14 at AlTamamDbContext.CreateVerifiedEncryptedBackupUnderWriteGateAsync line 240 (backup.Open), called by InitializeAsync for the nested pre-migration rescue. The accumulated temporary path is the likely Windows VFS path-length cause; the log did not report the exact pathname. Use a short GUID-owned same-volume scratch directory next to the active DB, short working/rescue filenames, verify historical pins before writing the rescue, explicitly create and inspect the encrypted rescue through the existing backup writer, and only then invoke the canonical migration runner on the disposable copy. Existing live initialization, migration history, restore approval and publication checks remain unchanged. Strengthen tampered-history assertion to require hash mismatch and add nested-profile regression and refusal scratch cleanup checks. Require seven focused cases in Core and full Release. Revalidate all exact-head gates before merging.

### Phase 12.08d.3b.2 — standalone snapshot journal correction

Runs 46063124745 (Release other: 105 passed, 2 failed) and 46063124793 (Core: 548 passed, 2 failed) both reached the final RequireStandalone(candidate) at line 130 after the short-path fix. The failure was no longer SQLite Error 14: the private output retained SQLite WAL/SHM or journal sidecars. The likely mechanism is the online snapshot's inherited WAL journal mode followed by read-only verification. Normalize ONLY the disposable candidate with a non-pooled ReadWrite connection (no create), require a completed WAL checkpoint, require journal_mode=DELETE, dispose the connection, and enforce absence of sidecars before inspection and again before publication. Verify integrity, migration pins, protected counts and SHA after normalization; never delete SQLite sidecars manually to force acceptance. Original backup and active database are not normalized or modified. Add an eighth focused SQLCipher regression proving that two repeated read-only inspections leave SHA256 unchanged, journal mode DELETE and no sidecars, while retaining the source bytes and cleanup. Both exact-head Windows workflows must pass again.

## Phase 12.08d.3b.3 — native authorization for isolated backup upgrade

Base `7a38efec9b43f03d5e92f5841fddee2be16371ea` (#116; both exact-head Windows runs 46064687372 and 46064687492, all nine Release shards, eight upgrade tests and independent development package SHA256 passed). New Application service requires the existing live GeneralAdministration identity, freshly re-entered password, exact source digest, and matching current backup catalog pin if registered. The infrastructure callback rechecks the session and catalog immediately before publication; denial/cancellation does not publish the upgraded file. No restore authorization, restore journal, activation, key export, WebView bridge action or UI route is added. Seven new cases cover correct authorization, four rejection scenarios, registered digest mismatch, and final publication denial. Core enforces nine infrastructure and six authorization cases; Release runs the complete existing shards. Production schema remains V016. Next connect the native settings review/confirmation UI to this service and audit V017 registration and historical recovery compatibility; only then enable the new schema and range draft storage. Existing restore and package gates are unchanged. The final session check is a prepublication check, not a transactional guarantee against a concurrent session change in the final filesystem move.

## Phase 12.08d.3b.4 — native backup upgrade review and confirmation UI

Base `d53ea93618915555d841f330eb6aac540148a48d` (#117, Windows Core 46066329665 and Release 46066329745 passed, all nine shards and independent development SHA256). Add adjacent-version eligibility from the real canonical version, current GeneralAdministration identity, exact inspected evidence reference, native password confirmation, physical WPF settings button, existing maintenance exclusion and operation lease, and explicit separate output path/SHA receipt. Require fresh independent inspection and existing restore authorization before any actual restore. Eight new presentation cases and one static host boundary case; actual Windows CI and manual native UI acceptance still required. No V017 registration, new manifest action, restore activation, dependency or existing restore policy change. The native host shares the existing recovery-export maintenance flag to exclude conflicting logout/close/restore/reset during preparation. Next: audit and register V017, cover V016 backup upgrade and historical recovery before native date-range draft persistence activation.

### Phase 12.08d.3b.4 — restore adapter boundary correction

Core run 46068208567, manifest job 140738552494 stopped in the Phase 4 source contract before compilation: "Restore must drain outside its own operation lease and revoke before disposal". The new non-destructive upgrade method had been placed between TryRestoreAsync and ExportRecoveryKeyAsync, the existing exact source-slice boundaries. The upgrade's own lease was therefore incorrectly included in the restore slice. Move the unchanged upgrade method before the restore adapter and preserve its own admission lease. The restore coordinator still drains without holding an operation lease, revokes the session before disposal, and retains every existing security guard. Extend the native host contract to separately assert each method's admission/drain boundaries. Revalidate both workflows on the corrected head; no change to schema, restore behavior or package policy.

## Phase 12.08d.3b.5 — previous-schema interrupted-restore startup recovery

Base `949c638839477c6f630345a0cd97e34e6ada86b1` (#118; exact-head Windows Core 46068620632 and Release 46068620662 passed, all nine shards and independent development SHA256). Before registering V017, make pending offline restore reconciliation compatible with the immediately preceding canonical schema. Reconciliation alone may accept an exact digest-matched preceding-schema image with all historical migration pins verified on a disposable encrypted copy. New journals explicitly pin the schema; legacy journals without a version remain readable. Unknown, older, future, tampered or version-mismatched evidence fails closed with original rollback, rescue and journal preserved. New activation, stage and restore authorization still require the current schema. Recovery precedes normal live migration; no migration is applied inside reconciliation. Eight focused SQLCipher cases cover pre/post-replace, missing live rollback, corrupt historical pins, older schema rejection, versioned journal match/mismatch and refusal of previous-schema new activation. Core requires their real TRX outcomes and Release covers them in its existing exhaustive shards. Production remains V016 in this PR; coverage exercises V015 recovery followed by V016 initialization. Next register the additive V017 schema after auditing version-sensitive gates and tests, and repeat recovery/upgrade proof on actual V016-to-V017. Manual native UI and four-package acceptance remain separate.

## Phase 12.08d.3b.6 — canonical V017 registration

Base `2be6f95b0a0cdd35471c11f2eb005d4a2bc5fa3d` (#119; exact-head Core 46070145430 and Release 46070145427 passed, all nine shards, pre-package E2E, development x86 Portable and independent SHA256). Register additive V017 through the existing hash-pinned canonical migration runner, with three nullable range evidence columns and immutable completed evidence. Do not infer legacy dates or mode. Reject year zero and noncanonical ranges. The prior rehearsal now uses the actual canonical V016 historical source and V017 migration, verifies an independently readable encrypted pre-migration rescue and legacy row preservation. Remove the superseded test-only SQL copy; keep one authoritative embedded SQL resource. All four legacy list/save/delete paths exclude complete range evidence; their JSON contract remains unchanged. Add three focused storage cases (15 total) and two authorization/inspection cases (8 total); previous-schema recovery and forward-upgrade tests now exercise actual V016-to-V017. Native backup inspection uses a digest-bound disposable encrypted copy to avoid creating WAL/SHM beside the selected original; pre-existing sidecars fail closed and are preserved. Bridge inspection response shape and existing restore activation checks remain unchanged. Core and full Release must pass at exact head; no range-draft save/restore/delete UI activation yet. Production main remains V016 until merge; physical Windows acceptance and final four packages remain separate gates.

## Phase 12.08d.3c — native V017 range draft lifecycle

Base `e68339cdfada534eacaf7aaff80d1bfc4bf25886` (#120; exact-head Core 46072095990 and Release 46072095995 passed, all nine shards, real Windows E2E, x86 development Portable and independent SHA256). Native WPF now reads the complete owner catalogue, saves a new immutable range draft with exact dates and initial/revision mode, restores today's complete range only through a fresh canonical preview in the stored mode, and deletes only after explicit review and atomic comparison of the entire saved evidence. Ordinary drafts retain explicit mode selection; legacy incomplete range drafts remain visible and deletable but never restorable. Native saves are insert-only, bound to current date and at most 100 distinct IDs; exact receipt and read-back verified. Legacy bridge methods retain six-key list shape and exclude complete range rows; no new WebView action. Shared list/delete helpers avoid duplicated SQL, and the original attendance commit path remains unchanged. Nine new SQLCipher lifecycle cases, five presentation cases, updated positive/negative source guards, and mandatory Core TRX evidence. No new schema bump or dependencies. Require both exact-head workflows before merge. Physical WPF acceptance and final all-four package gates remain unverified.

## Phase 12.08d.4 — final draft route source review and compatibility hardening

Base `603439ccd343670ea59d6a63adee9a09f947287a` (#121; exact-head Core 46073775917 and Release 46073775898 passed, nine shards, 1,162+ distinct tests, real pre-package Windows E2E, development Portable x86 0.0.370-ci acceptance and independent SHA256). Screen_066's original shared route is an owner-only catalogue; the native daily-attendance overlay covers that catalogue and explicit save, new preview restoration and reviewed deletion. Close its source-review gap, not its physical acceptance gate. Native catalogue SQL now limits reads to 10,001 and refuses to return partial rows above the 10,000 bound, with deterministic tie ordering. Native reviewed deletion compares exact ordered decoded person IDs rather than incidental JSON formatting, with owner, timestamp, status, site and range evidence in the same transaction. Legacy WebView action contracts and raw legacy comparison remain unchanged. Malformed, non-array, reordered or changed evidence cannot authorize deletion. Two additional SQLCipher cases bring the dedicated lifecycle gate to 11; static negative guards cover the new comparison and bound. Local SQLite 3.46.1 predicate simulation passed for formatted, reordered, changed, duplicate, malformed and object values; real Windows SQLCipher tests remain mandatory. No new migration or dependencies. Update screen_066 to candidate in the source triage only, with functionalParityVerified=false; the older route review remains historical for other screens. After both exact-head workflows pass, continue the general roster export preview/progress gap (screen_041–043). Manual physical native UI acceptance and four-package gate remain outstanding.

## Phase 12.08e.1 — native roster export: actual workbook progress and cancellation

Base `7b8db0b76fd1809191879ac001c548a55bcb3a67` (#122; exact-head Core 46075189287 and Release 46075189294 passed, all nine Release shards, 1,162+ distinct tests, real Windows E2E, development x86 Portable 0.0.372-ci acceptance and independent SHA256). Compared screen_041–043 manifest and HTML modules with the actual functional-screens.js monthly export flow: the legacy route uses PreviewMonthlyExport, ExportMonthlyWorkbookSet, progress/cancel and output settings. Reuse the existing native monthly preview and canonical MonthlyExcelExportService (no duplicate XLSX writer). Add an optional progress-capable native contract and adapter, linked to the live SQLCipher session revocation and native operation lease. Actual writer row counts drive monotonic 0–99% display; only the verified successful receipt reaches 100%. Reject invalid counters and stale session/filter/generation callbacks. WPF offers an explicit stop request, not a claim of successful cancellation or rollback; a confirmed late publication still returns its actual receipt. Freeze monthly scope and navigation during export and release only on terminal result; logout continues to scrub state and cancel outstanding operations. Keep original preview/confirm and canonical file commit/cleanup unchanged. Five focused presentation cases plus positive/negative source guards and mandatory Core TRX outcomes. No schema or dependency change. The old route triage remains partial: next bind the selected destination and filename, verify the complete consolidated/per-site result list and expose the dedicated general roster entry point. No physical route parity or four-package acceptance asserted; require both exact-head workflows before merge.

### Phase 12.08e.1 — native export operation admission correction

Core run 46076774729, manifest job 140766234780, failed before C# compilation at the existing Phase 4 contract: "Every native task forwarder requires an operation lease". The new ExportExcelAsync forwarding expression delegated directly to ExportWithProgressAsync; the latter held the lease, but the former did not satisfy the explicit admission boundary. Both public async entrypoints now acquire exactly one operation lease and await a private shared ExportMonthlyExcelCoreAsync, which does not admit another operation. This avoids double admission during shutdown/drain while preserving the shared canonical writer, session revocation, progress, cancellation and receipt checks. The existing Phase 4 guard is unchanged. The focused Phase 7 guard now checks both entrypoint boundaries and rejects missing/shared-core delegation or nested admission. A source-level reproduction of the existing Phase 4 regular-expression check found 71 admitted public async entries and 16 admitted forwarders, with zero missing leases. Full Windows compilation, tests, package acceptance and independent SHA256 must pass on the corrected head before merge.

## Phase 12.08e.2 — native roster export: explicit destination and filename review

Base `c0a9cdfdf70112fe92dd5fd57917f0dc7c2d55d4` (#123; exact-head Core 46077139662 and Release 46077139687 passed, all nine shards, 1,162+ distinct tests, real Windows E2E, development x86 Portable 0.0.377-ci acceptance and independent SHA256). Native monthly export reads the canonical configured folder without writing settings; if unavailable, an explicit local selection is required. Native Windows folder picker is bound to the same live preview; user may edit the XLSX name before confirm. Extract the existing filename validation unchanged into a shared Domain policy used by both the native view model and original writer; reject reserved Windows device names, path traversal and invalid extension. Freeze exact destination and name in the confirmed request, revalidate against canonical local folder policy and original writer writability/no-overwrite controls, and verify the primary receipt matches the approved path. The selected folder applies only to the current export, intentionally not to global backup settings or automatic backup scheduling. Retain existing scope, single-admission operation lease, session revocation, progress/cancel and receipt contracts. Nine new presentation cases and mandatory Core TRX outcomes; additional positive/negative source guards. Source-level Phase 4 admission check remains 71 public async entries and 16 forwarders with no missing leases. No schema or dependencies. Full Windows CI still required. Next verify the complete consolidated/per-site result list, then expose the general roster export entry point. Physical route parity and all-four final package acceptance remain outstanding.

## Phase 12.08e.3 — native roster export: complete verified workbook receipts

Base `acb55f4c2a869fa5a1a6d71f32c1b18c2662951f` (#124; exact-head Core 46078729431 and Release 46078729879 passed, all nine Release shards, real Windows E2E, 1,162+ distinct tests, development x86 Portable 0.0.379-ci acceptance and independent SHA256). The native adapter now parses the complete canonical workbook set (single-site or combined plus per-site), checks the exact count, unique site identifiers and paths, primary file/count/scope, local reviewed directory, XLSX extension and actual nonempty non-reparse files, then checks the live session before returning immutable receipt evidence. Presentation independently validates and freezes the list and shows each site's name, person count and file path in a read-only bounded WPF grid. Invalid or missing receipt evidence never reaches 100% completion, and closing/logout clears the list. Site counts must not be summed as distinct persons because historical membership can overlap. The canonical writer refuses page count drift or written-row mismatch before publishing, and rejects changed per-site plan counts, preserving existing attempt-only cleanup. This detects count changes; it is not a new transactional snapshot guarantee against same-count edits. Existing writer, legacy response shape, directory/filename policy, cancellation and single operation admission remain intact. Fifteen new receipt cases and two real SQLCipher count-drift cases, mandatory Core TRX evidence and full Release, plus per-file actual XLSX row-count assertions. Targeted source guard check found no missing new invariants, 71 admitted public async methods and 16 admitted forwarders. No schema/dependency change. Next expose the general roster export entry point and complete source route review for screen_041–043. Physical native route parity and final all-four package acceptance remain outstanding.

## Phase 12.08e.4 — general roster export entry and source route review

Base `e55c5aa57196ce65dfac36b5b57b7ea5bd5207c2` (#125; exact-head Core 46080517254 and Release 46080517364 passed, all nine shards, 1,162+ distinct tests, real Windows E2E, development x86 Portable 0.0.381-ci acceptance and independent SHA256). Review legacy functional-screens.js monthly export flow against native selection, explicit preview/confirmation, reviewed destination/name, real row progress/cancellation and complete verified file receipts. Add general roster export navigation in Administration and Reports to the existing native monthly page with a specific heading and instructions; do not create duplicate screens, services or writers. The entry requires a live permitted role, available monthly export backend, current source page and existing navigation guards (including pending administrative reviews). It only navigates; preview and export remain explicit separate actions. Leaving the monthly page or clearing the session resets the entry marker. No new authority, schema or dependencies. Per-export folder choice deliberately does not persist global backup settings, unlike the legacy picker; exact visual parity remains unverified. Four new navigation test cases plus Core TRX gate and positive/negative source guards. Focused source checks passed; existing 71 async/16 forwarding operation admission checks still show no omissions. Source-review screen_041–043 are now candidates, not physically verified: current inventory 60 candidates, 7 partial, 2 historical gaps (044/045 were subsequently implemented, but still require their own updated source-review evidence); all 69 retain functionalParityVerified=false. Next reconcile the roster management entry and historical column-layout triage (036/044/045) before continuing remaining partial routes. Require both exact-head Windows workflows and all mandatory gates before merge; final four packages and physical acceptance remain outstanding.

## Phase 12.08f.1 — roster management entry and column layout source review

Base `a853c6927861861d058aeb3e666e6f11a6b802c0` (#126; exact-head Core 46082099902 and Release 46082099968 passed, all nine shards, real Windows E2E, development x86 Portable 0.0.383-ci acceptance and independent SHA256). Compare the original Rosters, RosterLayout and AddOrEditColumn routes with the native administration surface and canonical RosterColumnStructureService. Group the existing import, import history, general export and layout commands under one roster management heading without duplicating command handlers or changing authority. The existing native layout editor already provides manager-only inventory, add/edit/deactivate, exact metadata evidence, confirmation, audited canonical writes, preserved values and session cleanup. Tighten native validation to require contiguous active positions while permitting historical retired positions, and reuse the existing ArabicTextNormalizer for nonempty and duplicate caption checks, matching canonical writer behavior. No automatic repair of malformed historical definitions; read/review fails closed. Two new unit tests, required Core TRX outcomes and expanded positive/negative source guards, including exactly one of each grouped command. Targeted source checks passed; actual WPF/Windows compilation and all CI gates remain required. Move screen_036/044/045 to source candidates only. The updated inventory has 63 candidates and 6 partial routes, all 69 retain functionalParityVerified=false. Remaining source gaps: 012, 054, 064, 065, 067, 069. Next compare removal-from-strength semantics (screen_012) with existing separation/archive and authorization paths; do not introduce destructive deletion. No schema or dependency changes. Final physical route acceptance and four-package gate remain outstanding.

## Phase 12.08f.2a — native removal-from-force: canonical preview evidence

Base `23d9da53fb4735b0e78d0669bf19ec50df5ba8ae` (#127; exact-head Core 46083454928 and Release 46083454916 passed, nine shards, 1,162+ distinct tests, real Windows E2E, development x86 Portable 0.0.385-ci acceptance and independent SHA256). Screen_012 is the original PreviewArchivePersons/ArchivePersons flow through RosterAuthorizedCommands, not the separation workflow: archive sets OrganizationalStatus=4, closes the active membership prospectively and suspends linked accounts; separation records its own movement and status=3. Preserve this distinction, all immutable historical records and original commit restrictions. Canonical preview now reports existing commit blockers for non-active-force status and missing eligible earlier-started open assignment (including same-day membership); response shape and commit behavior are unchanged. Add a native preview-only contract and production adapter with one operation lease, canonical live manager authorization, linked session revocation, bounded 1–100 unique members, immutable ordered candidate/individual revision evidence, date and token checks, aggregate revision consistency, and whole-batch refusal of approval when any blocker is present. Preview can issue a canonical token but does not change roster or commit removal. Three new unit and three SQLCipher eligibility cases, required Core TRX outcomes and positive/negative source guards. Targeted source checks passed; all 72 async/16 forwarding operation admission boundaries verified. No schema/dependencies. Screen_012 remains partial: next connect the explicit selection/review/commit UI and canonical receipt validation, with no automatic retry or hard deletion. Current inventory 63 source candidates, 6 partial; all 69 require physical acceptance. Both exact-head Windows workflows and mandatory gates required before merge, and final four-package acceptance remains separate.

## Phase 12.08f.2b — native removal-from-force: explicit approval and canonical commit

Base `003b5e3e783ded7e6e17485d2a796aa6d246e954` (#128; exact-head Core 46084907192 and Release 46084907186 passed, all nine shards, real Windows E2E, 1,162+ distinct tests, development x86 Portable 0.0.387-ci acceptance and independent SHA256). Extend native removal preview with session nonce evidence and typed immutable receipt. The new adapter admits exactly one operation, rechecks manager role/live principal, requires the original eligible ordered preview, explicit bounded reason and unique operation ID, links cancellation to session revocation, and calls only RosterAuthorizedCommands.RemoveAsync. Canonical archive transaction now checks explicitly supplied ordered individual reviewed versions against its existing token-bound evidence; legacy callers omitting that optional field retain existing behavior. Equal-sum substitutions are rejected before any mutation. The native presentation state machine opens only exact current-page active rows, starts with zero selected, requires two explicit acknowledgements (reviewed identities and linked account suspension), invalidates approval on changed selection/reason/date/session, and accepts only the exact ordered archive receipt and token/date. Ambiguous result blocks further attempts in the same session, with no automatic retry; stale selection handles cannot affect a new review. Session revocation suppresses late receipt; an administrator archiving their own linked person may lose the session after canonical commit and must reconcile from another authorized account. Four new unit cases and one real SQLCipher case; mandatory Core TRX and independent positive/negative source guards. Focused source checks passed, 73 async and 16 forwarding operation admission boundaries all compliant. No schema or dependencies changed. This slice supplies the tested-in-CI-pending presentation/commit implementation, not yet a reachable WPF control; next wire administration selection, modal XAML and navigation/logout cleanup, then reconcile screen_012. Inventory remains 63 source candidates and 6 partial; all 69 retain functionalParityVerified=false. Both exact-head Windows workflows and all mandatory gates required before merge; final four-package/physical acceptance outstanding.

## Phase 12.08f.2b — native explicit removal-from-force confirmation

Base `003b5e3e783ded7e6e17485d2a796aa6d246e954` (#128; exact-head Core 46084907192 and Release 46084907186 passed, all nine Release shards, real Windows E2E, development x86 Portable 0.0.387-ci acceptance and independent SHA256). Complete native current-page selection (1–100, none preselected), mandatory reason, exact session-bound preview, whole-batch blockers, explicit identity review and separate acknowledgement of linked-account suspension, and one original atomic ArchivePersons commit via RosterAuthorizedCommands. Canonical commit checks explicit reviewed individual versions against token evidence without changing legacy callers that omit them. Exact receipt IDs/date/token are verified and frozen. No hard deletion, no separation movement, no automatic retry after ambiguous outcome; refresh on closing after an attempted commit, clear on logout, block competing personnel actions and scope/navigation while review is open. The original archive eligibility, including no same-day assignment closure, remains unchanged. Four new native commit tests and one SQLCipher explicit-version forgery regression, mandatory Core TRX and source guards. Targeted admission checks: 73 async and 16 forwarding entries, no missing leases. Screen_012 source candidate; inventory 64 candidates, five partial, all functionalParityVerified=false. No schema/dependency changes. Next compare screen_054 settings (including automatic monthly export) against original settings. Full Windows compilation and tests on this head, physical acceptance and final four packages remain mandatory.

## Phase 12.08g.1 — native settings: saved automatic monthly Excel overview

Base `bea899cf8c7be7b8851390ef107e790b54c688d8` (#129; exact-head Core 46088034843 and Release 46088034771 passed, nine shards, real Windows E2E, x86 development Portable 0.0.394-ci and SHA256). Reuse `SettingsReadBackupService.OverviewAsync` and its existing `autoMonthlyExcel` evidence to show saved enablement, time, directory, last successful date and last failure in screen_054. Typed validation rejects invalid time/date or enabled empty directory; disconnected paths remain readable, and the existing overview session binding hides revoked session evidence. No settings mutation, no scheduler startup, no new dependencies or schema. Added unit cases and fail-closed static contract plus negative mutations. Screen_054 remains partial; configuration and single-owner native scheduler lifecycle are separate next slices. Inventory 64 source candidates, five partial, all 69 functionalParityVerified=false. Windows CI pending on this head; final four packages and physical acceptance remain outstanding.

## Phase 12.08g.2 — native reviewed automatic monthly Excel configuration

Base `f7ac543838ad56c61ca641dc7dfa99c7a92ce2a7` (#130; exact-head Core 46104271850 and Release 46104271943 passed, all nine shards, actual Windows E2E, x86 development Portable and SHA256). Add administrator-only native review, Windows folder picker, explicit enable/disable/time/directory confirmation, one admitted session-linked canonical configuration call, transaction-local optional expected configuration comparison (legacy payloads unchanged), receipt and read-back verification. Reject stale configuration before writes and prevent repeat after uncertain results. No scheduler startup, no database schema or dependency changes. Three unit cases and a SQLCipher stale/replay regression, expanded fail-closed source checks. Screen_054 remains partial until native single-owner scheduler lifecycle and physical acceptance; all 69 retain functionalParityVerified=false. CI pending, do not merge before exact-head Core and Release pass.

## Phase 12.08g.3 — native host monthly Excel scheduler lifecycle

Base `976f7f3345308a89c10f00e5e290936b2f270efb` (#131; exact-head Core 46108466519 and Release 46108466524 passed, nine shards, actual Windows E2E, x86 development Portable and SHA256). Link exact original AutomaticMonthlyExcelSchedulerService source, use existing NativeAutomaticSchedulerGate and recovered host database, start once after native initialization, stop all three schedulers and admitted foreground operations before disposal/restore/reset. Shared per-database service gate serializes configuration with active export, preventing old configuration success after new configuration save. Original schedule, opt-in defaults and closed-period behavior remain unchanged. Add real SQLCipher scheduler startup/export/drain test and static positive/negative lifecycle contracts. Screen_054 remains partial pending full original settings comparison; 64 candidate/5 partial, no physical parity claim. CI pending. No schema/dependency changes; final four packages outstanding.

## Phase 12.08g.4a — native settings attendance policy readback

Base `a102369fb32c303ae3e97b69917a1097d5778734` (#132; exact-head Core 46111817701 and Release 46111817733 passed, nine shards, Windows E2E, development x86 Portable and SHA256). Compared legacy admin-settings.js renderSettings: account/logout/version, shared output folder, backup schedule/retention/manual backup, monthly Excel, integrity, backup inspection/restore/reset have native surfaces. Missing group: GetAutoAttendancePolicy, GetActiveAttendanceStatuses and three independent writes (SetAttendanceSchedule due, SetAttendanceSchedule lock, SetAutoAttendanceDefaultStatus). This slice adds typed read-only due time, lock time and configured/unconfigured default status from original policy service, manager-only canonical read and session recheck. Reject impossible configured evidence; never silently substitute a default or change attendance. Two new unit cases, expanded positive/negative source contract. Next: independent reviewed canonical writes and active eligible status selection, never revive combined writer. Screen_054 remains partial (64 candidates/5 partial, all 69 functionalParityVerified=false), screen_069 also awaits comparison. No schema/dependency or scheduler changes; exact-head CI and physical acceptance pending.

## Phase 12.08g.4a follow-up — screen_054 parity audit and scheduler status wording

Base `a102369fb32c303ae3e97b69917a1097d5778734` (#132; exact-head Core 46111817701 and Release 46111817733 passed, nine shards, 1,162+ test coverage guard, Windows E2E and development x86 Portable 0.0.401-ci acceptance and independent SHA256). Full customer packages and clean-machine acceptance remain outstanding.

Compared the original `src/AlTamam.WebUI/assets/js/admin-settings.js` renderSettings function with `NativeSectionTemplates.xaml`, `NativePageViewModels.cs`, `NativeManualBackupView.xaml`, `NativeSettingsOverview.cs` and `NativeDashboardContinuationContracts.cs`. This is source-level triage, not behavioral parity or a release claim.

| Legacy settings area | Native evidence / remaining work |
| --- | --- |
| Account and version | Overview and Diagnostics bindings; verify shell logout and role visibility in physical tests. |
| Automatic attendance time, daily lock time and default status | PR #134 now exposes typed manager-only due time, lock time and configured/unconfigured fallback from GetAutoAttendancePolicy. Remaining: active eligible status choices excluding STS-LEAVE and STS-PERMISSION; reviewed independent SetAttendanceSchedule and SetAutoAttendanceDefaultStatus writes with per-field receipts, live authorization and stale-state handling. Preserve original defaults and scheduling logic. |
| Shared output directory and verified manual backup | NativeManualBackupView exposes folder selection, confirmation and verified receipt; verify unavailable-folder recovery and original shared Excel output semantics. |
| Automatic backup | Native schedule review and original host scheduler; verify role, time and retention boundary cases physically. |
| Automatic monthly Excel | Native settings state, reviewed configuration and original host scheduler. Corrected outdated overview warning to distinguish saved settings, scheduler lifecycle and actual export success; current status text required in existing fatal guard. |
| Database integrity | Diagnostics check and information view; verify read-only behavior on actual Windows. |
| Backup inspection, restore and reset | Native inspection/preview and guarded recovery/reset actions; preserve stricter canonical activation authorization and confirm physical paths separately. |

No schema, dependencies, role policy, scheduling logic, package workflow or production switch changed. Screen_054 stays partial; 64 candidate/5 partial, all functionalParityVerified=false. Original PR #133 runs 46114767185 (Release) and 46114767192 (Core) failed the Phase 4 static guard because the old warning was still required alongside the new wording; all nine Release shards and Windows E2E passed. PR #134 passed exact-head Core 46114777328 and Release 46114777345 and was squash-merged as `afca76409c22ae346b6319a09035553fa37e74bf`. This reconciliation preserves all #134 changes and #133 source comparison, replaces the obsolete required token rather than adding a contradictory condition, and adds a negative mutation for the new wording. New exact-head CI pending. Do not mark route accepted until remaining policy controls and physical comparison complete.

## Phase 12.08g.4b.1 — independent native attendance clock writes

Base `900bd0a67a535de63db18cdcaf86b1b406454ed3` (#133 exact-head Core 46116308813 and Release 46116308819 passed, nine shards, Windows E2E, x86 development Portable and SHA256). Add explicit reviewed due/lock edits, one canonical SetAttendanceSchedule call per intent, optional transaction-local expectedValue guard preserving legacy requests, audit receipt and readback, session cancellation and uncertain-result lock. Native review blocks overview refresh and navigation; update old Phase9 exact invariant and add negative mutations. Tests cover independent clock writes, stale/replay and role/receipt failures. Default-status selection/write remains next. Screen_054 and 069 remain partial, physical acceptance pending, no schema/dependency/scheduler changes. CI pending.

## Phase 12.08g.4b.2 — reviewed native default attendance status

Base `7f5d402f373c2f57b790d64a7f395be5ff356d4b` (#135 exact-head Core 46117841772 and Release 46117841764 passed, nine shards, Windows E2E, x86 development Portable and SHA256). Manager-only canonical active-status list, exclude STS-LEAVE and STS-PERMISSION, explicit reviewed choice, original SetAutoAttendanceDefaultStatus, optional transaction-local expectedDefaultStatusId (including null) and expectedStatusName checks, audit receipt/readback and session cancellation. Independent from both clock settings; no attendance mutation. Add unit and SQLCipher stale/replay regressions and Phase4/9 guards. Screen_054 remains partial pending complete behavioral comparison; no physical parity claim. No schema/dependency/scheduler changes. CI pending.

### Phase 12.08g.4b.2 — CI correction

Failed exact head `71ec7a641abe8aa527cf0f350170b45605fb7c0a`: Core 46122686655 and Release 46122686619 both stopped at Phase3 guard: Forbidden native write or unapproved preview in reader: SetAsync(new JsonObject. All nine Release shards and Windows E2E passed; packaging correctly skipped. The Phase3 shared-reader ban predated the reviewed default-status setting. Scope exception to the exact approved invocation inside SaveDefaultStatusAsync, require role/session/receipt/readback evidence, retain all other forbidden scans, add five negative mutations for injection outside writer, payload and security drift. No production code, schema or CI gate changes. Fresh exact-head Core/Release mandatory before merge.

## Phase 12.08g.5a — settings integration concurrency guard

Base `a9949c36184735c6d3c87201919b355701d9c2d1` (#136 corrected exact-head Core 46146495796 and Release 46146495791 passed; nine shards, Windows E2E, development x86 Portable, SHA256). Comparison of original settings and native screens identifies a shared-page concurrency gap: overview refresh formerly guarded only six reviews, omitting diagnostic integrity and catch-up/historical/policy work. Use the existing full Settings.IsReviewOpen gate and require the settings page to be current; reject a duplicate in-flight overview refresh; prevent catch-up/policy/historical entry during overview loading. Preserve read-only diagnostics, all existing writes and permissions. Add unit regression for overlapping refresh and diagnostic snapshot preservation; update Phase4 and Phase9 guards without dropping individual review checks. Screen_054 still partial pending remaining behavior comparison and physical acceptance. No schema, dependency, scheduler, or packaging changes. CI pending.

Preserve the administration-to-historical shortcut by awaiting the actual settings-entry read, then rechecking the exact session, current page, same entry task and authorization before opening; add delayed read and logout regression in existing Phase10 tests and update Phase7 guard. This avoids a navigation regression introduced by the stricter loading gate.


## Phase 12.08g.5b — settings refresh admission and observer reentrancy

Base `6c301c4e46ee36cdf4eeb2b6f871807a34a869bd` (#137 exact-head Core 46151696886 and Release 46151696900 passed, nine shards, real Windows E2E, development x86 Portable acceptance and independent SHA256). The old RefreshAsync called Clear(), which published PropertyChanged while the loading gate was false. A synchronous observer could start a competing refresh or review before admission. Publish the generation, cleared snapshot and loading gate together before notification; recheck generation, cancellation and session after notification and before invoking the existing read-only backend. Add two unit regressions (three cases) and ordered fail-closed source checks, including negative mutations. No changes to canonical data, role policies, schema, scheduling, dependencies or packaging. Focused source-order checks passed; full exact-head Windows CI pending. Screen_054 remains partial; physical acceptance and final four-package release remain outstanding.

## Phase 12.08g.5c — theme write admission after synchronous notification

Base `210f632ea20d119f320242022544ddc34d0e2006` (#138 merged after exact-head Core 46153092760 and Release 46153092709 passed, nine shards, Windows E2E, development x86 Portable acceptance and independent SHA256). Prepared on the tested #138 head before its merge; no additional base changes. Keep the existing saving gate, move notification inside the protected try/finally and recheck generation, session identity and cancellation before invoking the canonical theme writer. Three regression cases cover clear, session replacement and cancellation during observer notification; ordered source guard and negative mutations detect admission drift. No database, schema, dependency, role, scheduler or packaging changes. Require fresh exact-head Windows Core/Release and mandatory development packaging acceptance before merging this slice. Screen_054 physical parity remains pending.

## Phase 12.08g.5d — diagnostics admission after synchronous notification

Base `9a12cd2d89f581cca9780cd9e794377e2f073161` (#139 merged after exact-head Core 46155618800 and Release 46155618910 passed, nine shards, Windows E2E, development x86 Portable acceptance and independent SHA256). Both diagnostics commands now notify inside the protected try/finally and recheck generation, session identity and cancellation before dispatching their existing read-only backend operations. Six regression cases cover clear, session replacement and cancellation for each command; ordered source guard and negative mutations protect admission. Preserve prior verified program information on a cancelled integrity check without retaining an integrity result. No schema, database writer, dependencies, permissions, scheduling or packaging changes. Full exact-head Windows CI pending; Screen_054 remains partial and physical acceptance and final four packages outstanding.

## Phase 12.08g.5e — reviewed settings write admission

Base `dc39304b559282fef10923c1c4e45573dc84e4ac` (#140 merged after exact-head Core 46157240648 and Release 46157240657 succeeded, nine shards, Windows E2E, development x86 Portable and independent SHA256). Harden reviewed monthly export, attendance clocks and default status against synchronous observer invalidation between confirmation and dispatch. Recheck generation, live session, exact snapshot and cancellation inside protected try/finally; known pre-dispatch cancellation or stale snapshot clears the prepared intent, requires reload and is not classified as an ambiguous commit. Preserve existing post-dispatch receipt checks and no-repeat behavior. Twelve regression cases and ordered source guards with negative mutations. No schema, role, scheduler, backend or dependency changes. Full exact-head Windows CI pending; Screen_054 remains partial until physical acceptance and final all-four package gates.

## Phase 12.08g.5f — backup operation admission after notification

Base `43046b46a11c3ae7b82ce0ab538b5fd76ea1d582` (#141 exact-head Core 46161174558 and Release 46161174524 passed, nine shards, Windows E2E, development x86 Portable and SHA256). Harden manual backup, shared output directory, automatic backup configuration, backup inspection and restore preview against synchronous observer invalidation before dispatch. Known pre-dispatch cancellation or stale review is not an ambiguous commit; preserve prior uncertain schedule intent and explicit identical retry restrictions. Inspection cancellation invalidates evidence and comparison; no restoration or destructive operation added. Nineteen regression cases and ordered source guards with negative mutations. No schema, permissions, dependencies, scheduler or packaging changes. Full exact-head Windows CI pending; Screen_054 remains partial, final physical acceptance and four-package release outstanding.

## Phase 12.08g.5g — historical and emergency policy admission

Base `7695ccead27072b5e9ba7c4ac240928f751fd5dc` (#142 exact-head Core 46162678990 and Release 46162678948 passed, nine shards, Windows E2E, development x86 Portable and SHA256). Protect catch-up preview/commit, exceptional correction policy write, and historical person search/period read against observer invalidation before dispatch. Preserve previous uncertain intent on cancelled retry; first pre-dispatch cancellation revokes approval without implying a write. Historical lookup also rechecks child-review scope lock. Eighteen regression cases and ordered source guards with negative mutations. No schema, permissions, dependencies, canonical writers or packaging changes. Full Windows CI pending, Screen_054 remains partial and physical acceptance/four-package release outstanding.

## Phase 12.08g.5h — individual and range correction admission

Base `974ae8f6a66e41c36c1fb00a13a6b88c954033a7` (#143 exact-head Core 46164825447 and Release 46164825401 passed, nine shards, Windows E2E, development x86 Portable and independent SHA256). Protect status catalogue, preview and commit for individual and range correction after synchronous observer notification. Recheck generation, session, exact historical context and cancellation before dispatch; a first cancelled/stale confirmation revokes approval and requires reload, while an earlier uncertain commit retains its exact retry intent. Eighteen new regression cases and ordered source guards with negative mutations. No schema, role, dependency, canonical writer, scheduler or packaging changes. Full exact-head Windows CI pending. Progress reporting: 64/69 source-review candidates (92.75%), 5/69 partial, 0/69 individually verified physical parity; no weighted whole-project completion percentage established. Screen_054 remains partial; final all-four package gates outstanding.

## Phase 12.08g.6a — settings folder recovery and modal selection evidence

Base `c230b8be4f6369c59d47c59d5be3db4648d0def9` (#144 exact-head Core 46166542240 and Release 46166542382 passed, nine shards, Windows E2E, development x86 Portable and SHA256). Compared legacy renderSettings folder recovery and native settings surfaces: add explicit unavailable shared-folder recovery guidance without automatically opening or writing; retain reviewed folder change. Bind Windows backup file/shared folder selection to original live identity, exact settings snapshot and page clear generation, single-use; bind monthly folder selection to original review generation, identity, snapshot, directory and prepared intent. Detached views ignore late modal results. Fourteen regression cases and source guard negative mutations. No new dependencies, schema, permissions or canonical writer changes. Full exact-head Windows CI pending. Source-review 64/69 candidates (92.75%), five partial, 0/69 individual physical parity recorded. Screen_054 remains partial; final clean-machine four-package acceptance outstanding.

### Phase 12.08g.6a — CI compatibility correction

Runs 46168710763 (Release) and 46168710812 (Core) failed the Phase 9 monthly/audit static contract because two obsolete direct picker calls were still required. Nine Release shards, coverage verification and real pre-package Windows E2E passed; packaging and Core tests were correctly withheld. Align the Phase 9 contract with the session/snapshot-bound single-use selection methods, require capture before modal dispatch and loaded-view validation afterwards, and explicitly reject the former direct calls as bypasses. Targeted source checks and 13 negative mutations passed; 11 subsequent guard files were checked for the obsolete calls. Full fresh exact-head Windows CI remains required; no production code or gate removal in this correction.

## Phase 12.08g.6b — atomic settings close and readback admission

Base `6ebbc9618a4a718f691ef67de121801d5bd766b0` (#145 corrected exact-head Core 46182063283 and Release 46182063324 passed, nine shards, Windows E2E, development x86 Portable acceptance and independent SHA256). Five settings review close paths previously notified observers before refreshing saved evidence. Share one guarded close/readback transition; discard stale snapshot silently before close notifications and keep competing commands blocked until readback admission. Cancelled refresh leaves no obsolete settings snapshot, and page clear prevents a stale close continuation. Ten regression cases cover successful and cancelled readback for backup folder, automatic backup schedule, monthly export, attendance clock and default status. Ordered source guards and negative mutations. No schema, role, dependency, canonical writer, scheduler, UI layout or packaging changes. Full exact-head Windows CI pending. Source-review 64/69 candidates (92.75%), 5 partial, physical parity and final four-package acceptance outstanding.

## Phase 12.08g.6c — historical child close/readback admission

Base `ba265dfddabc7bdfc70d5066878eff33e31d3c38` (#146 exact-head Core 46248060183 and Release 46248060215 passed, nine shards, Windows E2E, development x86 Portable and independent SHA256). Apply atomic close/readback to historical single-day and range correction: revoke period evidence silently under parent scope lock before child close notifies, block reentrant edits or child reopen, skip reread after page clear, leave evidence empty after cancellation. Preserve uncertain commit close lock and canonical correction services. Six regression cases and ordered source guard mutations. No schema, role, dependency, scheduler, layout, writer or packaging changes. Full exact-head Windows CI pending. Source-review 64/69 candidates (92.75%), five partial; physical parity and final four-package acceptance outstanding.

### Phase 12.08g.6c — Phase 7 CI contract correction

Core run 46250762283 and Release run 46250762180 failed the Phase 7 monthly roster source guard because it required the former Historical.Open scope callback and InvalidateEvidence call. All nine Release shards, coverage verification and real pre-package E2E passed; Core tests and packaging were correctly withheld. Update the Phase 7 guard to require both child close paths, parent scope lock, silent evidence revocation before close, generation check and reread; add negative mutations and explicit wrong-order rejection. Focused source checks: positive baseline and 12 negative cases passed; 30 downstream guard files checked for obsolete calls. Full fresh exact-head Windows CI remains required. No production code or workflow gate changes in this correction.

## Phase 12.08g.6d — explicit typed shared output folder

Base `28bb8652dc54fd96f38dc884318bf606b30642d5` (#147 corrected exact-head Core 46260525662 and Release 46260525618 passed, nine shards, Windows E2E, development x86 Portable and independent SHA256). Restore the legacy settings option to type a shared backup/Excel path manually; keep the Windows folder picker. A draft is tied to exact settings snapshot and live identity, revoked on refresh/clear/session change, and admitted only through the existing folder selection/review path. No writes before explicit confirmation. Canonical service remains responsible for safe destination validation. Six new regression cases for three authorized roles and three draft invalidations plus invalid input checks; focused source invariants and negative mutations. No new files, dependencies, schema, roles, scheduler, canonical writer or packaging changes. Full exact-head Windows CI pending. Route review remains 64/69 (92.75%); Screen_054 and four other partial routes need final behavioral/physical acceptance.

## Phase 12.08g.6e — monthly export schedule disable and review parity

Base `eb8b3a563dcf9effdad01ef0d0dc1cae72bb89c6` (#148 exact-head Core 46262815061 and Release 46262815056 passed, nine shards, Windows E2E, development x86 Portable and independent SHA256). Match the original configuration service's ability to disable a schedule with its unchanged unavailable saved directory, including a legacy relative path; changed invalid paths remain rejected and canonical service still validates enabled destinations. Explain managed monthly workbooks/catch-up and non-deletion on disable in the reviewed UI. A modal folder result now also binds to a monotonically changing draft revision, rejecting time/enable edits and edit/revert before return. Five added regression cases plus targeted guards. No schema, role, dependency, scheduler, writer or packaging changes. Full exact-head Windows CI pending. Source-review remains 64/69 (92.75%); five partial, physical parity and final four-package acceptance outstanding.

## Phase 12.08g.6f — independent database integrity action

Base `888fc17409be2e0a0ab86e161507d2fbdc39601b` (#149 exact-head Core 46264205724 and Release 46264205733 passed, nine shards, Windows E2E, development x86 Portable and SHA256). Match the legacy independent integrity check: no prerequisite program metadata read, retain existing operation and role gates. Independently bind the integrity result to the initiating live identity, discard on clear/replaced session, expose result outside metadata-dependent XAML panel. Five added regression cases and source guard mutations. Existing canonical integrity backend unchanged. No new files, schema, dependencies, roles, scheduler, writer or packaging changes. Full exact-head Windows CI pending. Source-review remains 64/69 (92.75%), five partial, physical parity and final four-package acceptance outstanding.

## Phase 12.08g.6g — settings account and source review closure

Base `68c22d0a1d022f655b2e80d161941148d7319fc6` (#150 exact-head Core 46269773154 and Release 46269773145 passed, nine shards, Windows E2E, development x86 Portable and SHA256). Restore the account-panel logout shortcut using the existing shell command (no alternative revocation path); show product name and role-specific status based on current verified overview rather than obsolete conversion guidance. Three regression cases and source guard mutations. Screen_054 source comparison now identifies all legacy settings surfaces (see PHASE12_ROUTE_REVIEW.json for deliberate reviewed-flow differences); candidate only, not physical parity. Pending physical role-by-role acceptance: login/logout, folder selection and recovery, independent saved writes and readback, scheduling, integrity, backup inspection/restore/reset and theme. Candidate count 65/69 (94.20% rounded), four partial: 064,065,067,069. Next source review: screen_069 durable scheduler policy/configuration and diagnostics. No new files, schema, dependency, role, scheduler, canonical writer or packaging changes. Full fresh exact-head Windows CI required; productionSwitchAllowed remains false, all functionalParityVerified remain false.

### Phase 12.08g.6g — settings session-status regression correction

Runs 46271071535 (Release) and 46271071538 (Core) passed source preflight; real Release E2E passed. Phase 03 xUnit failed Settings_status_and_connection_follow_live_authorized_session: the new status text lost the distinction between a live supervisor without administrative permission and a disconnected session when only administrative review backends were attached. Core reported 831/832 passed; other Release shards were cancelled and packaging skipped. Restore live-actor and service-specific fallback branches after the verified overview/readability branches, without obsolete conversion guidance. Preserve the original failing test unchanged; add three cases for catch-up only, policy only and both, including logout and no writes. Add targeted static guards. No role, canonical service, database, scheduler or CI gate changes. Fresh exact-head Windows CI required before merge; 65/69 candidate source review remains provisional in this PR.

## Phase 12.08g.7a — scheduler route review and current clock evidence

Base `2f2508449e151d17afbc86cd72e8bdc18c0d322a` (#151 corrected exact-head Core 46272097686 and Release 46272097782 passed, nine shards, real Windows E2E, development x86 Portable and SHA256). Screen_069 legacy HTML is a route alias to the settings configuration workflow, restricted to administration; the native host reuses the original EightPmSchedulerService, and Screen_054 provides reviewed independent due/lock/default writes. Strengthen dashboard display-only due clock: sequence policy reads, clear old evidence before notification, bind display to live identity, discard superseded/cleared/cancelled success and failure, and use the roster read lifetime when loading policy. Nine regression cases, source contract mutations. No scheduler implementation, database, roles, writer, layout, dependencies or packaging changes. Screen_069 remains partial until remaining route and diagnostic comparison is complete; 65/69 source candidates (94.20%), four partial, no physical route acceptance asserted. Fresh Windows CI required.

## Phase 12.08g.7b — configured fallback notice and scheduler source review closure

Base `73201f38f9835b33dafaebaf91aeaeefe7b36c93` (#152 exact-head Core 46273427489 and Release 46273427776 passed, nine shards, Windows E2E, development x86 Portable and SHA256). Use existing canonical policy Configured flag in the dashboard to distinguish an unconfigured fallback from policy read failure; explain that people without valid previous status may remain unprepared. Keep countdown independent and clear the notice on read invalidation, error, clear and session replacement. Six regression cases and source guard mutations. Screen_069 candidate only: legacy administration-only settings alias, native independent reviewed configuration, original scheduler startup/drain and read-only clock surfaces identified. Runtime failure/retry, closure, rollback, catch-up and physical interactions remain to verify. 66/69 source candidates (95.65%), three partial (064,065,067). No changes to scheduler engine, schema, dependencies, permissions, writers or packaging; productionSwitchAllowed and all physical parity flags remain false. Fresh exact-head Windows CI required.

## Phase 12.08g.8a — person picker profile admission

Base `ae6cddcdbeb51495dc4f7c9d93779d6552d62227` (#153 exact-head Core 46275088722 and Release 46275088686 passed, nine shards, Windows E2E, development x86 Portable and SHA256). Begin Screen_064 comparison: standalone legacy PersonPickerAndSearch is a read-only SearchPersons surface; feature-owned native directory/profile, group and historical pickers must preserve their original scope and authority. The native personnel profile now rechecks generation, current session, cancellation and current row after synchronous UI notification before backend dispatch; clear replaced session on late success/failure and close cancelled profile. Six regression cases and ordered source guard mutations. Existing canonical read service unchanged. No new files, permissions, schema, dependencies, scheduler, UI layout or packaging changes. Fresh exact-head Windows CI required. Screen_064 remains partial pending full shared-scope comparison; 66/69 source candidates (95.65%), three partial, no physical route acceptance claimed.

## Phase 12.08g.8b — person picker roster refresh admission

Base `d38a934e6dbeb5a2f785b15454aab357beee0960` (#154 exact-head Core 46276836397 and Release 46276836279 passed, nine shards, Windows E2E, development x86 Portable and SHA256). Revoke old roster rows and connectivity before child-close notifications; recheck generation, session and cancellation after UI notifications and each canonical read, including after catalogue publication. Do not dispatch stale reads; scrub replaced session on late success/failure and clear loading on cancellation. Nine added regression cases and ordered source guards. Existing canonical query, role, schema, scheduler, dependencies, layout and packaging unchanged. Full fresh Windows CI required. Screen_064 remains partial pending complete shared-scope comparison; 66/69 source candidates (95.65%), three partial; physical acceptance remains unverified.

## Phase 12.08g.8c — group picker and report request admission

Base `ead509a01a0084f7931cebdc0b359a8352f3bd03` (#155 exact-head Core 46278261500 and Release 46278261499 passed, nine shards, Windows E2E, development x86 Portable and SHA256). In Screen_064 feature-owned group selection, validate page-request identity and original roster scope after result invalidation/notifications, and report request generation, identity, selection and cancellation after loading notifications. Revoke stale report evidence before Excel child-close notifications; scrub replaced session on late failure/success. Eleven regression cases and ordered source guards. Preserve canonical readers, explicit 100-person cap, cross-page selection and source ordering. No new files, roles, schema, dependencies, scheduler, UI layout or packaging changes. Full fresh Windows CI required. Screen_064 remains partial until explicit shared-scope comparison is complete; 66/69 source candidates (95.65%), three partial. Physical and all-four package acceptance outstanding.

## Phase 12.08g.8d — standalone unified person lookup and source review closure

Base `63b6088914b2e55fd3a0edb6324956c9ec201bae` (#156 exact-head Core 46279588864 and Release 46279588843 passed, nine shards, Windows E2E, development x86 Portable and SHA256). Screen_064 legacy standalone SearchPersons uses nonempty search up to 100 characters, 50 rows, all standard roles including Supervisor, all organizational statuses, no caller approval. Native manager directory/historical pickers alone did not cover this scope. Add a separate read-only Dashboard panel, original SearchPersonsAsync(term,50,ct,activeOnly:false) with durable session checks before/after, no mutation/selection handoff. Clear on navigation/logout, invalidate on text edits, discard late results. Ten regression cases plus source guards. Existing feature-owned selection and permissions unchanged. One necessary new C# source file; no schema, dependency, scheduler, writer or packaging change. Screen_064 source candidate only; 67/69 (97.10%), two partial (065,067). Physical role-by-role and all-four package acceptance remain outstanding; productionSwitchAllowed false. Fresh exact-head Windows CI required.

## Phase 12.08g.9a — confirmation and warning request admission

Base `cc324defd950a6751d7c0605724813471ca4e072` (#157 exact-head Core 46281149741 and Release 46281149766 passed, nine shards, Windows E2E, development x86 Portable and SHA256). Screen_065 standalone legacy HTML is an empty shared component; actual behavior is feature-owned confirmation (attendance-ui.js uses reviewed canonical preview and explicit confirm, stable operation ID on ambiguous replies). Native attendance review now checks generation, live identity and cancellation after UI notification before choices, preview, confirm and draft dispatch. Undispatched cancel does not create an ambiguous write or consume draft attempt; cancelled explicit retry preserves the existing token/operation ID/error. Scrub invalid session; keep confirmed receipt semantics. Correct obsolete draft guidance: complete leave/permission range draft already supported. Thirteen regression cases, ordered source guards. No new files, schema, roles, dependencies, scheduler, canonical writers or packaging changes. Screen_065 remains partial until all shared confirmation surfaces compared; 67/69 source candidates (97.10%), two partial. Fresh Windows CI required; physical and all-four package acceptance outstanding.

## Phase 12.08g.9b — personnel confirmation admission

Base `c16dcd389577bbff474715dfb606da1abb6ffdbb` (#158 exact-head Core 46282507009 and Release 46282506971 passed, nine shards, Windows E2E, development x86 Portable and SHA256). Harden one-person internal/external transfer, dismissal and roster archival preview and confirmation: recheck generation, live original roster, cancellation and reviewed intent after UI notifications; mark attempted only immediately before dispatch. Undispatched invalidation closes safely without locking the same session; dispatched uncertain responses retain conservative no-replay policy. Preserve canonical five-second dismissal delay and both archival acknowledgements. 24 parameterized regression cases and ordered source checks. Existing canonical services, roles, schema, dependencies, scheduler, layout and packaging unchanged. Screen_065 remains partial pending remaining shared-surface comparison; 67/69 candidates (97.10%), two partial. Fresh exact-head Windows CI required; physical acceptance outstanding.

## Phase 12.08g.9c — batch movement confirmation and stale selection admission

Base `e228f6209be8f146333ded2e23c9279025a52e20` (#159 exact-head Core 46283884761 and Release 46283884799 passed, nine shards, Windows E2E, development x86 Portable and SHA256). Screen_065: internal and external group transfer recheck original scope, generation, cancellation, reviewed persons/destination/date and explicit acknowledgements after UI notification. Attempt flag is set immediately before one canonical atomic commit; invalidated undispatched request does not lock session; ambiguous dispatched write remains fail-closed. Scope option callbacks to the exact opening generation so old controls cannot invalidate new review. 18 regression cases and source guard mutations. Preserve 100-person bound, account suspension acknowledgement, canonical writer and no-replay semantics. No new files, schema, roles, dependencies, scheduler, layouts or packaging changes. 67/69 candidates (97.10%), Screen_065 and Screen_067 remain partial; physical acceptance and four-package release outstanding. Fresh exact-head Windows CI required.

## Phase 12.08g.9d — audit confirmation admission

Base `21dc7e78d9b68247c4c426320da054d2bb1a740e` (#160 exact-head Core 46285274058 and Release 46285273982 passed, nine shards, Windows E2E, development x86 Portable and independent SHA256). Screen_065: audit description edit and hide revalidate original session, row, detail, exact prepared intent and cancellation after UI notification and before canonical dispatch. First undispatched invalidation requires reload without claiming an uncertain write; cancelled explicit retry retains the original operation and uncertainty. Preserve the canonical stale response and verified immutable evidence receipt. Twelve regression cases and ordered mandatory source checks. No new files, schema, dependencies, roles, scheduler, layout, canonical writer or packaging changes. Fresh exact-head Windows CI required. Screen_065 and Screen_067 remain partial; 67/69 source candidates (97.10%), physical and four-package acceptance outstanding.

### Phase 12.08g.9d — bounded Node preflight timeout correction

Release run 46287182950 failed only in preflight: `test_browser_fixture_clock_preserves_explicit_dates_and_elapsed_time` exceeded the 20-second Node subprocess limit. Core 46287182902, nine Release shards, coverage verification and real pre-package Windows E2E succeeded; package jobs were withheld. The exact root of runner latency is unconfirmed. Keep all seven synthetic Node probes and their original assertions, UTF-8 input and mandatory nonzero exit checks. Retry only a timed-out probe once with a 40-second second deadline (20+40 seconds subprocess wait budget); nonzero exit or repeated timeout fails CI. Five mock regressions cover immediate success, identical input retry, double timeout, immediate failure and failed retry. No changes to production code, actual WebView2 E2E limits, workflows or package acceptance. Fresh exact-head Windows CI required. Source candidates remain 67/69 (97.10%); 065 and 067 partial.

## Phase 12.08g.9e — account search and confirmation admission

Base `75e032ce916e450c197f11d5e35ccc182494e95e` (#161 corrected exact-head Core 46288404547 and Release 46288404544 passed, nine shards, real Windows E2E, development x86 Portable and independent SHA256). Screen_065: protect account creation search, account creation confirmation, password changes, deactivation and reactivation against synchronous UI notification invalidation. Recheck generation, live identity, exact prepared intent and cancellation before canonical dispatch; distinguish undispatched cancellation from ambiguous write; preserve previous retry intent/error and original canonical rejection behavior. Do not store passwords in presentation state. 23 regression cases and ordered mandatory source guards with negative mutations. No schema, roles, dependencies, scheduler, layout, canonical writer or packaging changes. Screen_065 and Screen_067 remain partial; 67/69 source candidates (97.10%). Fresh exact-head Windows CI and physical/four-package acceptance remain required.

## Phase 12.08g.9f — site and attendance status confirmation admission

Base `f609efe4cf846375cf00b9986d839c55d876aa54` (#162 exact-head Core 46289664788 and Release 46289664789 passed, nine shards, real Windows E2E, development x86 Portable and independent SHA256). Screen_065: protect site create/rename, attendance status create/update/deactivate, and site retirement preview/commit. Recheck generation, live authority, exact draft or retirement preview, cancellation and required acknowledgement after UI observers; mark attempted only before canonical dispatch. Undispatched cancellation clears review without locking original actor; dispatched uncertainty remains fail-closed. Do not repaint a replacement generation from a late reply. Block direct site refresh during pending/attempted commit or child retirement. 23 parameterized regression cases and mandatory ordered source guards. No new files, schema, dependencies, roles, canonical writer, scheduler, layouts or packaging changes. Screen_065 and 067 partial; 67/69 source candidates (97.10%). Fresh exact-head Windows CI and physical/four-package acceptance outstanding.

### Phase 12.08g.9f — corrected CI guard references

Core 46291145099 and Release 46291145132 preflight failed with Python TypeError (dictionary called as helper); all three affected site/status/retirement guards corrected to use their existing validation helpers and actual source maps. Exact-head Core 46291338621 and Release 46291338673 passed all required development gates; #163 merged as `acfd86a9611deca4d73b195a7f68d1563fbfd7e5`.

## Phase 12.08g.9g — identity and archived return admission

Recheck generation, actor, current row, cancellation and exact reviewed draft/preview after synchronous UI notifications before canonical personnel creation/edit and archived return preview/commit. Keep explicit same-person confirmation and no-replay semantics; mark attempted only at actual write boundary, reject undispatched cancellation without a session lock, discard superseded replies. 22 parameterized cases and ordered mandatory source guards with negative mutations. No new files, schema, dependencies, roles, layout, scheduler, canonical writer or packaging changes. Screen_065 and 067 partial; 67/69 source candidates (97.10%). Fresh exact-head Windows CI required, physical parity and four-package acceptance outstanding.

## Phase 12.08g.9h — Excel import confirmation and file-picker admission

Base `b9af0dadb06bc83a53a8ffae7f9ab61538d15345` (#164 exact-head Core 46292859445 and Release 46292859475 passed, nine shards, real Windows E2E, x86 development Portable and independent SHA256). Screen_065: protect additive XLSX staging and final commit after synchronous notification; preserve original actor, opening generation, sheet mode, exact reviewed preview and distinct acknowledgements. Modal selection is scoped across dialog and async local file read; reject stale selection before file I/O or staging; continue clearing file bytes. Undispatched cancellation revokes review without locking the original session; dispatched uncertainty remains no-replay, stale receipts cannot repaint. 14 regression cases, ordered mandatory source checks and negative mutations. No new files, schema, dependencies, roles, canonical writer, scheduler, layout or packaging changes. Screen_065 and 067 remain partial; 67/69 source candidates (97.10%). Fresh exact-head Windows CI and physical/four-package acceptance remain outstanding.

## Phase 12.08g.9i — backup confirmation dispatch and changed snapshot evidence

Base `e984084473c532ebdbd5b34a10a780c6f33e0d41` (#165 exact-head Core 46294330932 and Release 46294330931 passed nine shards, real Windows E2E, development x86 Portable acceptance and independent SHA256). Existing backup admission already checked generation, identity, snapshot and cancellation; distinguish observer failures before dispatch from actual uncertain writes, retain original schedule retry intent/error, and display a conservative non-success warning if snapshot changes after dispatch. Preserve canonical rejection, no replay of manual backup and exact idempotent schedule retry. Eight regression cases; mandatory source invariants and negative mutations. No new files, schema, roles, dependencies, canonical backup/restore engine, scheduler, layout or packaging changes. 67/69 source candidates (97.10%); Screen_065 and 067 partial. Fresh exact-head Windows CI required; physical and four-package acceptance outstanding.

### Phase 12.08g.9i — Phase 4 guard alignment

Core 46295776455 and Release 46295776453 preflight rejected the stronger exact prepared-intent admission expression due to a stale literal guard. Updated Phase 4 positive/negative checks to require the stronger expression and actual dispatch boundary. Corrected exact-head Core 46296074538 and Release 46296074526 passed all required development gates; #166 merged as `5f10772fc1719dfec8e8423c8ed65fd34200276d`.

## Phase 12.08g.9j — reviewed settings dispatch evidence

Monthly Excel export schedule, attendance due/lock time and default attendance status: distinguish observer failure before dispatch from ambiguous backend write; recheck exact prepared intent after notification; require reload on undispatched invalidation, and preserve visible conservative warnings when the original snapshot changes after dispatch. Nine regression cases, ordered mandatory Phase 4 guards and negative mutations. Existing canonical services, scheduler, permissions, schema, dependencies, layout and packaging unchanged. Screen_065 and 067 still partial; 67/69 source candidates (97.10%). Fresh exact-head Windows CI and physical/four-package acceptance outstanding.

### Phase 12.08g.9j — corrected Phase 4 literal assertions

Core 46297381901 preflight rejected three stale literal assertions requiring attempted/uncertain before dispatch. All three updated to the stricter actual dispatch boundary; exact-head Core 46297758612 and Release 46297758595 passed all required development gates. #167 merged as `5f96ec5573aab4a87bc7fc3e13c377ff304708a7`.

## Phase 12.08g.9k — emergency catch-up and closed-day policy confirmation

Recheck exact approved preview/intent and operation ID after UI notification; recheck the seven-day window for initial catch-up only; preserve existing exact idempotent replay after an ambiguous write. Observer failure before dispatch does not claim uncertainty; an interrupted retry retains prior error and intent. Four regression cases and stronger cancelled-retry assertions, ordered Phase 4 checks and negative mutations. No new files, canonical service, scheduler, role, schema, dependency, layout or packaging changes. Screen_065 and 067 remain partial; 67/69 source candidates (97.10%). Fresh exact-head Windows CI and physical/four-package acceptance outstanding.

### Phase 12.08g.9k — corrected Phase 7 contract

Core 46299085316 failed preflight because three stale Phase 7 literals expected pre-dispatch uncertainty and the mutable operation ID field. Corrected guard and negative checks. Exact-head Core 46299380282 and Release 46299380308 passed all required development gates; #168 merged as `fcd77f6a8ee4a3401245fc9f4311f27789eb387a`.

## Phase 12.08g.9l — roster column review admission

Move one-use mutation Take to the actual dispatch boundary after checking original review, catalogue, live actor, generation and cancellation; undispatched invalidation or observer exception does not lock a session. Pre-cancelled confirmation preserves the approved review. Recheck catalogue read admission after notification; retain same-session no-replay after ambiguous writes. Nine parameterized regression cases and mandatory ordered source guards. No new files, schema, dependencies, roles, scheduler, canonical writer, layout or packaging changes. Screen_065 and 067 remain partial; 67/69 source candidates (97.10%). Fresh exact-head Windows CI and physical/four-package acceptance outstanding.

## Phase 12.08g.9m — restore final modal admission and explicit shared-route gap

Base `14f784d0c90a31f090253276d24871998c460c04` (#169 exact-head Core 46300844572 and Release 46300844679 passed all mandatory development gates). Review legacy Screen_065 shared shell and feature-owned dialogs. The native final restore callback now rechecks cancellation, current settings page and exact live review after the modal WPF dialog returns as well as before it opens. Keep the canonical restore preparation, session checks, shutdown/drain and rescue logic unchanged. Add one source contract test and seven negative mutations. Document the remaining legacy editCustomValues / UpdateCustomFieldValues per-person values confirmation, distinct from column definitions: equivalent native reviewed editor not yet confirmed. Screen_065 remains partial, as does 067; 67/69 source candidates (97.10%). No schema, role, dependency, scheduler, layout, canonical writer or packaging changes. Physical route and four-package acceptance still outstanding. Fresh exact-head CI required.

## Phase 12.08g.9n — canonical per-person custom value evidence (read foundation)

Base `acdc62f28826d5941e492d3dff99f2a7b1d0ea10` (#170 exact-head Core 46302302666 and Release 46302302752 passed all required development gates). Legacy editCustomValues uses UpdateCustomFieldValues -> RosterAuthorizedCommands -> RosterCustomFieldValueService with active person revision, visible active non-system fields, canonical type normalization, immutable audit and idempotency. Add manager/session-bound read-only adapter using GetPersonSummaryAsync canonical customColumns/customFields projection, preserving rank and blank values by stable field ID, with exact person revision, bounded immutable snapshot and no write path. Twelve regression cases and mandatory ordered source checks. No new files or schema, dependencies, roles, writer, layout or packaging changes. Next: explicit normalized old/new-value review, atomic reviewed-definition guard and authorized canonical writer integration, then WPF entry and acceptance. 67/69 source candidates; Screen_065/067 partial. Fresh exact-head CI required.

## Phase 12.08g.9o — normalized immutable custom-field value review

Base `fd0eb3683982fee6b0dfe775bdf3345c9d32cc8e` (#171 exact-head Core 46303895202 and Release 46303895268 passed all required development gates). Move the existing canonical normalization body unchanged into Domain CustomFieldValuePolicy, preserving the writer's original wrapper and call. Add immutable review of exact old/new values using the same policy, ordinal IDs, no-op exclusion, all-or-nothing input validation, and fresh snapshot comparison of actor/person/revision/identity/catalogue. Nineteen regression cases and mandatory source checks. No UI entry or new write path enabled. Next: atomic reviewed-definition/old-value guard and canonical writer adapter; then WPF entry and test acceptance. No schema, roles, dependencies, layout or scheduler changes.

Progress reporting (planning estimate, not production readiness): retain 67/69 source candidates as the verified route count. For partial Screen_065, use five equal milestones: prior feature-owned confirmation review, canonical value read, normalized value review, atomic canonical commit, WPF entry/acceptance. Award milestone credit only for completed implementation and report merged CI separately. Screen_067 partial credit unquantified until scope audit. After #171: 2/5 approved (40% of Screen_065), custom values 1/4 approved (25%), weighted source progress (67+0.4)/69=97.68%. This branch: 3/5 implemented (60%), custom values 2/4 implemented (50%), weighted source progress (67+0.6)/69=97.97% pending CI. Physical route parity and four-package acceptance remain distinct final gates.

## Phase 12.08g.9p — atomic reviewed custom-field commit

#172 merged after Core 46305529824 and Release 46305529820 passed. Reuse the original authorized command and canonical SQLCipher writer; native reviewed values carry exact changed field caption/type/order/old/new evidence. Validate in the existing transaction before revision, value or audit writes. Legacy payload remains supported; no new schema or duplicate writer. Add nine SQLCipher regression cases, exact receipt checks and source guards. Native WPF entry remains disabled until the next phase, with same-session uncertain-operation protection to be integrated. Weighted planning estimate 97.97% approved / 98.26% implemented pending CI; custom value phase 50% approved / 75% implemented; Screen_065 60% approved / 80% implemented. 67/69 route candidates unchanged. Physical parity and four-package acceptance remain outstanding.

### Phase 12.08g.9p — build correction

Core 46306894525 and Release 46306894448 failed compilation with CS1061 at NativeSqlCipherDashboardReader.cs:3517. BridgeSharedServices.Time is internal to Application; NativeDesktop cannot access it. Use the existing public RosterAuthorizedCommands(database) constructor (default TimeProvider.System), consistent with native roster-removal calls; do not widen internal visibility. Add mandatory constructor/source boundary check and negative mutation to the existing contract. No SQL, review, role, schema, or test weakening. Fresh exact-head CI required; weighted progress remains 97.97% approved / 98.26% implemented pending verification.

## Phase 12.08g.9q — native WPF custom value entry and review

#173 corrected head passed Core 46307488797 and Release 46307488795 and merged. Add native per-person custom value editor in Administration, original read-only roster, explicit normalized review and fresh canonical snapshot before commit; exact receipt, generation/session/row/cancellation checks, no automatic retry and same-session lock after uncertain dispatch. Seven regression cases and mandatory source guards. Existing database, roles and canonical writer unchanged. Weighted planning estimate 98.26% approved / 98.55% implemented pending CI; custom value phase 75% approved / 100% implemented; Screen_065 80% approved / 100% implemented pending route evidence closure and acceptance. Physical parity remains outstanding.

## Phase 12.09 / 12.10a — Screen_065 source closure and Screen_067 reminder read foundation

Base `0facabdefa75a3b07a6260119ec0d33dda76c334` (#174 exact-head Core 46308811215 and Release 46308811226 passed all required development gates). Close Screen_065 source candidate only: custom value read/review/atomic writer/WPF workflow now implemented and accepted by CI. Reminder-specific confirmation remains under Screen_067. Legacy reminder service owns independent JSON storage and bell/snooze/dismiss rules; link its exact original source into native host and add read-only catalogue admission, exact durable actor checks before/after, session-linked cancellation, immutable bounded records. No read marks delivery or writes JSON. Ten unit cases, one mandatory source contract with four negative mutations. No UI/polling/CRUD yet. Screen_067 five equal planning milestones: catalogue foundation, reviewed CRUD, notifications/polling/acknowledgement, conflict parity, source closure. Weighted estimate 98.55% approved / 98.84% implemented pending CI; Screen_067 20% implemented/0% approved. Source candidates 68/69 on branch; physical parity and production switch still false. No schema, dependency, scheduler, legacy reminder protocol, packaging changes.

## Phase 12.10b — reviewed reminder CRUD foundation

Base `e1d25c1a3626b33d6beca0e43d44a3999cea800d` (#175 exact-head Core 46310466639 and Release 46310466617 passed all required development gates). Reuse the original LocalReminderService gated writer, add exact reviewed prior record comparison inside the gate, session cancellation before atomic file replacement, immutable intent and exact receipt evidence. Native authenticated adapter rechecks actor before/after. Ten new unit cases and mandatory ordered source contract. No change to legacy protocol, schema, scheduler or package configuration. WPF management entry still pending; no poll or notification delivery yet. Screen_067: catalogue milestone approved, CRUD foundation implemented but UI pending; weighted estimate 98.84% approved / 98.99% implemented (30% Screen_067, partial credit for second milestone). 68/69 source candidates; physical/four-package gates outstanding.

### Phase 12.10b — WPF management integration

Add a shell-local management panel for all standard roles, with read-only list, explicit new/edit/delete review, session/generation/cancellation gates and conservative no-replay on ambiguous write. Five additional regression cases (15 total in phase), source guard, existing legacy service and format retained. Screen_067 40% implemented / 20% approved; weighted source estimate (68+0.4)/69=99.13% implemented / 98.84% approved. Physical parity and all-four-package acceptance still required. Due delivery, sound, snooze/stop and conflicts remain next.

### Phase 12.10b — navigation contract correction

Core 46312128465 and Release 46312128462 preflight failed in the original Phase 1 authentication guard: `Unauthenticated route switching must be denied`. The new reminder modal predicate had interrupted the exact existing authentication/known-route conjunction. Restore the original contiguous predicate and retain the modal predicate immediately after it. No change to logical admission, role checks or production behavior; no weakening of the original guard. Strengthen the reminder contract to scope the combined navigation predicate to CanNavigate and reject four missing admission conditions. Targeted source checks passed; exact-head Windows CI remains required. At the time of diagnosis, original Release real Windows E2E had passed, but the original preflight failure blocks packaging. Weighted progress unchanged: 98.84% approved / 99.13% implemented; Screen_067 20% approved / 40% implemented.

## Phase 12.10c — native due reminder delivery

Base `87b37947715025534d12c63743c4054bd3bac35c` (#176 corrected Core 46312560205 and Release 46312560221 passed). Reuse original poll, delivery state, silent missed/repeated notices, bell and five-minute snooze. Native inbox shows title/subject and explicit stop/snooze, exact reviewed due evidence under original file gate, authenticated adapter and receipt checks. Separate 10-second UI polling timer, skips maintenance/management and clears on logout/shutdown. No automatic replay after lost acknowledgement; fresh poll determines state. Eleven regression cases, mandatory source guard and negative checks. No schema, role, dependency, legacy protocol or packaging change. Screen_067 60% implemented / 40% approved; weighted source progress 99.42% implemented / 99.13% approved. Physical and four-package acceptance remain outstanding.

## Phase 12.10d — reminder conflict recovery and error parity

Base `8dbefaeb7cd07fa8ad8fefe20d30b404ccbb3159` (#177 exact-head Core 46314033563 and Release 46314033529 passed all mandatory development gates). Compare legacy bridge-client session/authorization/validation/conflict handling with existing native attendance, identity, audit and backup feature-local protections. Fix missing reminder-specific known rejection distinction: original JSON service emits internal typed rejection only on explicit pre-write branches, retains legacy JSON error response, native adapters recheck exact session then translate to safe typed reason. Management revokes stale evidence without same-session lock for proven non-write; unknown IO/receipt retains no-replay lock. Due inbox clears stale notice, shows conflict/error even without a notice, requires fresh poll; no automatic action replay. Six regression cases and mandatory source contract, three negative mutations. No schema, roles, dependency, legacy protocol, scheduler or packaging changes. Screen_067 80% implemented / 60% approved; weighted source estimate 99.71% implemented / 99.42% approved. Final cross-feature source comparison, physical parity and four-package acceptance outstanding.

## Phase 12.10e — source review closure, not production acceptance

Base `5f305aa3ecadbcc183e1ae85bb289e6ae84fc714` (#178 exact-head Core 46315438141 and Release 46315438070 passed all mandatory development gates). Close Screen_067 at source candidate level after reminder lifecycle and conflict handling review. Fix late authentication polling and real-input refresh results: a prior session cannot clear or refresh a newer login after await; four regression cases, original current-session expiry and role gates retained. Mandatory offline contract checks all 69 identities against the manifest and physical migration matrix, checks evidence paths and feature-owned conflict protections, with negative mutations. All physical parity flags remain false, all production migration states remain not_migrated, productionSwitchAllowed remains false. Source planning progress 100% implemented / 99.71% approved pending exact-head CI; Screen_067 100% implemented / 80% approved. Next: security/performance audit, independent real Windows functional/visual parity for 69 routes, then four-package acceptance and explicit production-switch approval. No schema, roles, dependencies, packaging or production host switch.

## Phase 13.01a — native authentication pre-admission cleanup and first-run recovery

Base `6d0eb19ea5298f4e7fe8dca2c10b58307876b883` (#179 exact-head Core 46317221291 and Release 46317221283 succeeded; development x86 Portable artifact 15333001516 available). All 69 source candidates approved at the source-review gate only (100% weighted source estimate); physical migration and production switch remain prohibited.

Security audit slice: native shell pre-admission login cancellation and founder-state reconciliation. A nonce returned by the canonical authentication backend is tracked before observing cancellation; verify the exact durable identity before admission; revoke a known, unadmitted nonce once using an independent cleanup token even if verification throws, mismatches or is cancelled. Failed cleanup blocks subsequent login in this process (restart is required, preserving canonical orphan-session revocation). If founding committed but authentication failed, re-read durable provisioning state without retrying creation; inability to verify setup also blocks login. No database schema, role, credential policy, package or production-host changes. Nine regression cases exercise pre-cancel, late sign-in and resolver cancellation, null/mismatched/faulting resolver, ambiguous revocation, founder recovery and reconciliation failure; extend the existing mandatory source contract with ordered and negative checks.

Fresh exact-head Windows Core/Release CI is mandatory before approving this slice. This change does not establish whole-system security/performance or Windows functional/visual parity. A failure before the backend returns a nonce is not proven to have produced no durable session by this shell-level guard; canonical issuance and shutdown recovery require separate audit. The 69-route physical matrix remains unchanged and the four-package acceptance remains pending.

## Phase 13.01b — canonical issuance failure and native unknown-response gate

Base `88eceeb4f0880e6f654cbcdc760403b877b99240` (#180 exact-head Core 46319006022 and Release 46319006032 succeeded; development x86 Portable artifact 15333497400). Canonical authentication tracks the exact nonce only after its SQL insert succeeds; if the enclosing transaction fails, release the original write gate before independent exact-nonce revocation; propagate the original exception, or both original and cleanup exceptions if compensation fails. No broad session revocation, no automatic retry and no change to credential or role policy. Native shell distinguishes an unanswered sign-in dispatch from an explicit rejection and blocks new attempts until restart (canonical startup reconciliation). Three new native regression cases and a synthetic SQLCipher deferred-FK commit-failure test exercise rollback of session and audit, retry, and preservation of a previously accepted session. The existing mandatory source guard checks order and removal mutations. Physical device interruption after durable commit is not simulated by the deferred-FK test; no claim of complete security or performance audit. No production schema or packaging change; the 69 source candidates remain approved, all physical acceptance and the production switch remain blocked. Fresh exact-head CI is required before approval.

## Phase 13.01c — fail-closed logout and durable cancellation observer isolation

Base `b2b4377ecf2f33ea0597a8aef3471b821614a7c9` (#181 exact-head Core 46320478651 and Release 46320478655 passed; development x86 Portable artifact 15333827240). Native logout disables login and clears identity and all page state before awaiting the exact durable revocation. Only a successful revocation reply restores login readiness; exceptions and cancellation require restart and existing orphan-session reconciliation, with no automatic retry. Shared session cancellation runs all observers even if one throws; the callback aggregate cannot veto durable audited revocation or a racing resolver's rejection. Callback contents are not logged. Three native logout cases and one SQLCipher integration test verify pending/success/failure/cancellation, callback fan-out, independent durable verification, idempotent audit and a subsequent new nonce. Mandatory source contract extended with ordered checks and negative mutations. No production schema, permissions, dependencies, packaging or physical acceptance matrix changes. Windows exact-head CI is required; callback observers that never return and actual machine interruption are not covered by this slice. All 69 source candidates remain approved, production switch and physical parity remain unapproved.

## Phase 13.01d — exact durable cleanup after native session invalidation

Base `00ef5b0be75d50b80a34c59691c8a5cfee16ebe3` (#182 exact-head Core 46322085819 and Release 46322086436 passed; development x86 Portable artifact 15334892023). Negative or mismatched session resolution, unexpected read failure, and input-refresh failure now invalidate only the still-current identity, scrub local state and block admission before awaiting exact durable revocation. Cleanup is independent of cancellation of the initiating check. Successful cleanup reopens the login gate; failed cleanup requires process restart and existing orphan-session reconciliation. Late replies for a replaced session remain ignored. Six new native regression cases exercise negative/mismatched replies, read/refresh faults, success/failure, cancelled initiating check after dispatch, no duplicate cleanup and blocked reentry. Mandatory source guard extends ordered and removal checks. This is a native state-machine slice, not a physical interruption simulation or a change to canonical SQLCipher schema, credentials, permissions, dependencies, packaging or the 69-route physical acceptance matrix. A cancelled check before an invalidation decision retains the existing cancellation semantics. Fresh exact-head Windows Core and Release are mandatory before approval; production switch remains blocked.

## Phase 13.02a — isolated native WPF publish payload gate

Base `0b102f2381a29ba9e3b6ef9cfa12c9521ed03e63` (#183 Core 46323489894 and Release 46323489924 passed; development x86 Portable artifact 15334789997). Add an isolated self-contained native WPF publish in the existing Release package job, AFTER all existing test dependencies have passed, BEFORE any legacy package output is created. Verify target PE bitness for the apphost, hostfxr, hostpolicy, coreclr and SQLCipher; mandatory WPF/application assemblies and dependency metadata; reject HTML/CSS/JS payloads, WebView2 and legacy DesktopHost/WebUI dependencies and assets recursively. Remove temporary staging in finally; do not upload or distribute a second product. Five Python regression methods (including parameterized negative fixtures) are mandatory preflight. Development audits x86 only; full mode audits x86 and x64. The old production package, real legacy E2E, original test shards, data root, schema, roles and packaging policy remain unchanged. Passing this gate will prove only native published payload isolation, not actual UI launch or parity. Current source candidates 69/69, physical acceptance 0/69, production switch prohibited. Next acceptance work must demonstrate native Windows launch/SQLCipher and per-route evidence before switching distribution, then eliminate obsolete runtime assets and legacy-specific tests only after equivalent native tests exist. No language-statistics manipulation or premature deletion.

## Phase 13.02b — first real native WPF Windows acceptance probe

Base `d527c8233c42d680c479cb6cbed337fadc4fc615` (#184 Core 46324950815 and Release 46324950858 passed, including the actual x86 native publish isolation step and artifact 15336475510). Add an independent Windows test executable referencing the real WPF project; render its actual RTL login and dashboard controls with production resource dictionaries, submit real routed button events, require mismatch rejection and password control clearing, authenticate a synthetic founder against canonical SQLCipher, verify actual dashboard reader and visible grid, then revoke the durable session and independently verify the login/logout audit and encrypted header. The fixture adapter delegates to canonical services, not a fabricated identity; it intentionally does not run production App startup, DPAPI, schedulers, reminders or MainWindow. Random-key temporary database, no production data root, no shipped self-test bypass. Release package job publishes and launches the probe after all existing test gates and native payload isolation, requires zero exit and exact success marker, enforces timeout and cleans staging; x86 development and both architectures in full mode. No changes to production package, original tests, permissions, schema or route matrix. This is a first runtime smoke probe, not physical parity for a complete route, full production-host startup, DPI/accessibility or all roles. Fresh exact-head Windows CI required; physical route acceptance remains 0/69 and cutover prohibited.

### Phase 13.02b correction — calendar boundary regression (2026-11-30 UTC)

Core runs 46326531663 and 46326881031 both stopped at `build/test-monthly-excel-export.js:78` (monthly roster fixed columns and calendar days). The old >5 header assertion incorrectly rejected the legitimate last-day window of four fixed identity columns plus one day. No native WPF probe was reached in these failed Core runs; Release 46326880884 was cancelled. Replace host-wall-clock dependence in this test with seven explicit local-noon fixtures (November 18/29/30, December 31, January 1, leap February 29 and non-leap February 28). Each fixture runs the entire original export/details/modal/no-mutation scenario in a fresh Node process, checks the exact visible header count, four identity labels, bridge day range and navigator boundary state. Independent source/calendar review verified 12/2/1/1/12/1/1 days. No application, calendar behavior, permissions, WPF probe, workflow gate or production packaging changes. Full Node and Windows execution await exact-head CI; no merge until both mandatory workflows pass.

### Phase 13.02b correction — native immutable audit receipt binding

Core 46327447775 passed, Release 46327447758 passed preflight, all nine deterministic test shards, original real Windows E2E, and x86 native publish isolation. The new actual WPF probe then exposed an unhandled InvalidOperationException during layout: Run.Text default TwoWay/OneWayToSource binding attempted to target read-only NativeAttendanceReviewViewModel.AuditEventId in the nested attendance review. Set the receipt Run.Text explicitly to Mode=OneWay, preserving immutable canonical audit evidence; no setter, schema change, catch-and-ignore workaround, or test bypass. Add mandatory XML source contract with negative mutation, and non-sensitive runtime checkpoints in the existing probe. Original zero-exit/success-marker requirement and all gates remain. Native runtime revalidation awaits fresh exact-head Core and Release; no merge or physical acceptance claim.

## Phase 13.02c — native daily/monthly attendance runtime template acceptance

Base `4791905412373b5529c9a34974027885f6f8c714` (#185 exact-head Core 46329301235 and Release 46329301169 passed, including isolated x86 publish, real login/dashboard probe and legacy development Portable artifact 15337637124). Expand the existing STA Windows probe to navigate DailyAttendance and MonthlyAttendance via NativeShellViewModel.NavigateCommand and the real implicit resource templates selected by CurrentPage binding. Require the actual loaded, visible native controls, canonical SQLCipher empty-roster reads, read-only grid behavior, exact fixed column names/counts, dynamic custom-column counts and monthly chronological calendar headers derived from the selected period. No implicit mutation reviews. Logout must deny all three tested navigation destinations and scrub both attendance models. Release requires both runtime evidence markers as well as the original success/exit gate; mandatory structural check includes removal mutations. The original synthetic random-key fixture stays isolated, no production host, schema, roles, packaging, legacy tests or physical matrix change. Empty-roster read/display acceptance is not populated-row, editing, export, visual parity, clean-machine or all-role acceptance. The 69-route physical matrix remains 0/69; no production switch. Fresh exact-head CI required.

## Phase 13.02d — native administrative runtime template acceptance

Base `9ddaec363bd9b9467f28c9d0d38645aceaa90cb2` (#186 exact-head Core 46330946957 and Release 46330947000 passed, including daily/monthly runtime evidence and development Portable artifact 15337944845). Extend the real Windows probe to the personnel directory, account list and audit list through the existing navigation and implicit templates. Require actual loaded grids, exact headers, canonical SQLCipher empty personnel roster, the single provisioned founder account, and the single login audit event filtered by AUTH_LOGIN_SUCCESS. Verify displayed account/audit rows match the canonical view-model objects, no implicit mutation review, account list clears on departure, and all administrative data and navigation authority are removed on logout. Three additional mandatory runtime evidence markers and negative-path source checks preserve previous tests and package gates. No schema, permissions, host, packaging or physical matrix changes. This tests one founder session and read-only list workflows, not populated personnel, account writes, audit edits, other roles or physical parity. Exact-head Windows CI required before merge; physical route matrix remains 0/69.

## Phase 13.02e — native reports and settings runtime template acceptance

Base `ae2efe8333d146323ee9b32214722f93e2c93d38` (#187 exact-head Core 46333396527 and Release 46333396531 passed, including administration/accounts/audit runtime evidence and development Portable artifact 15339266907). Extend the same actual STA Windows probe to Reports and Settings. Assert real template button command bindings, navigate both authorized report destinations, confirm that entering the monthly report does not start export, read canonical founder settings, execute the bound program-information and encrypted database integrity commands, validate process/schema metadata, preserve settings snapshot, and clear settings/report access on logout. Require two additional runtime markers and negative-path source contracts. The test retains its isolated random-key SQLCipher fixture; no export, backup, settings mutation, schema, role, production host or packaging change. If CI passes, all eight main page templates and login have basic runtime smoke coverage, not full production-host or physical 69-route parity. Actual report generation, populated data, write flows, other roles and production startup remain outstanding. Exact-head CI required before merge; physical matrix remains 0/69.

## Phase 13.03a — native personnel write and durable identity evidence

Base `482f3673a5bd261df37368794a226213712fea73` (#188 exact-head Core 46335034172 and Release 46335034153 passed, including all eight main templates and login and development Portable artifact 15340600021). Extend the existing Windows STA probe AFTER the empty-roster read-only probes: use the real WPF create form, its bound input fields and preview/confirmation buttons against the random-key isolated SQLCipher fixture; independently verify that preview writes neither person nor audit, confirm once, close and read the new row through the canonical directory, then correct identity via the real edit command and form. Require stable PersonId, revision 1 to 2, exactly one person, two historical identity snapshots, one PERSON_CREATE and one PERSON_IDENTITY_UPDATE audit, and populated dashboard readback. Require the additional Release marker and source removal checks without disabling any existing gates. No production data, schema, role, packaging or host changes. This is a synthetic founder-session creation and same-day correction test, not full personnel write parity, attendance mutation, other roles, production startup or physical route acceptance. Exact-head CI must pass; 69-route physical matrix remains 0/69.

### Phase 13.03a correction — expanded Windows probe timeout

Release run 46336890153, job 141581895080: all nine test shards, legacy E2E and native x86 publish isolation passed; actual probe compiled but reached the 180-second outer deadline. The successful previous probe in 46335034153 took approximately 116 seconds from publish completion to captured success output. The failed job discarded redirected output on timeout, so a specific stalled operation cannot be established from its log. Raise the finite outer deadline to 360 seconds for the expanded workload, retain 60-second condition waits with caller line diagnostics, fail immediately on completed previews/commits lacking a verified result, flush timestamped stage checkpoints, print both output streams on timeout before cleanup, and keep a mandatory nonzero failure on timeout. Add source guard and removal mutations. No production logic, writes, authorization, audit assertions, success markers or earlier tests are removed. This addresses the proven timeout/diagnostic issue; the underlying runtime cause and actual personnel acceptance still require fresh exact-head Windows CI. No merge before both workflows pass.

## Phase 13.03b — native initial attendance, same-day revision, cutoff and monthly readback

Base `7c3fe1f3538458441c6a591695aebabc36c04fba` (#189 exact-head Core 46338489841 and Release 46338489853 passed, including the real personnel creation/correction probe and development Portable artifact 15341690747). After the prior populated personnel fixture, use actual daily WPF grid selection, bound review commands and status ComboBox to preview and confirm initial present attendance, revise to absent, and independently verify one durable daily record, revision 1 to 2, exactly one initial and one revision audit plus the preserved prior status history. Previews must not mutate attendance or audit; repeated confirmation after success is denied. Reopen the review after cutoff and require rejection with no new approval or write, then verify the monthly cell symbol against the SQLCipher record. To avoid runner-wall-clock cutoff failures, the existing canonical AttendanceCommitService TimeProvider dependency is forwarded through the native adapter; only the isolated test fixture supplies a clock (10:00 then 21:00 on today's local date), while normal production construction defaults to system time and existing cutoff settings, authorization and transaction checks remain unchanged. New mandatory Release evidence marker and negative source checks; retain all existing tests and bounded timeout diagnostics. No production database/schema/permissions/package switch. Actual Windows execution awaits exact-head CI. This is one synthetic founder-session daily write workflow, not all attendance variants, all roles or full physical parity; 69-route physical matrix remains 0/69.

### Phase 13.03b correction — synchronize mandatory Phase 4 and Phase 5 guards

Core 46343093758 and Release 46343093687 failed during the shared preflight, specifically Phase 4's obsolete literal `new AttendanceCommitService(database)`. All nine Release test shards and legacy Windows E2E passed; the new native execution and packaging were not reached. Phase 5 contained the same stale constructor invariant. Update both contracts to require the clock-aware canonical constructor twice (preview and commit), preserve the existing authorization/range/commit gates, check native adapter clock forwarding, optional-null defaults and canonical system-time fallback, and add negative mutations for these checks. No change to production attendance logic or workflow gates in this correction. Exact-head Core and Release must pass, including actual attendance probe, before merge.

## Phase 13.03c — native bounded leave and permission acceptance

Base `fb0f8614f051c9f7b0115991010298e7030b1449` (#190 exact-head Core 46345305280 and Release 46345305214 passed; development Portable artifact 15344014977). Extend the isolated Windows probe with actual status and DatePicker bindings: reject missing/reversed dates, invalidate earlier approval upon date change, preview without modifying attendance/history/audit, confirm a five-day inclusive leave range, then replace it with a three-day inclusive permission range without inheriting old dates. Independently verify exact date boundaries, one daily row at revision 4, one active range, preserved ended leave range, three revisions and three revision audits plus the original initial audit, and monthly cell readback. No future attendance rows are fabricated. Existing canonical system-time fallback and authorization remain unchanged; no production source/schema/configuration changes. The previous successful probe took approximately 270 seconds from publish completion to captured exit. Increase the finite outer timeout from 360 to 540 seconds for the two additional real writes and extra reads; retain the 60-second condition limits, diagnostics on timeout, mandatory nonzero timeout failure and all prior evidence markers. The new marker is required before packaging and protected by negative source checks. Actual Windows acceptance pending exact-head CI. No claim of future automatic range propagation, all-role coverage or 69-route physical parity.

### Phase 13.03c correction — explicit operator activity in the long Windows probe

Core 46385618350 succeeded; Release 46385618340 passed all nine shards, preflight, legacy Windows E2E and native publish isolation. Job 141738484431 compiled the probe and reached the prior phase's after-cutoff rejection, then failed at Program.cs:527 waiting for monthly readback (60-second condition timeout, not the 540-second process limit). The bounded range scenario had not yet started. The most likely cause is the five-minute canonical idle session expiry during the expanded probe: direct command execution in the fixture does not pass through MainWindow's genuine input handlers, and background reads intentionally do not renew sessions. The original failure did not log the exact session expiry or monthly LoadError, so this is a source-supported diagnosis, not proven runtime causation. Model explicit operator actions at bounded scenario transitions using NativeShellViewModel.RecordGenuineUserActivityAsync, require the authenticated/ready state, and log non-sensitive stage checkpoints. Do not renew from timers or wait loops, change production idle duration, revive expired sessions, alter authentication rules, or bypass tests. For both populated monthly readbacks, await completion and immediately report LoadError if the canonical read fails. Add mandatory source checks and negative mutations. No production changes; retain existing 60-second conditions, 540-second process limit, all attendance/range/audit assertions, and logout/revocation checks. Exact-head CI remains required.

## Phase 13.03d — automatic range propagation and expiry acceptance

Base `d755b5e8048b89da21e18d8869b070f3b19aab9a` (#191 exact-head Core 46389514335 and Release 46389514333 passed; development Portable artifact 15365180923). After the interactive WPF bounded leave/permission scenario and verified durable logout, exercise the canonical AutoAttendanceService on the same isolated encrypted fixture using a separate deterministic calendar. Verify no attendance before 08:00, preserve the reviewed manual row at due time, automatically propagate the active permission for its remaining two inclusive days without reviving the ended leave, reconstruct the service and replay the ledger without duplicate records or audits, and leave the first day after expiry unprepared when no fallback is configured. Seed a synthetic default setting in the isolated fixture only and verify the next scheduled day uses the configured present status without restoring an expired permission or user session. Check exact durable row/ledger/audit counts, original revision/range history, and prior month closure when the simulated calendar crosses a month boundary. This tests the shared scheduling service, not the physical native timer, authenticated settings UI, all bulk workflows or real machine overnight execution. Require the new runtime marker and source negative checks. The previous successful probe took approximately 394 seconds; expand only the hard outer limit from 540 to 720 seconds for additional scheduled transactions, retaining 60-second interactive conditions and timeout failure diagnostics. No production logic/schema/permissions changes, no prior tests removed, no physical parity claim; exact-head CI required before merge.

### Phase 13.03d correction — deterministic scheduler clock epoch

Core 46393690840 passed; Release 46393690833 passed all nine shards, preflight, legacy E2E, native publish isolation and interactive WPF acceptance through bounded leave/permission. Job 141766482597 failed at the first scheduler tick before due time with BridgeProtocolException (Arabic error text was corrupted in console output). Source inspection confirms V001_InitialSchema.sql initializes LastObservedUtcTimestamp from actual UTC and AutoAttendanceService.RunPendingAsync rejects an older clock beyond one minute before closure or ledger writes. The fixture was switching from real wall time to 07:00 UTC on the same date; this explains the observed failure. Establish an explicit 06:00 scheduler epoch in the disposable encrypted fixture after verified logout, deliberately run at 05:00 and require the exact ClockRollbackSuspected error and unchanged attendance, ledger, audit and closure counts. Then advance to 07:00 and 08:00 and retain every range/expiry/replay/fallback assertion. Report BridgeProtocolException.ErrorCode in future failures independently of console language encoding. Add mandatory source-order and negative-mutation checks. No production clock protection, schema, settings or workflow changes; no timeout increase. Fresh exact-head Windows execution is required before merge.

## Phase 13.03e — independent native bulk attendance acceptance

Base `2258c4a5ce0138050963c82c69dbbab7ec1d2863` (#192 exact-head Core 46399579229 and Release 46399579169 passed; development Portable artifact 15371665340). Add a separate test-executable scenario selected by --bulk, never a production command-line authentication bypass. Fresh randomly keyed SQLCipher fixture, canonical founder login, three real personnel creations through WPF, actual extended DataGrid selection of two unprepared people, bound group review/status/preview/confirmation, exact selected IDs and two durable present rows/audits. Reject mixed prepared/unprepared selection through the real grid; revise the same two people to absent with independent SQL verification of exactly two revisions and audit rows, no attendance for excluded third person, canonical roster readback, logout scrubbing selection and durable session revocation. Preserve the entire previously approved probe and its 720-second cap. Run the separate bulk process after all earlier native markers with independent 360-second cap, captured error output and mandatory exit code and two evidence markers before packaging. All existing CI conditions retained; no production logic/schema/permissions changes. This tests homogeneous initial and revision group paths with a three-person fixture, not 100-person capacity, concurrent commit races or other roles. Actual Windows execution awaits exact-head CI; no physical parity or final packaging claim.

## Phase 13.04a — native monthly Excel export acceptance

Base `a4cef2966c9bbf6f79ab6be91fcdfd0b1e1f7663` (#193 exact-head Core 46406614775 succeeded on retry after a legacy WebView2 recovery response timeout; Release 46406614341 and development Portable artifact 15372654657 passed on the same head). Extend the independent bulk scenario after its verified roster readback and before logout. Keep the SQLCipher database and report output in sibling directories under one disposable fixture root. Navigate the actual monthly WPF view, execute the bound preview command, verify three-person all-sites scope and calendar, set the local destination through the existing ViewModel directory selection method (not physical folder-dialog automation), enter a traversal filename through the bound textbox and require confirmation disabled, then enter a valid name and confirm. Verify no workbook exists before confirmation, two complete XLSX files (combined and actual populated site), exact receipt paths and person counts, 100% progress, no second confirmation, no partial files, preservation of unrelated pre-existing file. Independently open the ZIP/XML content, verify RTL, fixed headers, every day header, exact three service numbers, the two revised absence cells and that the excluded third person's cell is not absence. Recheck attendance and revision rows and clear export result on closing; retain original durable logout and group markers. Require new runtime marker and source negative checks; retain both existing outer deadlines (720s main, 360s bulk), no production writer/schema/permissions changes. Actual Windows execution pending. This is monthly Excel only; PDF, authenticated folder-picker interaction, other report types and physical parity remain outstanding.

## Phase 13.04b — native individual historical Excel acceptance

Base `6a09ddd99ae37cc3ec370e275d408fd388b5f3a1` (#194 exact-head Core 46422262274 and Release 46422261997 passed; development Portable artifact 15380827450). Extend the independent bulk/monthly export fixture with real directory selection of one of three personnel, bound historical report and individual export preview/confirm controls, stable identity and attendance/revision counts, non-mutating preview, exactly one audited publication, independent ZIP/XML checks of nine worksheets, selected identity, recorded date and absence, exclusion of the other two service numbers, and preservation of unrelated files and attendance history. Close both reviews and retain durable logout checks. Seed only the disposable fixture's persisted output folder, not the authenticated settings UI. Require the new runtime marker and negative source checks. Expand bulk process cap from 360 to 540 seconds and packaging job cap from 25 to 30 minutes for additional canonical read/authorization/export operations; main probe cap 720 seconds and independent condition limits unchanged. No production source/schema/permissions changes. Actual Windows execution pending; other report types, physical dialog interaction and complete visual acceptance remain outstanding.

## Phase 13.04c — native historical group report and Excel acceptance

Base `45a4c7295f23ece2185abd8825d603f3f04f0ba8` (#195 exact-head Core 46434749400 and Release 46434749396 passed; development Portable artifact 15388303544). Extend the independent bulk fixture after verified individual export. Use the actual group report ListBox and explicit AddPageSelection button: select one prepared person and one unprepared person, exclude the other prepared person, verify no implicit approval, exact stable IDs, per-person and daily aggregate counts, preview without publication, date-edit invalidation of old approval, fresh filtered report and preview, explicit confirmation and four-sheet receipt. Independently inspect ZIP/XML content for the selected service numbers, saved absence and date, and exclusion of the third identity. Hash existing output files to prove preservation, require no partial files, verify unchanged attendance/revisions/audit history and scrub the group report on close. The current canonical group Excel service is read-only with respect to SQLCipher and does not add an individual-export-style audit event; this acceptance does not assert a new audit event, and dedicated group-export audit coverage is outstanding. Require the runtime marker before packaging and negative source checks. Previous bulk process took approximately 328 seconds from administration checkpoint to completion; extend its outer cap from 540 to 660 seconds for the additional report/read/preview/export operations, preserving 60-second condition waits, 720-second main probe cap and 30-minute packaging job limit. No production logic, schema or permission changes. Actual Windows execution pending; multi-page selection at scale, other roles and physical parity remain outstanding.

### Phase 13.04c correction — bounded recovery settings reads and precise diagnostics

Core 46447842877 passed. Release 46447842271 passed preflight and all nine deterministic shards, but job 141949941094 failed at legacy WebView2 settings navigation before native group Excel execution or packaging. The genuine founder session read took 14,588 ms; the settings UI reported BridgeTimeout. This repeats the earlier #193 recovery timeout. Source inspection shows the recovery fixture intentionally disables SQLCipher pooling for reset/rescue, the production bridge uses 15-second default request deadlines, and the settings renderer performs several canonical read operations. The exact timed-out request and reason for its latency were not captured. In the disposable recovery E2E script only, install an explicit 45-second default allowance for the four named settings read actions; preserve caller-supplied options, propagate original rejections, record the last eight read action names/outcomes/elapsed durations without payloads or credentials, and restore the original bridge invoke on completion/failure. Retain real authentication, all mutations and their deadlines, all reset/restore/rescue evidence requirements and production bridge defaults. Adjust the inner recovery deadline from 115 to 180 seconds while preserving the existing 240-second process limit. Add mandatory source guards, negative mutations and a Node behavior test of the actual injected helper (allowlist, options, error propagation, bounded diagnostics and restoration). No production JavaScript, SQLCipher schema, permissions or writer changes. The correction targets test-environment read latency; actual Windows success is required to validate it, and no claim is made that the production performance root cause is conclusively established. Do not merge or advance until exact-head Core and Release, including the new group Excel scenario, pass.

## Phase 13.04d — group membership reapproval and accurate picker guidance

Base `92b0684cad65fcb5115e6557d3257fe77b97227b` (#196 exact-head Core 46452563733 and Release 46452562274 passed). Extend the real native group export fixture using the bound removal button for the unprepared person: removing an approved identity must clear the report and Excel review, prevent confirmation and create no files. Reselecting does not approve; explicit reapproval restores the exact identities but cannot revive the report. Repeated approval cannot duplicate identities. Require a fresh canonical report and no-write Excel preview before the existing date-invalidation and publication checks. The existing mandatory group marker is emitted only after all assertions and readback checks. Add source guards and negative mutations for all new assertions and the corrected cross-page picker guidance. Preserve existing time limits, role checks, production WebView2 host, schema and package configuration. The scenario uses three real fixture persons; actual multi-page Windows acceptance, group export audit and manual visual parity remain outstanding. Windows execution pending; do not merge until exact-head Core and Release pass.

## Phase 13.04e — native historical group status and movement filter acceptance

Base `6dd847ae9215991c92a51d41fe41635718087683` (#197 exact-head Core 46461833304 and Release 46461832899 passed). Extend the existing three-person native group scenario: exercise the real WPF historical status and movement ComboBox bindings, verify canonical absence selection, invalidation of an already approved Excel preview, preservation of exact selected identities and date bounds, and read back the fresh canonical report and Excel preview with exact filters and totals. The fixture has no movement rows; this checks the binding, scope and zero movement total, not positive movement filtering. Reuse the existing explicit confirmation and independent four-sheet workbook readback and unchanged attendance/history assertions. Require a distinct runtime checkpoint before packaging and five new source assertions plus negative mutation checks. Existing timeouts, schema, roles, production host and package configuration unchanged. Windows execution pending; site filtering, positive movement data, multi-page physical acceptance, dedicated group export auditing and visual parity remain outstanding. All 69 source candidates remain approved at source review only; no production switch.

## Phase 13.04f — native historical group site filter acceptance

Base `12f1781c3b3b26329e75357486da33da9e3aac94` (#198 exact-head Core 46467421342 and Release 46467421629 passed). Extend the real three-person WPF group scenario to select the saved historical site SITE-UNSPECIFIED (also used by the existing monthly fixture). Verify that the real site ComboBox exposes the canonical ID, changing it invalidates the old report and Excel approval without writing files or changing membership, and a fresh canonical report reconciles per-person and group attendance under the exact site/date/status/movement filters. Verify the fresh Excel preview matches those filters before the existing explicit confirmation, four-sheet independent workbook readback, and unchanged attendance/history assertions. Four new source evidence checks with negative mutations and a separate mandatory runtime checkpoint. No schema, permissions, production business logic, timeouts or package configuration changes. This fixture uses one historical site and zero movements: cross-site exclusion with populated second-site records, positive movement filtering, multi-page physical acceptance, dedicated group audit and full visual parity remain outstanding. Windows execution pending; no production switch; 69 source candidates remain approved at source review only.

## Phase 13.04g — populated cross-site native group acceptance

Base `cd30b1c69a57e837d00e655fbe8bcbd441cc8a1a` (#199 exact-head Core 46474448289 and Release 46474448449 passed). Preserve the previous bulk, monthly, individual and single-site group acceptance before extending the disposable SQLCipher fixture. Seed only second-site reference data and use the actual authorized native creation and attendance review commands to create and prepare the fourth person. Independently verify the second-site assignment and committed attendance alongside two original-site records. Select one prepared person from each populated site; reconcile unfiltered totals, switch between both site filters and verify the other selected person's attendance is excluded without dropping membership, stale previews are invalidated, fresh previews match the filter and do not publish. Preserve existing file hashes and record/revision/audit counts during reads. The prior group scenario still independently verifies real workbook publication; this added scenario intentionally verifies previews, not a second XLSX publication. Nine source conditions and negative mutations and separate mandatory runtime checkpoint; keep all prior tests. Increase the bounded bulk process cap from 660 to 840 seconds and package job cap from 30 to 35 minutes to accommodate extra canonical person creation, attendance commit and report reads; no per-operation timeout, production service, schema, roles or package policy change. Actual Windows execution pending. Positive movement and multi-page physical acceptance, dedicated group audit and visual parity remain outstanding. All 69 source candidates remain approved at source review only.

### Phase 13.04g correction — verified site catalogue refresh

Release 46492188498 passed all nine deterministic shards, legacy UI recovery, native isolation, main native probe, and earlier bulk/monthly/individual/group export checkpoints. Job 142111955131 failed at `cross-site fixture uses authorized second site`, not a timeout. Administration caches the authorized site catalogue in `_catalogueLoaded`; ordinary navigation only reloads rows, so inserting reference data after the first catalogue read left the test's create form with stale options. The same defect affects the existing SiteCatalog.CommittedAndClosed callback, which previously called RefreshAsync without invalidating the cache. Correct that callback to invalidate before the authorized reload. Replace direct fixture site insertion with actual bound site create/review/confirm/close commands; require no pre-confirm write, verified receipt, independent SQLCipher site and name-history evidence, exact new site ID in the refreshed catalogue in the same session, then perform the original cross-site person/attendance/report/preview assertions. Use canonical generated ID; independent SQL queries resolve the unique active test site by name. Preserve all earlier acceptance, role/identity checks and existing time limits. Add mandatory source guards and negative mutations, including handler ordering. Actual Windows execution pending; no merge until both exact-head workflows succeed.

## Phase 13.04h — populated native internal movement and group report filters

Base `dbc97460cd820da66490a1d4bcb5b825ead03eea` (#200 corrected exact-head Core 46496654338 and Release 46496654088 passed). After the existing populated cross-site scenario, explicitly select the original source site and the previously unprepared person 923453. Use the real bound internal transfer preview and confirmation, not SQL seeding; verify single-use receipt, durable movement, destination assignment and preservation of the three original attendance records and two revision rows. Reopen the group picker on all sites and select the moved person and prepared person 923451. Verify all/internal/external movement filters (one real internal movement, zero external), exact selected identities and attendance totals, invalidation of previous reports/Excel reviews, and fresh no-write Excel previews with matching movement counts. Check existing workbook hashes and durable counts after reads. Ten additional source evidence requirements with negative mutations, ordered scenario and mandatory runtime checkpoint. No change to production code, permissions, schema, deadlines or package policy. Windows acceptance pending; external movement populated fixture, date-boundary filtering, multi-page physical acceptance, dedicated group audit and visual parity remain outstanding. This is preview acceptance, not a second group workbook publication. All 69 source candidates remain approved at source review only.

## Phase 13.04i — populated native external movement and historical group report

Base `8eb8ae4f19bc31631fef579aadeada4832ea468e` (#201 exact-head Core 46507295663 and Release 46507295795 passed). After the existing internal transfer acceptance, select the explicit source and previously prepared person 923452; exercise the actual external destination input, preview and single-use confirmation. Verify independently the type-2 movement, closed assignment, inactive organizational status and preserved original attendance. Switch directory to all sites/all statuses, explicitly select transferred-out 923452 and internally moved 923453 by immutable IDs, then reconcile both movement types (all=2, internal=1, external=1) and historical attendance without excluding inactive identity. Require stale-review invalidation, matching no-write Excel previews, unchanged durable history, audit counts and previous file hashes. Eleven new source conditions and negative mutations, ordered scenario and mandatory runtime checkpoint. No production logic, schema, permissions, deadlines or package policy change. Windows acceptance pending. Date-boundary filtering, separation/return scenarios, multi-page physical acceptance, dedicated group export audit, visual parity and final four-package approval remain outstanding. All 69 source candidates remain approved at source review only.

## Phase 13.04j — historical group date boundary acceptance

Base `5b83118cdf7f3027c4dae6987a41e014beaea20e` (#202 exact-head Core 46513468789 and Release 46513468936 passed). Extend the existing actual internal/external movement scenario after both type filters have passed. Read saved movement and attendance dates independently via SQLCipher; verify exact-day inclusivity, open-ended ranges before and after the actual movement date (zero movements), and open endpoints including the movement date. Reconcile each report's exact range, selected IDs, per-person movement counts, attendance and daily totals. Verify fresh Excel previews for periods containing movements, no publication, revoked stale approvals, reversed and impossible dates rejected, and clearing filters restores full totals without reviving old approval. Preserve the existing final audit/attendance/movement/file-hash checks. Six added source evidence requirements, negative mutations and mandatory runtime marker. No production logic, schema, permissions, timeout or package policy changes. Windows execution pending. Empty-range workbook publication, separation/return, multi-page physical acceptance, dedicated group audit, visual parity and final four-package approval remain outstanding. All 69 source candidates remain source-reviewed only.

### Phase 13.04j correction — close only the still-open group

Release 46520902652 passed nine deterministic shards, pre-package WPF/WebView2 recovery, native main probe and cross-site/internal movement runtime checkpoints; job 142214580364 failed with the generic `expected enabled native mutation button` after the date-boundary stage. Source inspection shows the new teardown incorrectly attempted Excel.CloseCommand after invalid date edits and ClearFiltersCommand had already closed the Excel modal. The view model deliberately disables CloseCommand while closed and the XAML hides the modal. Verify the modal is already closed, preview and receipt cleared, both close/confirm disabled and the close button not visible; close only the group. Retain every date range, report/preview, invalid-date and durable-history assertion; add an audit check before renewing the activity baseline, a scoped source guard against the redundant close and negative mutations. Add per-range stage traces and generic button diagnostic details for future failures. No production logic, timeout, schema, role or packaging change. The exact failing button was not recorded by the original generic log; the identified teardown contradiction is corrected, with fresh actual Windows acceptance pending.

## Phase 13.04k — populated separation and same-day return guard

Base `543c87961d8139711355f694798dd3e579b2b2b4` (#203 exact-head Core 46534101562 and Release 46534101551 passed). Select the still-active prepared person 923451 from the explicit original site, use actual bound dismissal reason/review/confirmation and wait for the real five-second UI guard. Independently verify type-3 movement, inactive status, closed assignment, canonical PERSON_SEPARATE audit, unchanged attendance/revisions. Open the archived identity's return review, select authorized site and explicitly acknowledge identity; verify the original service refuses same-day return, no type-4 movement and no reactivation, and no automatic retry (uncertain receipt remains blocked). Select the three actual movement identities from all-status roster and reconcile separation vs absent return filters and corresponding Excel previews without publication. Preserve file hashes and durable audit/history counts during reporting. Twelve source evidence requirements, negative mutations, ordered execution and mandatory runtime marker. No production logic, timeout, schema, role or packaging changes. Positive later-day return requires a separate prior-exit fixture because canonical service expressly prohibits same-day return; not claimed by this phase. Windows acceptance pending. Multi-page physical acceptance, empty-period workbook, dedicated export audit, visual parity and final four-package approval remain outstanding. All 69 source candidates are source-reviewed only.

### Phase 13.04k correction — bounded cumulative WPF acceptance budget

Release run 46597859892, job 142475117034, completed all nine deterministic shards, independently verified 1,162+ tests, pre-package WPF/WebView2 recovery and the primary native acceptance. The separate bulk process started at 07:43:17 UTC and was killed at 07:57:17 UTC by the exact 840-second outer deadline. Its flushed stage log showed successful cross-site and internal movement checkpoints and continued to the last positive historical-date Excel preview at 07:57:15 UTC. It did not reach the new separation scenario; no new functional failure is established. The observed workload consumes the former 14-minute allowance before the additional separation/return guard. Increase only the cumulative bulk hard ceiling from 840 to 1,200 seconds (20 minutes), and the containing package job from 35 to 45 minutes, accounting for the unchanged 720-second primary probe plus publishing/packaging overhead. Preserve all per-condition waits, production safety delays, runtime checkpoint requirements, exit-code checks, kill-and-log behavior, deterministic shards, package dependencies and artifact acceptance gates. Update source contract and negative mutation guards to bind the new hard limits. No production logic, permissions, database or test assertions changed. Actual runtime and the separation acceptance remain unverified until exact-head Windows CI passes. Future additional scenarios should be considered for separate isolated acceptance jobs rather than indefinitely extending a single cumulative process.

## Phase 13.04l — successful archived return, isolated acceptance

Base `477ad6f3b3e38fc7b6d9807539a0137269e2e865` (#204 exact-head Core 46605910714 and Release 46605910739 passed). Add a separate `--return` real Windows process and fresh encrypted database. The test-only clock advances naturally from yesterday 10:00; canonical founder, roster creation, attendance and separation services commit genuine historical fixture evidence, respecting the five-second separation guard; revoke historical session. The production native adapter then uses actual current-day time, authenticated WPF selection, destination, preview and explicit same-human acknowledgement. Verify single-use returned receipt, original PersonId, one active assignment plus retained closed assignment, one identity history, one separation and one return, retained attendance, one return audit. Reconcile both real movement filters with no-write Excel previews, unchanged durable history, and revoked logout. Twelve source checks and negative mutations, ordered mandatory checkpoint and bounded isolated 300-second process. Existing primary/bulk limits (720/1200 seconds), package job 45 minutes, per-condition waits, all prior assertions, production services, schema, role and package policy unchanged. The new process is sequential within the existing pre-package acceptance step, not a parallel job. Windows execution pending. Remaining: empty-period workbook, multi-page physical selection, dedicated group export audit and full functional/visual parity with four-package final release. No production migration claim.

### Phase 13.04l correction — typed historical fixture response extraction

Release 46612144172 / job 142524580098 passed all nine deterministic partitions, independent 1,162+ test verification and pre-package recovery E2E, but failed at native probe compilation with three CS0021 errors in Program.cs lines 2360, 2371 and 2385. BridgeResponse.Data is statically object; a preceding Require type check cannot narrow the later expression. Replace all three direct indexers with a single fail-closed RequiredReturnFixtureText helper checking success, JsonObject shape, JsonValue string type and nonblank content before extracting the person ID or preview token. Add five source contract requirements and negative mutations. No runtime probe executed in that failed run; no actual return acceptance claim. Existing timeouts, runtime assertions, production code and packaging policy unchanged. Fresh Windows acceptance required.

## Phase 13.04m — empty-period historical group workbook publication

Base `b928534583998da02ce95630f3626423aa1700bb` (#205 exact-head Core 46634898813 and Release 46634898854 passed, including isolated actual archived return). Reuse the isolated return fixture after all existing no-write checks, with a date strictly before the first recorded day. Verify populated report and preview first, change both bound date filters, require stale approval revocation and unchanged selected identity, then verify exact zero attendance/movement and no status or daily details. Approve the fresh zero-fact preview, publish one workbook atomically in the existing isolated destination, preserve sentinel hash and no partial output. Independent OOXML readback requires exact four sheets, date metadata, RTL, no formula, three heading rows only on empty detail sheets, and one person row with original immutable ID and explicit zeros. Verify unchanged SQLCipher counts and existing audit history, clear report and receipt. Twelve additional source guards and negative mutations, mandatory Release marker. No production logic, schema, roles, prior tests, timeout or packaging change. Prior return process completed in about 92 seconds in run 46634898854; retain its 300-second hard bound. No new dedicated group export audit is claimed; existing read-only export audit behavior remains. Physical multi-page acceptance, dedicated group export audit, broader security/performance/functional and visual acceptance, 69-route final matrix and four-package approval remain outstanding. Source candidate review 69/69; official functional parity 0/69. Windows CI pending.

## CI optimization — parallel independent native acceptance after 13.04m

Base `ca39af36f7e22074ae233762dddc359b7a217dbd` (#206 exact-head Core 46643570871 and Release 46643569825 passed). Actual package-job log spans: #199 21m00s, #203 22m18s, #205 17m41s, #206 17m24s; #206 primary exit 12:26:56 UTC, bulk exit 12:35:13, return exit 12:37:09. Runner variability is substantial. The three formerly sequential WPF processes use independent disposable SQLCipher databases, so run them in a separate native-acceptance matrix (primary/bulk/return, x86 development; x86+x64 full) in parallel with preflight, nine shards, and legacy E2E. Each leg checks out the same workflow commit, compiles its own isolated probe, retains its exact exit-code, checkpoint, cleanup and 720/1200/300-second timeout gates. Packaging depends on ALL native matrix legs plus every previous dependency; isolated publish audit and actual customer package steps remain intact. Existing test-first contracts updated for the stricter dependency and negative mutations. No production code, test cases, package selection, or per-process limits changed. Separate jobs may consume more total runner minutes; wall-clock improvement needs measured CI and depends on runner capacity. Do not claim speedup until actual exact-head results. Next functional phase remains multi-page selection (13.04n), pending CI optimization acceptance.

### Parallel acceptance correction — synchronize foundational and WebView contracts

Core 46650374717 job 142652616971 failed at Phase00–01 inventory test line 134; Release 46650374659 preflight job 142652617702 reported the identical failure. The original dependency literal omitted the newly mandatory native-acceptance matrix; no application failure was established. Update both the foundational inventory assertion and the later WebView self-check ordering assertion, identified by reviewing the workflow-invoked contract scripts. Scope the inventory guard to the actual package and native job bodies, checking all dependencies, the three scenarios, independent execution, no continue-on-error and no duplicated probe within packaging. Preserve existing package acceptance and test gates. No app, timeout or scenario changes. Exact-head Core and Release execution and measured speedup remain pending.

## Owner-provisioned Windows Authenticode (stacked change; not a functional phase)

Use WINDOWS_CERT_BASE64, WINDOWS_CERT_PASSWORD and WINDOWS_CERT_ALIAS only in trusted full release package jobs on main or version tags, never PR or development signing. Sign first-party AlTamam executable(s) before creating Portable ZIP and sign compiled Setup EXE before SHA-256 metadata and upload; preserve third-party Microsoft signatures. Import the PFX temporarily into the runner's current-user certificate store without Exportable, select exactly one private-key certificate by matching friendly name, simple subject name or thumbprint, sign using SDK SignTool SHA256 and RFC3161 DigiCert timestamp, then verify trust, signer identity and timestamp. No secret printed or passed to SignTool arguments; remove imported certificate/private key and temporary bingattban.pfx in finally, with always() file cleanup as a second guard. Missing secrets skip unsigned builds, malformed or invalid configured certificate or signature failure blocks publication. Replaces legacy SMTOOL/sigclient2 branch; no project file or production behavior changes. Full release signing with the actual owner PFX cannot be proven from a PR; trusted full workflow must demonstrate real signatures. Existing full mode produces x86/x64 Portable/Installer, development remains unsigned x86 Portable. Both workflows run no-secret contract and PowerShell parse/skip tests. Branch stacked on #207 without changing its head; merge #207 only after exact-head gates and then retarget/review signing PR before merge.

### Signing CI correction — allow cleanup, never bypass test success

Core 46653031531 (142661990881) and Release 46653031654 (142661992016) both reached the native authentication source contract and failed the same assertion: Native acceptance must run independently and fail closed. All nine Release shards, independent TRX verification, legacy Windows UI and all three native Windows acceptance jobs passed; signing's no-secret preflight passed before the later guard. The original string check rejected any occurrence of if: always() in the package job, including the required temporary PFX cleanup step. Keep the hard job dependencies, disallow job-level conditions and continue-on-error, distinguish step conditions using their actual indentation and step boundaries, and allow exactly the named deletion-only cleanup body. Reject unconditional build/upload, job bypass, error suppression and extra cleanup commands with five targeted negative mutations. No workflow, product, signing or timeout changes. Fresh exact-head Core/Release acceptance pending; actual PFX signing requires a trusted full release, not PR validation. #207 remains unchanged and has passed both workflows.

## Phase 13.04n — physical multi-page native group selection

Base `2ff9cd22e28b70e88e53593f178e8240ea474229` (#208 exact-head Core 46655687093 and Release 46655687077 passed, then retargeted to unchanged main tree and merged). Extend the isolated return scenario after previously verified empty-period workbook. Seed 100 synthetic valid identity and assignment triples atomically in the disposable SQLCipher DB; no production seed path or synthetic attendance/history beyond initial identity and assignment. Actual native administration refresh shows 101 records. Explicit WPF highlight/approve first page, report/preview, navigate to second page (clear stale review without losing approved ID), approve second ID, revisit first page, reject duplicates, reconcile exact two identities and exclude all 99 others in canonical report and fresh Excel preview, remove off-page identity via its bound button, refresh exact singleton report, preserve DB counts and prior workbook hashes, scrub selection then durable logout. Twelve additional source guards and negative mutations, mandatory checkpoint. Keep existing 300-second return scenario bound, all parallel CI jobs, signing code, production logic and package policy unchanged. Physical execution pending; actual certificate signing still needs trusted full release verification. Next: dedicated group export audit, security/performance, complete functional and visual parity, four packages and migration cutover.

### Phase 13.04n correction — deterministic second-page boundary

Release 46660926303, return job 142689929405, compiled successfully and passed prior return and empty-period workbook checks; failed with InvalidOperationException Sequence contains no matching element during the new paging stage, not a timeout. Canonical native filter uses pageSize=100, PersonRosterService orders by CurrentVisibleName then PersonId. The 100 ASCII synthetic PAGING names fill page 1, leaving only the prior Arabic return identity on page 2; the probe incorrectly required a synthetic PER-PAGING identity there. Seed 101 synthetic identities instead (102 persons including original), verify complete expected page-1 ID set and exact two rows on page 2, select explicit IDs 001 and 101, exclude 100 unselected people and retain all earlier report/preview/removal/DB/hash checks. Add three source guards and negative mutations plus trace stages with explicit boundary diagnostics. No production code, signing, workflow timeout or coverage change. Fresh Windows acceptance required.

## Phase 13.04o — durable group Excel export audit and fail-closed rollback

Base `f6a0119b9056a7e4067aa014a8412e64f9870481` (#209 exact-head Core 46664837982 and Release 46664837963 passed). Canonical group export now resolves and verifies the same live manager principal repeatedly, uses existing BridgeAuditWriter and encrypted write transaction, records PERSONNEL_EXCEL_EXPORT with nativeGroup mode, file basename, exact SHA-256, approved fingerprint, filter scope and counters only, no personal records or full path. Audit must commit before a success receipt; audit error cleans up the newly created workbook, ownership tracking protects preexisting partials. Preview remains read-only. Reuse same operation code as individual export; no new bridge action, schema, permission or UI change. Actual WPF populated and empty export must add exactly one audit; independent SQL checks real actor, prior hash, actual workbook digest and counters. Test-only trigger deliberately aborts audit, verifies no receipt/partial/new file, unchanged old hashes and audit count, and consumed approval; remove trigger in finally. Source guards and negative mutations, mandatory bulk checkpoint. Keep all prior tests, parallel CI, signing and process limits. Filesystem publication and SQLite transaction are not a single crash-atomic resource; cleanup covers handled failure, not abrupt process/power loss or external filesystem denial. Windows execution pending. Next: security/performance review, all route parity, four packages and cutover.

## Security review S1 — bind group export approval to the configured destination

Base `146bf4490e40e6a5c8cd0a42f6e7c89ba66a5cdc` (#210 exact-head Core 46670545024 and Release 46670544980 passed, merged). Found group preview authorized source but not folder; an independent configuration change after approval could redirect the export. Match existing individual-export policy: hash source fingerprint and canonical safe destination together, keep source-only fingerprint for paginated data drift, revalidate destination before writing, immediately before/after atomic move and before audit transaction. Missing/unsafe destination now fails preview without creating a file. Real WPF regression changes only the disposable fixture setting after preview, verifies stale confirmation fails without output/audit, a fresh approval differs, restores original setting and verifies prior workbook hashes and ledger. Unit test plus seven source guards and runtime checkpoint/negative mutations. No role, schema, signing, timeout or CI coverage changes. This is a scoped security improvement, not a full security audit; filesystem reparse/TOCTOU and crash-atomic cross-resource recovery still require separate review. Windows execution pending.

## Security review S2 — reject output-directory reparse redirection

Base `bf8dd354d7940a32216211ca545c0187249a4bfd` (#211 exact-head Core 46675175301 and Release 46675175178 passed and merged). Shared OutputDirectorySettings previously checked lexical containment and drive type but did not inspect reparse points. Reject any reparse/non-directory component in the selected existing output directory and its ancestors, including drive root, using File.GetAttributes; fail closed on existing handled filesystem errors. Recheck SaveAsync immediately before its write probe; existing preview/commit and backup checks inherit shared policy. This intentionally disallows junctions, symlinks and other reparse-backed output folders, even if benign; select a real local directory instead. Real Windows disposable fixture creates junction to a protected database descendant, checks direct and nested rejection, actual WPF preview failure with no file/audit, deletes junction nonrecursively and verifies target sentinel and old exports. Five policy guards, five runtime evidence guards and negative mutations; mandatory Release checkpoint. No database schema, production data, signing, parallel CI or process limits changed. This is a bounded path hardening step, not an atomic handle-based guarantee against concurrent filesystem replacement, DOS aliases, or abrupt termination. Windows acceptance pending.

### Security S2 CI correction — bounded return probe and grouped SQLCipher readback

Release 46679958855 (main, job 142758229465) and 46680449871 (PR #212, job 142760012429) both passed preflight, nine Release shards, TRX coverage verification, WebView E2E, native primary and bulk (including S2 in the PR). Both return probes progressed through empty-period workbook publication and multi-page duplicate rejection, then exhausted the 300-second process limit; no functional assertion or build error was reported. The return fixture intentionally disables connection pooling. Six groups of independent readback assertions previously opened 29 separate encrypted connections. Execute those same 29 SQL statements with unchanged expected counts in six fresh connections, execute every check even on mismatch, log count mismatches and fail the enclosing assertion. No pooling change or production-code change. Set only the return process ceiling to 420 seconds (hard bound, not a fixed delay), retaining 60-second per-condition waits, other scenarios, cleanup, all runtime checkpoints and pre-package dependencies. Add source guards and negative mutations for the grouped checks and timeout diagnostics. Actual runtime improvement and exact-head Windows acceptance remain pending. No direct main write; fix on #212.

## Security S3 — verify local Excel package XML and publication byte integrity

Base `a3228c1813c84af133253e62cb204e4d0ef46609` (#212 exact-head Windows Core 46686212416 and Release 46686212345 passed, merged). Shared ReportWorkbookCommit previously checked only existence of ZIP parts, so malformed/truncated XML or duplicate ZIP names could pass its structural gate. Require root and workbook relationship parts, case-insensitive unique entry names, correct root names/namespaces for required XML parts, and stream XML/relationship parts to EOF with prohibited DTDs and null resolver. Check cancellation during parsing. Flush and hash validated temporary bytes under exclusive handle; after non-overwriting move, compare SHA-256 of actual published bytes before success, avoiding a second XML parse. Preserve current API, caller cleanup, no-overwrite and existing audit behavior. Add three xUnit tests in existing workbook test class: real four-sheet publication and collision preservation; six independent malformed/unsafe ZIP cases; cancellation before publication. Extend existing mandatory group Excel contract with negative mutations and validation ordering. No production schema, signing, timeouts, workflow topology or permissions changes. This is a structural/byte integrity gate, not full OOXML schema/relationship-target validation or protection against privileged local filesystem races, crash-atomic cross-resource recovery remains pending. Windows acceptance and performance impact require actual CI.

## CI performance P1 — reduce repeated encrypted fixture readbacks

Base `119b174fab6de52927994143c45f700b362773f9` (#213 exact-head Core 46691243621 and Release 46691243954 succeeded and merged). Successful Release elapsed span from first non-skipped job start to final job end: 46664837963 = 1056s; 46670544980 = 1104s; 46686212345 = 1238s; 46691243954 = 1508s. Corresponding bulk job durations 851, 918, 1019 and 1243 seconds. Latest primary 711s, return 354s, slowest deterministic shard 505s, package 122s, legacy E2E 214s. The latest bulk step consumed 1221s including publish, close to its 1200s process bound; logged real WPF group/report/transfer/separation steps continued normally. Job duration includes build/startup and runner variance, and increasing coverage contributes to runtime growth; do not attribute all growth to S3 or claim a measured speedup before new runs.

Apply existing CountsMatchAsync (fresh nonpooled encrypted connection, all SQL statements executed and compared, mismatch diagnostics) to primary and bulk readback assertions. Preserve all SQL and expected values, verified exact ordered comparison of original and rewritten assertions. Primary groups 68 queries into 19 connections (49 fewer); bulk groups 79 into 23 (56 fewer); total 147 SQL checks, 42 connections instead of 147, 105 fewer (71.43% within changed groups). Existing return grouping untouched. No change to application code, security, WPF interactions, fixture state, SQLCipher configuration, job topology, nine shards, runtime checkpoints, timeout values, or signing/packaging. Extend the existing mandatory source contract with scoped group and assertion counts. Windows CI and comparative timings pending. If bulk remains the critical path, evaluate independent fixture partitions with full preserved end-to-end coverage rather than removing tests or lowering security; do not move to next security phase until acceptance.

## CI performance P2 — parallel native bulk reports and movements

Base `cf9def3a2a750e99063cd0f7fde0a11f3f6a5c79` (#214 exact-head Core 46699016382 and Release 46699016396 passed and merged). P1 measured Release span 1508s -> 1344s (10.88% reduction); primary 711s -> 515s (27.57%); bulk 1243s -> 1147s (7.72%); Core span 477s -> 597s, demonstrating runner variance. Bulk remains the critical path. Separate mandatory bulk reports/security and movements matrix legs (primary, bulk, movements, return). Both own random-key nonpooled SQLCipher fixtures, real native founder login, three WPF-created people and real initial/revision attendance; both publish real individual workbook. Reports leg retains every existing monthly, individual, group filter, export, audit failure, destination and junction assertion. Movement leg creates a real group workbook via the same canonical WPF commands and audit, verifies prior individual workbook/hash and no partial, closes review, then runs the original cross-site, internal/external transfer, date boundary and separation sequence unchanged. Both verify durable logout. All previous runtime checkpoints required in their respective mandatory leg; extra movement fixture and pass markers, scoped gate checks and negative mutations. Preserve original connected scenario as optional --bulk-all for additional integration diagnostics (not run in routine CI); no assertion code removed, but full original report-to-movement continuity is not run as one process during ordinary CI. No sharing of state or artifacts between legs, no change to encryption/production code, nine shards, build modes, signing, package gate, or timeouts; more runner minutes are possible. Need real CI comparison before claiming P2 speedup. This precedes further security work.

## CI performance P3 — target exact Release test project builds

Base `67252eec239aa44c316daf355e12d2f831bbd3ca` (#215 exact-head Core 46705113869 and Release 46705114538 passed, merged). P2 measured successful Release span 847s versus P1 1344s and S3 1508s (43.83% below S3); bulk reports 560s, movements 502s, primary 517s, return 357s, Core span 428s. Nine shard restore/build steps 24–49s in P2, while the eight ordinary shards only execute AlTamam.Tests. Each of those eight now restores and builds the exact AlTamam.Tests.csproj including all transitive project references on its own fresh Windows runner, instead of compiling unrelated desktop and extra test projects. The other shard retains full AlTamam.slnx restore/build and both independent Phase02 and Phase03 projects. Core, independent WebView E2E, native WPF matrix, full architecture compilation, preflight NuGet audit and signing/package paths remain unchanged. All nine FQN filters, TRX verification, test identities, suite commands, no-build/no-restore execution and package dependencies are byte-for-byte unchanged. Explicit immediate failure guards for both shard restore and build; extend existing mandatory performance contract in both workflows with scoped exact build block, one restore/build, dependency and independent suite checks and seven negative mutations. Avoid cross-run compiled-binary caches or a central build dependency that could serialize testing; expect modest runner-work savings, not necessarily wall-clock improvement because WPF remains critical path. Actual CI and comparative timings pending. Next P4 evidence-based shard balance; no further security changes until this stage passes.

## CI performance P4 — measure shard balance before moving test classes

Base `59f9142699c3ecdf92138fa373577dd3e1531168` (#216 exact-head Core 46708464545 and Release 46708464645 passed and merged). Successful P3 vs P2: eight targeted restore/build steps aggregate 189s vs 359s (47.35% less runner time, not wall time); Release first-job-start to last-job-end 1153s vs 847s; Core 448s vs 428s. P3 longest shard other 494s, bridge-heavy 418s, performance 314s; longest native movement job 932s vs P2 502s. Native code is unchanged by P3; movement log shows sequential progress through genuine fixture creation, attendance revisions, publication, cross-site and transfer/separation checks. Actual cause of runner-to-runner runtime variation not isolated. Reallocating deterministic test classes now cannot shorten the measured native critical path, so retain all nine exact FQN predicates and baseline counts. Instead append per-suite timed/total coverage and cumulative case seconds plus top three measured classes per suite, from the eleven retained TRX files, to existing verifier stdout and GitHub job summary after successful mandatory attestation. Exact integer TimeSpan ticks, missing durations unknown, no theory arguments printed. Diagnostic failures warn and never substitute for real test success; existing coverage failure remains fatal. Three regression tests and ordering contract. No additional jobs, network calls, test execution, cache, timeouts or production code changes. Reassess actual balance across repeated verified reports before moving classes. P4 provides measurement, not a new guaranteed speedup. P5 review cache and P6 measure/adopt stable baseline; then resume security roadmap.

## CI performance P5 — preserve working NuGet cache and guard clean builds

Base `eaac9578ab7ac801e3f979c0b0ae9cee85491f66` (#217 exact-head Core 46714703776 and Release 46714703783 passed and merged). P4 verified 1,261 distinct main-suite cases, 18 independent integration cases and 1,174 unit cases; all had valid TRX durations. The latest Release span was 1163s versus P3 1153s, Core 621s versus 448s. Movement 502s versus 932s; native primary started 313s after the first Release job and ran 626s, finishing at 939s. The latest nine-shard verifier finished at 655s, so rebalancing those shards would not shorten that run's critical path. Actual runner scheduling cause not established. All 16 cache-enabled Release jobs restored the same 88,817,469-byte (~85 MiB) NuGet cache successfully, with no primary-key miss; inspected Core also hit. Keep current package-download cache and key unchanged; avoid cold-cache churn, caching bin/obj or test results, and conditional skips on cache hit. Extend mandatory performance guard to all existing cached .NET jobs, exact uncached clean-machine bootstrap, action inventory, no additional cache actions, no cache-hit-controlled logic, no custom NuGet path or ignored restore errors. Nine targeted negative cases exercise missing cache on both native/UI jobs, accidental clean-machine caching, additional binary cache, cache-hit skip, restore error suppression, redirected package path, wrong cache dependency and wrong action version. Existing workflows, build/test logic, security, signing, gates and timeouts unchanged. This is a cache safety/efficiency review, not a claim of new speedup. P6 compare multiple successful runs and critical-path delays, then return to remaining security tasks. Full signed four-package acceptance remains outstanding.

## CI performance P6 — adoption baseline

P5 exact-head Core 46719786717 and Release 46719786764 passed, merged as `f9859adebf3dc07f20d4f816caecdfbc7a19e43e`. Recorded six successful development-mode pairs, the exact source run links, timing definitions, limitations and ongoing review protocol in [CI_PERFORMANCE_BASELINE.md](CI_PERFORMANCE_BASELINE.md). Latest Release 815s vs S3 1508s (45.95% lower); P2–P5 median 1000s (33.69% lower than single S3 baseline); latest Core 592s vs 477s (24.11% higher). Latest independent TRX attestation 1,261 main + 18 integration + 1,174 unit cases passed. No changes to workflows, production code, package modes or mandatory gates. P6 exact-head acceptance pending; next return to S4 security review, retaining the evidence-based performance protocol.

## Security S4a — verified workbook rollback and ownership checks

Base `1db0f8833cebac523b95111c776a9630c284303a` (#219 exact-head Core 46723611650 and Release 46723611949 passed; P1–P6 adopted). Shared workbook commit returned no digest and attempted path-only deletion after post-move failure; group audit rollback likewise deleted by filename. Return the verified pre/post-move SHA-256 bytes from the existing commit helper (other callers may ignore the result). On shared post-move failure or group audit failure, only attempt deletion if path is absolute, existing ancestors and file are not reparse points, file is not a directory and contents still match the original verified digest. Warn if safe rollback is not possible, and avoid promising that no file remains. Group audit independently reads the current bytes and refuses mismatched digest before ledger commit. Keep original live principal checks, safe directory checks, audit transaction, no-overwrite, cancellation, and partial ownership flag; add safe-directory/type checks before partial cleanup. Regression proves genuine workbook hash, changed bytes preserved, directory and invalid hash refused, matching file removed and absent file handled. Existing real WPF audit fault test remains mandatory. Extend source guards and mutations. No DB schema, startup recovery, workflow, signing, timeout or role changes. This is best-effort content-based rollback, NOT proof of file identity or atomic defense against privileged concurrent replacement between checks and deletion. Other exports' separate rollback routines still require review. Unexpected termination between move and audit can leave an unaudited workbook; persistent recovery/reconciliation remains S4b, do not automatically delete old files by name. Windows execution pending.

## Security S4b.1 — interrupted export ownership and batch rollback

Base `a51b0062752db6845c515b8d01d1362ba0e21eb5` (#220 exact-head Core 46728701901 and Release 46728701900 passed and merged). Legacy personnel and monthly exporters unconditionally deleted the deterministic .part path in finally even if CreateNew failed because another operation or interruption left that file. Track ownership only after successful CreateNew; reset after verified move; revalidate existing safe local directory before create/move/cleanup and refuse reparse/nonfile partial cleanup. Do not recreate disappeared output directories. Legacy personnel audit-failure cleanup now uses the verified publication hash from S4a. Monthly all-sites batch records verified path/hash immediately inside the single publication path, passes the private collection only to its own batch, and rolls back matching files only; no hash fields added to public receipts or schema. Preserve scheduler/manual modes, filename rules, audit transaction, progress and cancellation. Add real SQLCipher regressions for collision with an interrupted partial in both services; assert original bytes, no new final file and unchanged personnel audit count. Existing batch count-drift and real WPF acceptance remain required. Source guards and negative mutations. No automatic deletion or adoption of preexisting files; interrupted files require operator review. Remaining: native individual dedicated service and durable intent/reconciliation after abrupt termination, including between rename and audit; no crash-atomic guarantee, no protection against privileged concurrent filesystem substitution between checks. No role/schema/workflow/signing/timeout changes. Windows execution pending.


### S4b.1 — Phase 7 contract compatibility correction

Core run 46734227046 failed on the obsolete path-only rollback literal in the mandatory Phase 7 guard, before compilation. Keep all prior invariants and real SQLCipher/E2E coverage. Require verified publication tuple, post-move/pre-receipt recording order, failure-only rollback block, safe parent and hash checks; reject direct deletion and exercise missing safeguards plus unsafe path-only and out-of-order mutations. Require existing interrupted-partial regression. No application code, workflows, signing, build mode, package count or timeout changes. Fresh Windows Core and Release required before merge.

## Security S4b.2 — native individual publication and verified audit rollback

Base `42e60e9c8149dd639cb6110046ee2f0e800ffd53` (#221 corrected exact-head Core 46737703747 and Release 46737703755 succeeded and merged). Native individual exporter still used filename-only rollback and audit metadata without a workbook digest. Reuse the verified publication SHA-256 and safe-path rollback from S4a, recheck configured folder before and after move and before audit, independently hash the published bytes with a read handle held during the audit, store digest and approval fingerprint in the existing metadata, and reject changed bytes before audit. Preserve public ExportAsync signature for existing tests/callers, route the audited path through a private digest-aware core. Catch SQLite audit failures as export failure, retain cancellation and revocation behavior. Restrict temporary cleanup to owned files and safe non-reparse paths. Add real SQLCipher regression replacing the published bytes during authorization and verify no audit and no deletion of replacement; strengthen successful audit readback with exact SHA and fingerprint. Extend mandatory group/individual source guard and negative mutations. No workflow, schema, role, signing, timeout, or public receipt changes. Content comparison is not proof of identity or atomic defense against privileged path replacement. Durable intent/reconciliation after abrupt termination still outstanding; no automatic deletion of interrupted files. Windows execution pending.

## Security S4b.3a — durable native export intent evidence

Base `76638b9fd1b1b06d67abfe57c1446728cb8d30a8` (#222 exact-head Core 46742864234 and Release 46742863991 passed and merged). Add internal per-operation ExportPublicationJournal in existing encrypted AppSettings storage, reserved NativeExportIntent: key prefix; no schema migration, public bridge route or plaintext sidecar. Both audited native personnel export services persist a writing intent before CreateNew, persist prepared SHA256 before rename, compare verified publication digest with prepared evidence, and close the exact intent in the same SQLCipher transaction as the immutable audit (shared operation ID). No report contents, person IDs or session credentials in intent; the approved local path and approval fingerprint are encrypted with the database. Failure/cancellation leaves intent evidence even if rollback removed the files; no automatic adoption or deletion of interrupted files. Existing non-audited individual backend signature remains compatible and does not create a production audit intent. Regression extends real SQLCipher success/failure tests: committed audit clears pending marker, pre-audit replacement observes prepared evidence via separate connection, mismatch leaves replacement and evidence without audit. Mandatory source checks enforce ordering and atomic audit/closure. No schema, role, workflow, signing or timeout changes. This stage is durable intent recording, not completed recovery: read-only authorized reconciliation and handling ambiguous/absent files, restored backups, active operations and pending record lifecycle remain S4b.3b. Actual abrupt-process/power-loss tests are still required; no claim of cross-resource atomicity or guaranteed filesystem durability. Legacy and monthly services not journaled by this change. Windows CI pending.

## Security S4b.3b.1 — read-only reconciliation of pending native export evidence

Base `4fd85a07f2eed13ec75e19d44885f527cc5c9499` (#223 exact-head Core 46746890373 and Release 46746890338 passed and merged). Add trusted backend-only ExportPublicationRecoveryReader. Require live GeneralAdministration principal and recheck full identity/session before each observation and return. Read at most 50 records plus one lookahead from encrypted AppSettings with a bounded cursor and bounded JSON values, detect conflicting audit IDs, validate exact intent shape, canonical paths and native generated filename patterns. Inspect only the currently configured safe local directory, refuse directories/reparse points, cap individual file hashing at 128 MiB, classify missing/writing/matching temporary/matching publication/different bytes/ambiguous/unavailable/audit conflict/invalid evidence without writing or deleting any file or ledger entry. Return safe filename and operation ID, not absolute path, credentials or report content. Tests on actual SQLCipher seed eight observations and prove all file hashes, intent values and audit count unchanged; deny unauthorized/replaced sessions and cancellation. Add mandatory source guards and negative mutations. This is observational readback, not proof of interruption or validity of workbook contents: a live export can be in flight, path checks are not atomic against privileged substitution, restored backups can contain stale evidence. No UI or bridge route yet, no automated adoption, purge, or closure. Next: controlled quiescent reconciliation entry point, explicit administrative resolution policy and process interruption acceptance. No workflow, schema, role definition, signing or timeout changes. Windows execution pending.

## Native settings — pending export evidence panel (S4b.3b.2)

Base `974a95981d05462db2c750f65b105c49f7b6fa5e` (#224 exact-head Core 46750799229 and Release 46750799102 passed). Connect previously accepted read-only export recovery backend to existing Settings / AppearanceAndDiagnostics native WPF surface with a presentation-only DTO, Arabic labels and explicit refresh/clear commands. General administration only, same live principal and revocation token, one native operation lease, review/navigation gate, generation checks before dispatch and after await, immutable results and clear on navigation/logout. Render up to first 50 entries with explicit more-records warning, no raw paths, no automatic recovery/deletion/audit modification, no new legacy route. Four viewmodel regressions and mandatory source contract. Source review remains 69 candidates, zero fully accepted; this adds functional surface to existing native settings, not an additional migrated route. Full paging, active-operation discrimination, actual process-kill and administrative resolution policy remain outstanding. No workflow, schema, signing or timeout changes. Windows execution and physical acceptance pending.

### S4b.3b.2 CI correction

Core run 46755432074 stopped before compilation: the new ExportRecovery.IsBusy operand interrupted the existing Phase 4 literal contract for the Settings review gate. Preserve the original operands and their contiguous ordering; place the new operand immediately after the closing-review gate. Strengthen Phase 4 to require all 15 operands in the actual IsReviewOpen expression and add a negative mutation removing the recovery busy operand. Update the Phase 9 source token and mutation to the new location; no runtime predicate, test coverage, workflow, timeout, schema or permission changes. Full Windows CI must pass on the corrected head before merge.

## Native settings — bounded recovery evidence paging (S4b.3b.3)

Base `cecfc5ee37a753dee34afe604d0a45006a0cdf83` (#225 corrected exact-head Core 46756452577 and Release 46756452535 passed and merged). Replace GUID-key cursor with internal numeric SQLite rowid keyset, including malformed keys; no raw key or absolute path leaves backend. Fetch 50 + one lookahead; use last displayed rowid only for continuation, validate advancing cursor and MoreAvailable consistency in MVVM, display explicit Arabic next-page and restart commands. Preserve existing authorization, review gate, cancellation/generation, immutable rows, safe path checks and read-only policy. New tests: 51 SQLCipher records with malformed boundary, two VM pagination/invalid cursor/session tests; 13 source requirements and negative mutations. Results are live observations, not a transactionally frozen snapshot across pages: concurrent insertion/deletion or database restore/VACUUM may change traversal; restart inspection for changes. No recovery authorization derives from cursor. No auto repair or deletion, schema, workflow, timeout, signing, or new HTML changes. Active-operation distinction and interruption acceptance remain outstanding. Windows execution pending.

## Native settings — process-local active export observation (S4b.3b.4)

Base `ff54c2419e2f7044c80c30f8334b1a3d184a9ae4` (#226 exact-head Core 46760366531 and Release 46760366509 passed and merged). Register each audited group/individual export ID against its database path before inserting the durable journal intent; use disposable operation scope through publication, audit and rollback. Remove only process-local registration on scope exit; never delete durable failure evidence through this registry. Recovery reader captures active IDs before query and checks again before file inspection and after observation, returning explicit ActiveInThisProcess without paths or file content. WPF Arabic label distinguishes observed local activity; absence does NOT prove interruption. Extend genuine SQLCipher replacement and revocation tests to assert active during publication, different bytes or absent file after failed scope, plus one MVVM session-bound active-observation regression. Mandatory source guard and mutations preserve registration ordering and skip file inspection for known active IDs. No schema, signing, timeout, workflow, HTML or permission changes. This is process-local observational evidence only, not a cross-process lock, frozen snapshot, process-kill proof or authorization to recover. Backup restore or concurrent lifecycle changes remain possible. Next: interruption/transaction fault acceptance and explicit administrative resolution policy. Windows CI pending.

## Security S4b.3b.5 — native export SQLCipher transaction fault acceptance

Base `3a1e7b89363a0d1e73c530f467fc45c3d36df2e2` (#227 exact-head Core 46763715636 and Release 46763715768 passed and merged). Add four genuine SQLCipher integration cases on disposable fixtures: reject intent insertion, reject prepared intent update, reject intent deletion after the new audit row exists in the same transaction (individual and group). Preserve a previously committed workbook digest and exact ordered audit hashes, assert failed export cannot retain a newly published/partial file or commit an audit, inspect durable writing/prepared evidence and released process activity, then explicitly preview/retry and verify only one new audit, no prior file mutation and no consumption of older failed evidence. Existing WPF audit-insert rejection and all other mandatory checks remain. Nine source guards and negative mutations. Test-only triggers; no production failpoint, schema, workflow, timeouts or signing changes. These tests exercise transaction failure and normal exception unwinding, not abrupt process death or power loss. Actual process-termination fixtures and administrative reconciliation policy still outstanding. Windows CI pending.

## Security S4b.3b.6 — real abrupt child-process export acceptance

Base `c586f58b0c56613bc4654e2c48ddf5523b1a1d10` (#228 exact-head Core 46768386430 and Release 46768386268 passed and merged). Add test-only child modes to the existing native Windows probe executable. Parent creates independent encrypted disposable fixture, genuine prior audited workbook and then launches two children through the production audited individual service. Child pauses only at existing live authorization callbacks after closed temporary write or after verified publication, emits a specific readiness marker, and is actually terminated by its own parent (nonzero exit required). Reopen SQLCipher in fresh contexts and verify integrity, original ordered audit hashes, prior workbook digest, retained interrupted partial, writing evidence, prepared final digest and nine worksheet parts. No automatic repair. The mandatory bulk Release leg requires the separate crash probe PASS, with own 240-second bound; existing 1200-second bulk ceiling, matrix, package dependencies and all markers unchanged. Test-only process environment conveys random disposable key, not command line or logs. No production code or schema change. Actual process kill tests normal OS durability, NOT physical power loss or group-specific kill; transaction-fault acceptance already covers both group and individual. Administrative reconciliation policy remains outstanding. Windows execution pending.

## Security S4b.3b.7a — conservative administrative review guidance

Base `0180f81180407fed42cdc1462d4f2b8b95bd8a72` (#229 exact-head Core 47114577109 and Release 47114577039 passed, eight native acceptance jobs and four tested unsigned CI candidates verified independently, then merged). Make the existing general-administration-only read-only recovery panel show distinct Arabic guidance for every observation. No evidence is automatically adopted, deleted, renamed, published or closed. Matching publication bytes are not approval; active local observation is not cross-process exclusion; no-file and unavailable are not proof of interruption. Invalid, conflicting, changed and ambiguous evidence is retained for independent audit review. Explicit action policy, cross-process quiescence, fresh authorization, transaction and audit semantics require separate design/approval before any mutation. Add exhaustive enum guidance tests and source negative mutations; preserve existing session, paging, RBAC and read-only protections. No production persistence, schema, workflow, signing or timeout change. Windows CI pending.

## Security S4b.3b.7b — stale recovery evidence rejection

Base `5fe32b448703cf930e0b80db10a7de86bb69bc06` (#230 corrected head Core 47133211641 and Release 47133211655 passed, four packages and independent SHA-256 evidence verified; review thread resolved and merged). Before returning an inspected recovery row, reauthorize the live principal and re-read the configured folder and bounded encrypted intent by exact rowid/key, comparing raw record and audit-conflict flag. If any differ or the record disappears, suppress filename/mode and return unavailable (invalid evidence for malformed IDs); locally active observation remains dominant. Four SQLCipher tests alter the record, remove it, change the folder, or add an audit at the authorization boundary after file observation, verify stale matching results are rejected and bytes retained, and check fresh observations. Add mandatory source and negative-mutation guards. This is read-only point-in-time evidence freshness, not a frozen snapshot, cross-process exclusion, filesystem identity guarantee or administrative authorization. Conservative policy: retain all evidence; require explicit independent review and newly authorized, quiescent, transactionally audited resolution before any future mutating capability. No automatic adoption, purge, role/schema/workflow/signing/timeout changes. Windows CI pending.

## Security S4b.3b.8a — cross-process exclusion design gate (proposal)

Base `3a7ce8f0f99388f00e1fe996a7fe0ccb797f24ab` (#231 merged; Core 47150804794 and Release 47150804973 passed, all four CI candidates accepted and independently hashed).

Before implementing any mutating reconciliation, require the following contract:

- Use a database-scoped interprocess exclusion mechanism shared by both native audited export services and any future reconciliation writer. Do not derive identity solely from a user-entered path: aliases, case differences, junctions and hard links must not silently create independent lock domains. Unsupported identity or inaccessible lock must fail closed.
- Hold the exclusion lease from before durable intent creation through publication, audit commit and all rollback/cleanup. A future reconciliation writer must acquire exclusive access before rereading evidence and retain it until its audited transaction and cleanup complete. No thread-affine mutex held across asynchronous continuations.
- Do not interpret missing local activity, an abandoned lease, matching bytes or successful acquisition as proof of interruption or permission to publish. Reauthorize the current general administrator, verify the exact evidence and approved folder again, and reject changed, missing, ambiguous or inaccessible evidence. Older binaries and external filesystem writers are outside cooperative exclusion; require a deployment compatibility boundary before enabling mutation.
- Preserve read-only recovery and all existing exports until implementation and acceptance are complete. No new action, automatic adoption, deletion, schema or permission change in this design step.

Acceptance gate for implementation: independent Windows child processes on the same disposable SQLCipher database must demonstrate exclusion across x86/x64, concurrent individual/group exports, cancellation, abrupt process termination, reacquisition and exception cleanup. Verify distinct databases do not unnecessarily block each other; test path aliases, unsupported identity and denied lock access.

Mandatory contention matrix (both acquisition orders, with independent process readiness and bounded waiting or explicit rejection):
- Individual/individual, individual/group, and group/group audited export pairs.
- Before enabling any reconciliation writer: individual/reconciliation, group/reconciliation, and reconciliation/reconciliation pairs, including same and distinct pending intent IDs on the same database. A test-only stand-in may validate the primitive but does not establish integration acceptance for the future actual writer. The waiting or rejected writer must not create or change files, intents or audit rows before acquiring the common lease. Holders must retain the lease through audit commit or rollback and final cleanup; validate release only after those boundaries.
- After forced termination at the writing and prepared/publication boundaries, demonstrate reacquisition by an independent process. With no fresh explicit administrative approval, even a successfully acquired lease and matching workbook digest must not authorize publication, adoption, deletion, intent closure or a recovery audit. Require unchanged retained evidence, workbook bytes, filenames and exact ordered audit hashes after the rejected attempt; compare against a fresh readback after termination and before reacquisition. Repeat with revoked or replaced session and changed evidence after acquisition. The original approved workbook and its audit must survive every rejection.

Retain all existing mandatory tests and four-package CI acceptance. Physical power-loss durability is not implied. Any future mutating policy requires explicit approval separately. A successful primitive-only test cannot waive integration tests against the eventual reconciliation writer.

Status: proposed design only; cross-process implementation and tests not yet delivered.

## Security S4b.3b.8b — cooperative native export file lease, initial implementation

Base `be791bc11e7b9c0bca75b4239a02e1bb542e68d6` (#232 exact-head Core 47177687561 and Release 47177687681 passed, four candidates verified, both review threads resolved and merged). Implement a shared immediate exclusive Windows byte-range lease on the actual existing database file, at 1 PiB (outside the SQLite addressable file and VFS lock range), without writing bytes or creating lock sidecars. Fixed NTFS only; reject reparse paths, unsupported platforms/storage and inaccessible or contended handles. The owning handle is held by the journal from before either audited export core begins through durable intent, publication, audit and rollback/cleanup; close on success, exception or cancellation. Both audited writers fail closed on acquisition failure and must not write output or ledger evidence. No reconciliation writer is enabled, no automatic recovery, schema, workflow or signing change. Add same-process real SQLCipher integration covering both rejected writers, prior bytes/audit hashes, cancellation, missing path, distinct file and successful retry, plus mandatory source gates and mutations. Windows CI pending. Independent processes, actual hard-link/case alias tests, cross-architecture contention, abrupt release/reacquisition and denial after termination remain 8c; no full cross-process acceptance claim. Older clients and noncooperating writers are outside this lease; unsupported storage is deliberately rejected. References: https://learn.microsoft.com/en-us/windows/win32/api/fileapi/nf-fileapi-lockfile and https://www.sqlite.org/limits.html.

## Security S4b.3b.8c.1 — independent process contention during abrupt export

Base `15f57312946aa99ab3fe4343bb9c31d45b888f77` (#233 exact-head Core 47182588784 and Release 47182588622 passed; four packaged binaries and independent SHA-256 evidence accepted, no unresolved review, merged). Extend the already mandatory real native crash probe in the x86 and x64 bulk jobs. At both existing writing and published child pause boundaries, the parent attempts genuine audited individual and group exports using valid previews and live authorized synthetic principal; requires the specific lease failure message and confirms holder remains alive. Independently capture and compare exact intent keys/values/timestamps, all report filenames and byte hashes, and ordered audit hashes after each rejection. Kill only the parent-owned child; then acquire and release the lease and compare the same evidence again, proving that the primitive alone does not mutate retained evidence. Existing fresh SQLCipher integrity, prior workbook and interrupted file checks remain. Twelve source guards and negative mutations; no workflow, timeout, production, schema, signing or permission change. Windows CI pending. This exercises independent processes of the same architecture on each x86/x64 runner, not mixed-architecture contention, group holders, path aliases or an actual reconciliation writer. Those remain required; no claim of complete 8c acceptance or authorization to enable mutating recovery.

## Security S4b.3b.8c.2 — real group holder contention and abrupt termination

Base `b7b3bf0090d7a51619b25a66fc7083ed93b5bf10` (#234 corrected exact head Core 47191054218 and Release 47191054232 passed, four package candidates accepted and independently hashed; merged). Extend mandatory native crash acceptance to run a second isolated encrypted fixture with the genuine audited group service as the child holder, at closed temporary writing and verified publication boundaries. Existing individual-holder cases retained. The parent exercises both valid individual/group contenders while the child is alive, verifies exact evidence preservation, terminates only its own child, and reacquires without mutation. Validate intent mode and expected four group or nine individual worksheet parts, prior audited workbook, hashes, and SQLCipher integrity separately per fixture. Nine mandatory source guards and mutations; unchanged CI limits and package dependencies. Windows execution pending. Same-architecture independent processes in both mandatory x86/x64 bulk legs; mixed architecture and path alias acceptance still outstanding. No actual reconciliation writer exists; primitive acquisition is not reconciliation authorization. No production behavior, schema, signing, workflow or timeout changes.

### S4b.3b.8c.2 — bounded CI partition correction

Release 47195919410: all nine deterministic shards, verifier, pre-package E2E, and seven of eight native acceptance jobs passed. x86 bulk passed the ordinary bulk scenario and individual crash holder, then the combined individual+group crash process exceeded the original 240-second total. x64 bulk completed both. Split the two fixtures into distinct mandatory process invocations within each existing bulk matrix leg, with separate 240-second fatal timeouts, independent exit-code and mode-specific PASS checks, and separate logs. Keep the optional combined command and all four interruption boundaries, contention and exact-evidence assertions. Add non-secret stage timestamps, source guards and negative mutations; maintain the per-child 90s bound, 1200s bulk bound, 30-minute job limit, all package dependencies and four-package acceptance. No production or schema changes. Total allowed crash execution is now up to 480s (240s per fixture); actual time depends on runner performance. Windows CI pending.

## Security S4b.3b.8c.3a — same-file path alias contention

Base `af255e20d8e8188d1c8ca7eb7d354eeb791c67b6` (#235 corrected exact head Core 47203392384 and Release 47203392367 passed; both crash fixtures, all eight native legs and four independently hashed package candidates accepted; merged). Extend existing mandatory individual/group child-holder fixtures in x86 and x64 bulk legs: create a genuine NTFS hard link to the synthetic database before child acquisition, and verify case and normalized dot-segment aliases plus the hard link acquire successfully when idle, reject with Windows ERROR_LOCK_VIOLATION (not an arbitrary I/O failure) while the independent process holds its lease at both interruption boundaries, then reacquire successfully after termination. Compare exact retained intents, workbook filenames/digests and audit hashes around alias tests. Do not open SQLite through hard links: WAL/SHM sidecars use path names; the test concerns kernel exclusion only, not safe alias-based database access. Add twelve mandatory source guards and mutations. No production, schema, workflow, signing or timeout changes. Mixed x86/x64 contention on the same runner and reparse/denied-access acceptance remain separate; no mutating reconciliation writer exists. Windows CI pending.

## Owner-directed temporary package policy — 2026-12-04

Owner explicitly requested that only AlTamam-Portable-Windows-32bit be produced automatically until a separate explicit request to generate all four packages. Applied to this repository only, alongside S4b.3b.8c.3a on the existing PR #236. PR, main push and v-tag triggers keep the complete deterministic test suite, independent shard verifier, WebView E2E and all eight x86/x64 native runtime scenarios; only after those pass, build and test the single x86 Portable ZIP, uploaded under the exact artifact name AlTamam-Portable-Windows-32bit with its versioned ZIP and development-only provenance. Independently verify SHA-256. Do not run x64 packaging or produce either Installer in development mode. A v-tag alone cannot select full mode. Only workflow_dispatch with explicit build_mode=full authorizes all four candidate packages; keep full package acceptance, signing and independent four-file audit and the manual clean-machine gate intact. No GitHub Release publication or final release/owner acceptance claim. Do not change other repositories. Previous four-package candidates remain historical evidence and are not deleted. This change supersedes the automatic four-package policy for this project until the owner requests otherwise. Windows CI pending.

## Security S4b.3b.8c.3b — real unsafe path and unavailable handle rejection

Base `08d0377604461eb75c662a1117438f393b2dd79f` (#236 exact head Core 47208436711 and Release 47208436749 passed; eight native legs, nine deterministic shards, sole AlTamam-Portable-Windows-32bit artifact 15777361474 and independent SHA-256 acceptance verified; merged). Extend each existing individual/group crash fixture on both architectures: while the encrypted fixture is idle, create a real Windows directory junction to its database directory and require explicit reparse rejection, remove only the junction non-recursively, then hold a genuine incompatible read-only sharing handle and require ERROR_SHARING_VIOLATION from the production lease acquisition. Release the blocker, reacquire the canonical lease and compare exact retained intents, report filenames/hashes and ordered audit hashes. No SQLCipher access through aliases, no ACL changes, no production code or workflow changes. Twelve mandatory source guards/mutations. Sharing denial is tested, not every Windows ACL or unsupported filesystem configuration. Mixed-architecture simultaneous holder/contender remains separate. No reconciliation writer or automatic mutation enabled. Only the owner-approved default x86 Portable development package is generated after all tests. Windows CI pending.

## Security S4b.3b.8c.3c — real Windows DACL denial and restoration

Base `9083df759375fa1f05d43947b7b709db243d5c65` (#237 exact-head Core 47215043954 and Release 47215043621 passed, eight native legs, nine deterministic shards, sole Portable x86 package acceptance and independent SHA-256 audit passed; merged). Extend the existing isolated individual/group fixtures on both Windows architectures with a genuine current-user WriteData deny ACE on the synthetic database only, require retained read access and ERROR_ACCESS_DENIED from production lease acquisition, restore the original DACL in finally and verify the original access descriptor, canonical reacquisition, exact database bytes and retained intent/report/audit evidence. Eleven mandatory source guards and negative mutations. No production, schema, workflow or package-policy changes. Mixed-architecture simultaneous contention, unsupported filesystem configurations and real reconciliation writer remain outstanding. Windows CI pending. No automatic reconciliation or final release approval.

### S4b.3b.8c.3c — protected fixture baseline correction

Release 47219896979: both x86/x64 bulk UI scenarios passed, then the individual crash fixture failed specifically at exact DACL restoration; all nine deterministic shards and verifier passed. Packaging correctly skipped. The failure occurs after successful access denial and the attempted restore, not a timeout. Windows can recompute inherited ACEs and descriptor flags on DACL writes; the original inherited descriptor was not a controlled baseline. Establish an explicit protected current-user FullControl DACL on the disposable synthetic database only, read back the actual persisted descriptor and prove initial lease acquisition, then deny WriteData. Restore using a fresh FileSecurity from the persisted baseline in finally and retain strict exact SDDL, protection, canonical ordering, reacquisition, byte-hash and export-evidence assertions. Add ten mandatory guards/mutations and update the restore guard. No production ACL, schema, workflow, timeout or package-policy changes. Inherited ACL round-trip is not claimed by this protected-fixture test; broader inherited ACL acceptance remains separate. References: https://learn.microsoft.com/en-us/windows/win32/secauthz/automatic-propagation-of-inheritable-aces and https://learn.microsoft.com/en-us/dotnet/api/system.security.accesscontrol.objectsecurity.setaccessruleprotection. Windows CI pending.

## Security S4b.3b.8c.4a — mixed architecture kernel exclusion

Base `31eedf6d688983247bb8d0968d9e4a47733af695` (#238 corrected exact head Core 47224373555 and Release 47224373565 passed; eight native legs, nine deterministic shards, Portable x86 artifact 15785180538 accepted and independently hashed; merged). Add a separate mandatory bounded mixed-bitness probe in both existing bulk matrix legs after all previous individual/group crash checks. Publish only the opposite architecture test executable into temporary runner storage. Use a real isolated SQLCipher fixture and hard link, start the opposite-bitness child holding the production database lease, verify actual process bitness via ready marker, require canonical and alias lock violations, compare evidence, kill only the child, reacquire and compare exact database bytes and SQLCipher integrity. Require explicit directional PASS markers, exit code and 120-second outer bound; 21 mandatory guards/mutations. No production or schema change, no customer x64 package, no changed package dependencies or bypass, no automatic reconciliation. This tests the kernel lease across architectures, not yet cross-bitness audited export holders/contenders or all unsupported storage configurations. Windows CI pending.

## Security S4b.3b.8c.4b — mixed-bitness audited export contention

Base `58c213eaa36d0ecb20bca1330494967fda14558a` (#239 exact-head Core 47228368386 and Release 47228368284 passed; eight native legs, nine deterministic shards, sole Portable x86 artifact 15784639570 accepted and independently audited; merged). Retain the successful mixed kernel lease fixture and all same-bitness crash fixtures. Run the actual audited group writer as x64 child of x86 parent, and actual individual writer as x86 child of x64 parent, at both existing writing and published boundaries. Both authorized audited contender services run in each parent, with real lock rejection, exact intent/report/audit evidence checks, child termination, reacquisition, retained file digests and independent SQLCipher integrity. Verify actual child bitness before accepting each ready signal, not path names alone. Reuse opposite test publish and add a mandatory bounded 240-second fixture per bulk leg with direction/mode-specific PASS and fatal exit-code check; 15 additional source guards/mutations. No production code, schema, customer x64 output, package dependency or timeout changes to existing cases. Reverse holder-mode combinations remain a separate incremental acceptance step; this does not authorize reconciliation or final distribution. Windows CI pending.

### S4b.3b.8c.4b — static crash guard synchronization correction

Core run 47232337049 stopped before compilation at NATIVE AUTH PHASE1 CONTRACT FAIL: Native crash acceptance evidence missing. The new bitness-aware ready assertion replaced the old assertion, but its legacy static require and mutation still referenced the old text. Replace both stale references with the actual exact ready-stage match, retaining the separate mandatory full assertion requiring ready, verified process bitness and a live child. Check all direct literal guards and mutation anchors against the three changed probe/workflow sources. No runtime assertion, timeout, workflow, production code, schema or package policy changed. Windows CI pending.

## Security S4b.3b.8c.4c — complementary mixed-bitness audited holder modes

Base `a3fe42d85a78107712f5c3c16eee14eddc2422a3` (#240 corrected exact-head Core 47234203324 and Release 47234203451 succeeded; both actual directional mixed audited markers confirmed in bulk logs, all nine deterministic shards and eight native legs, sole Portable x86 artifact 15789570909 accepted and independently hashed; merged). Add x64 individual holder against x86 parent and x86 group holder against x64 parent using the existing complete audited fixture, both writing/published boundaries, both audited contender services, actual child bitness, exact retained evidence, termination, nonmutating reacquisition and integrity. Preserve both original mixed modes and both kernel lease directions. Require independently bounded 240-second reverse fixture with explicit direction/mode marker and fatal exit code in both bulk legs; 13 mandatory source guards and mutations. Verify all direct probe/workflow guard and mutation anchors before submission (172 direct guards, 436 mutation targets). Existing 30-minute outer job ceiling is retained; aggregate runtime must still fit it, no timeout or safety bypass. No production/schema/package-policy change. Unsupported storage and reconciliation writer remain separate; no production reconciliation approval. Windows CI pending.

## Security S4b.3b.8c.5a — storage admission boundary acceptance

Base `5981e02737a6f9e5e6cde6c846d8ac586c4a9929` (#241 exact-head Core 47237053407 and Release 47237053406 passed; both directional kernel markers and all four mixed audited holder-mode markers observed; all nine deterministic shards and eight native legs, sole Portable x86 artifact 15789782478 accepted and independently hashed; merged). Add genuine production lease admission checks in the existing isolated crash fixtures: fixed NTFS positive baseline, ordinary UNC and extended local/UNC namespace rejection before opening (no network share contacted or created), zero-length file rejection without growth or leaked handle, absent file rejection without creation, pre-cancelled acquisition, subsequent canonical and alias reacquisition, exact database SHA-256 and retained export evidence. Add 14 mandatory guard/mutation targets; precheck 186 direct and 450 mutation literal anchors in probe/workflow sources. No physical disks, production ACL, schema, workflow or package policy changed. This does not demonstrate a real mounted non-NTFS or removable volume, real network-share I/O, or all inherited ACL configurations; these remain separate acceptance cases. No reconciliation writer or final distribution authorized. Windows CI pending.

## Security S4b.3b.8c.5b — actual fixed FAT32 virtual volume rejection

Base `0bb3ebbe1d454e064f4d54fd817211753e1bcc54` (#242 exact-head Core 47247980047 and Release 47247980115 succeeded; all nine deterministic shards, eight native legs and sole Portable x86 artifact 15802705424 accepted and independently audited; merged). Add a mandatory real FAT32 mounted VHD fixture in both existing bulk legs, using only a fresh 128 MiB virtual image on a disposable GitHub-hosted runner. DiskPart creates the new file only; the exact image-to-disk mapping, absent prior disk number, RAW state, virtual bus, size and non-boot/non-system flags must all be verified before initialization and formatting. The C# test verifies actual fixed FAT32 and label, exact production lease rejection, sentinel bytes unchanged and exclusive reopen. Require bounded process exit and mandatory cleanup/dismount. No physical disk may be formatted; no production code, schema, customer packaging, prior timeout or existing test gate changes. 17 added mandatory guards/mutation targets; prechecked 203 direct and 467 mutation literal anchors across changed sources. Windows runner storage privilege/cmdlet availability and actual execution remain unverified until CI; no silent skip. Actual removable storage and inherited ACL cases remain separate, and no reconciliation writer or production approval. References: https://learn.microsoft.com/en-us/powershell/module/storage/get-diskimage and https://learn.microsoft.com/en-us/powershell/module/storage/mount-diskimage.

### S4b.3b.8c.5b — C# async span compilation correction

Release 47252444134: all nine deterministic shards and their verifier passed, but all eight native probe legs failed before execution. CS4007 at ExportCrashProbe.cs:214: .NET 10 overload resolution can materialize ReadOnlySpan<byte> for SequenceEqual before an awaited argument completes. Await the file read into an independent byte[] first, then compare bytes synchronously. Add two direct guard and negative mutation targets for the separated readback and exact comparison. Precheck 205 direct and 469 mutation literal anchors across the changed sources; no stale anchors. No production code, VHD safety guard, runtime timeout, workflow or packaging change. Actual mounted FAT32 runner capability remains unverified because compilation prevented execution. Windows CI pending.

## Security S4b.3b.8c.5c — real read-only NTFS virtual volume and recovery

Base `d720e942f5a9b7c0acbb14e09af862c4d0892cf0` (#243 corrected exact-head Core 47258170982 and Release 47258171015 passed; actual FAT32 STORAGE PASS and VHD CLEANUP PASS in both native bulk legs; nine shards, eight native legs and sole Portable x86 artifact 15807480278 accepted and independently audited; merged). Keep FAT32 fixture unchanged. Create a separate disposable 128 MiB VHD on each hosted bulk runner, verify exact fresh virtual mapping and format only its own partition as NTFS. Check writable admission, real disk read-only transition with independently confirmed OS denial (Win32 5 or 19), matching lease denial, exclusive read reopen and exact sentinel bytes, then restore writable state and prove admission again. Reverify disk identity and state before/after each change; require actual exit/marker for all three modes and dismount/cleanup. Add 19 mandatory guard/mutation targets; prechecked 224 direct and 488 mutation literal anchors. No physical disk, production code, schema or package policy change. No timeout increase or skip. Actual physical removable media unavailable on hosted runner and not claimed; inherited ACL and reconciliation writer remain separate. Windows CI pending. Reference: https://learn.microsoft.com/en-us/windows/win32/debug/system-error-codes--0-499-.

### S4b.3b.8c.5c — enforce read-only at VHD attachment

Release 47327381082: nine deterministic shards and verifier, six native legs, both bulk UI/crash/mixed fixtures, FAT32 rejection/cleanup and writable NTFS admission passed. Both bulk legs failed at the independent OS read/write open assertion after Set-Disk reported read-only. The log does not prove a successful write or the underlying precise cause. Replace in-place disk attribute toggling with full dismount and provider-enforced Mount-DiskImage -Access ReadOnly, then dismount and attach ReadWrite for recovery, as documented by Microsoft. Re-resolve only the exact fixture image; verify new disk mapping against original host disk list, virtual bus and size, partition number/offset/size, NTFS label and current drive letter. Preserve strict independent OS denial (5 or 19), matching production lease error, unchanged bytes, exclusive reopen, all three markers and cleanup; log unexpected open success or actual error for diagnosis. Add 10 direct guard/mutation targets and precheck 234 direct and 498 mutation literal anchors. No production code, package policy, existing timeout or workflow change. Actual Windows runtime pending. Reference: https://learn.microsoft.com/en-us/powershell/module/storage/mount-diskimage .

### S4b.3b.8c.5c — actual write-through denial and volume admission

Release 47332559089: both native bulk legs reached the read-only NTFS fixture and failed because a read/write open succeeded despite verified IsReadOnly=True. Opening alone is not proof of successful storage writes. The isolated sentinel now attempts a changed byte with write-through and Flush(true), requires an independently observed access-denied or write-protect error, and retains exact bytes, exclusive reopen, restored admission and cleanup gates. The production lease queries FILE_READ_ONLY_VOLUME through the actual open file handle using GetVolumeInformationByHandleW before taking the lock; failed queries reject admission, read-only volumes return ERROR_WRITE_PROTECT, and no production database bytes are written. Match the observed denial or explicit write-protect result. Mandatory guard and mutation anchors cover the new behavior. Existing workflows, timeouts, FAT32 fixture, architecture matrix and development packaging policy remain unchanged. Actual Windows evidence pending. Reference: https://learn.microsoft.com/en-us/windows/win32/api/fileapi/nf-fileapi-getvolumeinformationbyhandlew .

## Security S4b.3b.8c.5d — inherited NTFS ACL denial and recovery

Base `43fc9931b4628211cf1a140850f00448dcc634bc`: PR #244 merged after exact-head Core 47358398256 and Release 47358398325 success. Both bulk legs demonstrated real OS write error 19, lease error 19, writable/readonly/restored markers and VHD cleanup. Sole development Portable x86 artifact 15855553898 passed acceptance and independent SHA256 audit. Add a fresh child sentinel under a dedicated parent directory within the existing synthetic crash fixture. Verify a real inherited WriteData deny ACE propagates to the existing child, independent OS open and production lease both reject with error 5, read access and exclusive reopen remain available, restore exact parent and child DACLs, prove renewed admission and byte equality, remove only the synthetic folder, and compare existing export evidence. Both holder modes and both architectures inherit the mandatory fixture; twelve guard/mutation anchors added. No production or workflow/package policy change. Runtime Windows evidence pending. Physical removable media and reconciliation writer remain separate.

## Security S4b.3b.8c.6a — leased read-only recovery after process termination

Base `f2c595418c299a91c93caea66170f28e9a3642a0`: PR #245 merged after exact-head Core 47373148292 and Release 47373148317 passed. Both bulk legs recorded four actual NATIVE INHERITED ACL PASS markers, NTFS protection and cleanup; sole Portable x86 artifact 15863036723 accepted and independently audited. Under the existing reacquired database lease after actual child death at each writing/published boundary, call the real read-only ExportPublicationRecoveryReader, compare every operation ID, mode, safe filename and expected observed state against independently captured durable records, require repeated authorization, then reject a replacement session at the final authorization callback and pre-cancelled readback. Compare exact intent values/timestamps, workbook names/hashes and ordered audit hashes after each case. All existing holder modes and x86/x64 directions exercise this mandatory path; 11 direct and negative-mutation anchors. No production, schema, workflow, timeouts or package policy changes. This is read-only integration, not a reconciliation writer, permission to mutate, or proof of physical removable-media support. Mutating resolution still requires separate approval, implementation and contention tests. Actual Windows execution pending.

## Security S4b.3b.8c.6b — stale evidence after leased recovery observation

Base `312191f90f72df971549dc13ee765ee896e5ea15`: PR #246 merged after exact-head Core 47379681143 and Release 47379680644 passed. Both bulk legs recorded eight actual NATIVE LEASED RECOVERY READBACK PASS markers each, sole Portable x86 artifact 15869525190 accepted and independently audited. Extend the actual leased read-only reader acceptance after child death: change one synthetic intent fingerprint through an exact key/value/timestamp compare-and-swap at the third authorization callback (after observation of the first row). Require stale row unavailable with no filename/mode, independent rows unchanged, identical report hashes and audit chain, and fresh reobservation of valid evidence. Restore exact original intent in finally and compare all evidence. Fourteen direct and negative-mutation anchors. No production writer, schema, workflows, timeout or packaging changes. Actual Windows CI pending. Mutating resolution remains separately gated.

### Remaining native conversion gates (2026-12-04)

PHASE12_ROUTE_REVIEW.json records 69 source candidates, not final parity. SCREEN_MIGRATION_MATRIX.json remains 69 not_migrated with zero functionalParityVerified and productionSwitchAllowed=false in the source review. Do not equate the source candidate count with release readiness. Remaining work: complete bounded security and performance acceptance; close actual route-by-route functional and visual evidence (Dashboard 3, MonthlyAttendance 2, Administration 48, Settings 8, SharedScreens 8), including RBAC, error and cancellation paths and DPI 100/125/150%; validate actual native host startup, scheduler, reminder, backup/restore and data compatibility; review independent deployment and distribution gates. Default development remains original DesktopHost Portable x86 only, after all tests; native package cutover and explicit full four-package mode remain owner decisions. No physical removable-media or clean-machine evidence implied by virtual Windows tests.

## Security S4b.3b.8c.6c — timestamp-only stale journal evidence

Base `9da942eeb81d0e96537be43c6c906370323a67ad`: PR #247 merged after exact-head Core 47405333198 and Release 47405333298 success, all eight native acceptance legs, nine deterministic shards, sole Portable x86 artifact 15881281192 and independent SHA-256 audit. The recovery reader previously compared row identity, serialized intent and audit presence but not UpdatedAtUtc. Include the exact observed timestamp in the readback comparison, suppress stale details when only that timestamp changes, and retain independent rows and fresh reobservation. Add independent SQLCipher bridge regression in the existing bridge-light shard; no journal writer, schema, workflow, timeout or packaging change. Windows execution pending. Point-in-time readback remains read-only, not mutation authorization or protection against all ABA changes.

### S4b.3b.8c.6c — synchronize recovery contract and negative mutations

Core 47410402818 failed in the Phase 9 group Excel static guard before compilation: the prior exact call signature lacked row.UpdatedAt. Synchronize both the required guard and its negative mutation with the new signature; explicitly require the timestamp in both SQL projections, captured row, revalidation signature and ordinal comparison, and anchor the new SQLCipher regression. Preserve all existing fail-closed checks. Reviewed direct and mutation literals against the changed reader and regression source; full Windows execution pending. No production change in this correction, no schema or packaging change.

### S4b.3b.8c.6c — xUnit analyzer compilation correction

Core 47412333361 and Release 47412333440 passed static preflight; all eight native WPF acceptance legs passed. Solution compilation failed with xUnit2031 at ExportRecoveryTimestampTests.cs:82 (Assert.Single over Where), with subsequent missing artifacts and cancelled Release shards. Use Assert.Single(collection, predicate), retaining the exact cardinality assertion and all timestamp, independent-row and fresh-readback checks. Require the corrected overload in the static contract and its negative mutation. TreatWarningsAsErrors and all analyzers, test filters, timeouts, package gates and production behavior remain unchanged. Windows CI pending; no tests bypassed.

## Security S4b.3b.8c.6d — cancellation during recovery authorization

Base `ec94fd3fef08a29d301321eeaf432edd67d329d2`: PR #248 merged after exact-head Core 47444574435 and Release 47444574424 success, all eight native scenarios, nine deterministic shards, sole Portable x86 artifact 15900556808 and independent SHA-256 audit. Check cancellation immediately after both asynchronous principal resolutions, including the final authorization before returning a snapshot. Add four deterministic SQLCipher cases with one synthetic intent: cancel inside the otherwise successful initial, pre-observation, post-observation or final resolver; require the original cancellation token, no extra authorization calls, retained intent and fresh readback. Add seven mandatory source and negative-mutation anchors. No workflow, timeout, schema, mutation writer or package-policy change. Windows execution pending; no physical acceptance or native package cutover implied.

## Phase 12A.1 — real populated Dashboard search acceptance

Base `dc9b37d0368c9c7ed285baa3cde748efbf8bd081`: PR #249 merged after exact-head Core 47471800392 and Release 47471800350 success; eight native legs, nine deterministic shards, sole Portable x86 artifact 15913457137 and independent SHA-256 audit. Move bounded read-only acceptance toward actual route evidence: in the existing mandatory primary x86/x64 WPF probe, use the populated SQLCipher fixture after identity correction. Verify visible RTL dashboard, exact fixed grid columns and displayed identity, disabled single-page navigation, actual bound search by corrected service number, no-match empty grid and clear-search recovery. Compare attendance, identity history and person row counts across the three reads. Add eleven static and negative-mutation anchors. No production, schema, workflow, timeout or package-policy change. This is incremental Dashboard evidence only, not full route parity, pixel/DPI certification, or native package cutover. The 69-route matrix remains unchanged. Windows execution pending.

### Phase 12A.1 — synchronize exact grouped-readback contract

Core 47515493543 and Release 47515493524 failed only in Native Auth Phase 1 static preflight: primary grouped readback count and grouped SQL assertion count changed. All eight native legs, all nine deterministic shards and their verifier and pre-package E2E succeeded; both primary logs contained NATIVE DASHBOARD SEARCH ACCEPTANCE PASS. Packaging correctly blocked. The new search acceptance added exactly one grouped readback and three SQL assertions; update the primary exact baseline from 19/68 to 20/71. Verify all 68 original SQL assertions remain, and retain bulk 23/79 and return six groups. Add explicit required and negative-mutation anchors for each of the three new readback checks. No runtime probe, production, workflow, timeout or package-policy changes. Full corrected-head CI remains mandatory.

## Phase 12A.2 — real Dashboard status-card filtering after revision

Base `c3dfa8e3a513177c276178559650bb454df7c9fb`: PR #250 merged after exact-head Core 47520038502 and Release 47520038611 success, eight native legs, nine deterministic shards and sole accepted/audited Portable x86 artifact 15933682764. Extend the existing primary WPF fixture after the real attendance revision and monthly readback: inspect canonical absence/presence counters, invoke actual bound status-card commands for absence (one), presence (zero), and total force (one), verify selected-card state, page, read-only grid, unchanged independent force total and durable attendance/history/audit counts. Add eleven direct and negative-mutation anchors. Synchronize exact primary readback contract from 20/71 to 21/75 after verifying every prior assertion remains; bulk and return untouched. No production, schema, workflow, timeout, package-policy or route-matrix change. Actual Windows execution pending; not full visual/DPI parity or native cutover.

## Phase 12A.3 — Dashboard site, Arabic name and refresh acceptance

Base `134856d99cc70184528d0a6b5ec3b1e868e29df5`: PR #251 merged after exact-head Core 47527329138 and Release 47527329136 success, eight native legs, nine deterministic shards and sole accepted/audited Portable x86 artifact 15937620018. Extend existing primary x86/x64 acceptance after status-card filtering. Read the fixture's assigned site independently from SQLCipher, select that site and all sites using the real visible ComboBox selection event while the dropdown is open, search by canonical Arabic name, refresh with both filters, clear only name and restore all sites. Check canonical row, selected site, page, force, preserved absence, and durable assignment/attendance/revision/audit counts. Thirteen direct and negative-mutation anchors; exact primary readback baseline 22/79 with all 75 prior assertions retained, unchanged bulk/return. One assigned-site fixture, not proof of multi-site exclusion, physical input, full route parity or pixel/DPI acceptance. No production, workflow, timeout, schema, package-policy or matrix change. Windows execution pending.

## Phase 12A.4 — Dashboard isolation across populated sites

Base `a6eda476ea0ac4fe1f8adc7aa4aa47579281b57e`: PR #252 merged after exact-head Core 47534554813 and Release 47534554761 success; eight native legs, nine deterministic shards, sole accepted/audited Portable x86 artifact 15939224210. Extend the existing bulk cross-site fixture after canonical creation and attendance (three original-site persons, one second-site person). Use the actual dashboard dropdown to select second site, original site and all sites. Check exact displayed service-number membership, read-only RTL grid contract, scoped force and absent/present counters, page and unchanged person/attendance/revision/audit counts. Ten direct and negative-mutation anchors; bulk exact baseline 24/83 with all 79 original assertions retained, primary and return unchanged. No production, schema, workflow, timeout, package-policy or matrix change. Windows execution pending; not full visual/DPI or physical input acceptance.

## Phase 12A.5 — Dashboard real 100-row page boundary

Base `125a16cc679c82251e4fe1791a3ef321daf6cfad`: PR #253 merged after exact-head Core 47537861331 and Release 47537861355 success; eight native legs, nine deterministic shards, sole accepted/audited Portable x86 artifact 15941198148. Reuse the existing 102-person encrypted archived-return paging fixture before group report acceptance, without additional synthetic inserts. Exercise real Dashboard page commands: exact sorted 100 identities and serials, two final rows at 101/102, no duplicates, correct button gating, previous page, search from page two resetting to page one, and clear restoring the full roster. Preserve person/attendance/audit counts; return to Administration for existing group tests. Twelve direct and negative-mutation anchors. All grouped SQL assertions preserved exactly (primary 22/79, bulk 24/83, return 6/29); no auth-guard count change required. No production, schema, workflow, timeout, package-policy or route-matrix change. Windows execution pending; not full visual/DPI or physical acceptance.

### Phase 12A.5 — bounded x86 return probe budget and required runtime marker

Release 47542351141 failed only the x86 return scenario: the actual output includes NATIVE DASHBOARD PAGINATION ACCEPTANCE PASS on both architectures. x64 completed the historical return/group acceptance; x86 progressed to "paging exact two-person preview verified; remove off-page identity" immediately before the 420-second process watchdog expired. Preflight, all nine deterministic shards and verifier, pre-package E2E and seven other native legs passed; packaging correctly blocked. The extra mandatory Dashboard operations consumed part of the shared return budget. Increase only the isolated return process bound to 600 seconds (WaitForExit returns immediately on process exit), retain process-tree termination and diagnostics, 30-minute outer job bound, every existing runtime marker and all grouped assertions. Require the actual Dashboard pagination output marker in the return gate and guard it with negative mutations; keep all acceptance scenarios and the same portable-only policy. No production or test fixture changes. Corrected Windows CI remains pending.

### Phase 12A.5 — bounded primary acceptance process budget

Release 47545909223 failed only win-x86 / primary: the actual process reached `scheduler before due time` after all personnel, daily/monthly attendance, Dashboard search/status/site filters and bounded leave/permission checkpoints passed, then the 720-second process watchdog terminated it. The x64 primary scenario completed all scheduler checkpoints and returned the native PASS marker; all other native legs, all nine deterministic shards, independent verifier and pre-package E2E passed. Increase the primary process limit to 960 seconds (WaitForExit returns immediately on completion), retaining the 30-minute job ceiling, per-condition waits, process-tree kill, diagnostics, exit code and every runtime checkpoint. Update both structural and negative-mutation watchdog anchors. No production code, schema, test scenario, packaging or other timeout changes. Corrected Windows CI remains pending.

## Phase 12A.6 — populated Dashboard logout privacy acceptance

Base `18b6c5415ce2a15b4cf626ff9e45d1c42d8b352b`: PR #254 merged after exact-head Core 47549622512 and Release 47549622513 success; all eight native legs, nine deterministic shards and independent verifier, sole accepted/audited Portable x86 artifact 15946596349. Reuse the existing 102-person return fixture and its populated Dashboard snapshot immediately before durable logout. Verify pre-logout data and enabled read commands; after logout require cleared roster, aggregates, metadata, filters and pagination, denied read/navigation commands, and the existing independent durable revocation check. Require a new real Windows runtime marker in the return gate and seven direct/negative-mutation anchors. No new database queries, fixture rows, production code, schema, timeout, packaging policy or route-matrix changes. Native Windows execution pending; no claim of full route parity or manual DPI certification.

## Phase 12B.1 — real empty automatic attendance register acceptance

Base `d7799e6c5e6f0918a7ebd9a97199954e2f66476c`: PR #255 merged after exact-head Core 47555069910 and Release 47555069925 success, eight native legs and nine deterministic shards, sole accepted/audited Portable x86 artifact 15948028254. Both actual return legs emitted NATIVE DASHBOARD LOGOUT PRIVACY ACCEPTANCE PASS. Begin route screen_002 acceptance in the existing empty encrypted founder primary fixture. Open the register using the real bound Dashboard auto-prepared counter, require visible RTL grid and exact headers, canonical empty count, denied review and page navigation, empty-page selection remains empty, invalid 101-character search rejects without stale rows, close scrubs state and disables commands. Independently verify no attendance or audit mutation. Require new runtime marker in Release and nine direct/negative-mutation anchors. No extra fixture data, production code, schema, timeout, package policy or route-matrix changes. Empty case only; populated automatic attendance, reviewed edits, full visual/DPI parity and physical clean-machine acceptance remain outstanding. Windows CI pending.

## CI performance P6 — independent native recovery and storage matrix

Base `d865f6001a819613430876d37515422652ff7596`: PR #256 merged after exact-head Core 47558660720 and Release 47558660778 success, eight native legs and nine deterministic shards, sole accepted/audited Portable x86 artifact 15951215723. Logs show x86 bulk grew from 17:06 to 31:32 while x64 bulk stayed approximately 9:50; the new primary auto-register evidence consumed about 13 seconds. Split the existing cumulative bulk job into its original attendance/report fixture, individual crash, group crash, mixed lease + audited, mixed reverse, and storage legs. The 9 scenarios x 2 architectures remain one required native-acceptance matrix with fail-fast false. Existing per-process limits, exact markers, process-tree termination, independent fixture checks, VHD scripts and cleanup preserved. Both mixed legs independently build their opposite architecture. All 18 legs must pass before package; all nine Release shards and verifier remain unchanged. Each matrix job has a 30-minute ceiling; no timeout increases. No production code, fixture, schema, release mode or route-matrix changes. Parallel wall-clock improvement depends on available runner concurrency and must be measured in CI; increased runner startup/compilation and billable minutes are possible. Static guard now requires the exact full matrix and scenario-local evidence, with negative mutations for removed legs, exclusion and failure bypass. Windows execution pending.

### CI P6 — synchronize exact matrix inventory contracts

Core 47563660173 and Release 47563660182 failed in the shared Phase 00–01 inventory preflight because the historical assertion still required the exact old four-scenario matrix. The build-mode contract also retained that old literal. Update both independent assertions to require the exact nine-scenario matrix on both architectures, with all existing package-dependency, mode, and inventory assertions retained. Review the other preflight contracts for stale matrix/branch assumptions; do not change the workflow or reduce any runtime gate. The 18-leg matrix, fail-closed packaging, process limits, and development-only Portable x86 policy remain unchanged. Corrected Windows CI remains pending.

### CI P6 — reconcile the independent native job timeout guard

Core 47564420949 and Release 47564420927 passed the corrected inventory and build-mode contracts, UI shell, CI exit guards, optimization, fast gates, sharding, package and WebView gates, recovery readiness and nine-shard coverage. Both preflights failed the native auth Phase 1 guard with "Bulk job needs bounded aggregate budget": its earlier exact 55/30-minute conditional still described the unsplit bulk job. Require exactly one job-level 30-minute timeout scoped to native-acceptance, plus negative mutations for raising or removing that ceiling. Keep every per-process watchdog and scenario gate unchanged; no workflow, production, fixture or packaging changes. Source-level comparisons checked against the actual matrix; full Windows CI pending.

## Phase 12B.2 — real populated unified person lookup acceptance (screen_064)

Base `c1693cf2dec7b647f0bd4c7e88a2c52144f06e5b`: PR #257 merged after exact-head Core 47564986404 and Release 47564986427 success, all 18 native legs and nine deterministic shards, sole accepted Portable x86 artifact 15951933847. Real job log comparison: old cumulative x86 Bulk 31:32 versus isolated Bulk 6:59 (77.9% reduction in that job, NOT whole workflow); x86 primary 8:16, individual crash 6:01, group crash 4:53, mixed audited 5:10, mixed reverse 3:28. Resume route acceptance with existing real revised personnel in primary: open unified lookup via actual bound button, empty input denies search, exact stable service number matches durable identity, name, site and organizational status, actual RTL read-only grid, editing term immediately revokes old results, canonical no-match, close scrubs data and disables stale commands. Independent durable attendance and audit comparison, no new fixtures or grouped readbacks. Mandatory primary runtime marker plus eleven direct/negative mutation anchors. No production changes, schema, matrix, watchdog or package policy changes; populated auto-register and broader lookup inactive statuses, limits, visual parity remain outstanding. Windows CI pending.

## Phase 12B.3 — real separated-person unified lookup (screen_064)

Base `3d8209b4bb1208072cfc1fc28788f5e79aa1a8cf`: PR #258 merged after exact-head Core 47568079172 and Release 47568079120 success, 18 native legs, nine deterministic shards, sole accepted Portable x86 artifact 15953932041. Explicit unified lookup runtime marker verified in x86 and x64 primary logs. Extend existing historical-return fixture before the real return operation: actual dashboard active force empty, bound unified lookup by Arabic name returns exact separated original identity, service number, inactive organizational status and canonical no-current-assignment site label, actual RTL read-only grid, close scrubs rows and search, independent durable separation/attendance/audit readback. Eight direct and negative guard anchors plus mandatory return runtime marker. Reuse existing fixture, no additional process or grouped readback, no production, matrix, timeout, schema or package policy change. Other inactive statuses, lookup result limit and populated auto-register acceptance remain pending. Windows CI pending.

## Phase 12B.4 — real bounded unified lookup (screen_064)

Base `b862ba0de5ef5fdf08e29e76b56eff557dd8d183`: PR #259 merged after exact-head Core 47571736761 and Release 47571736793 success, all 18 native legs and nine deterministic shards, sole development Portable x86 artifact 15954759908. Actual separated-person acceptance marker verified in x86 and x64 return job logs. Reuse the existing 102-person paging fixture to verify 101 matching encrypted identities produce exactly 50 unique active lookup results in the bound RTL read-only grid, invalidate old results on term edit, recover an actual omitted identity by its exact service number, close and scrub private results without altering roster paging or durable personnel/attendance/movement/audit counts. Eight probe anchors and mandatory return runtime marker with matching negative guards. No additional fixture, process, production, schema, matrix, timeout or package policy change. Populated auto-register remains pending: existing scheduler fixture uses simulated future dates, so it cannot establish today's populated register without separate current-day fixture design. Windows CI pending.

## Phase 12B.5 — real externally transferred person lookup (screen_064)

Base `02d4e20d2a8b4ac8ef07faf26ec032bb2d28bca5`: PR #260 merged after exact-head Core 47576190268 and Release 47576190264 success, all 18 native legs and nine deterministic shards, development Portable x86 artifact 15957581645. The previous grouped-readback mismatch was corrected without reducing SQL evidence; bounded lookup marker verified in both return logs. Reuse the canonical external-transfer fixture: independently prove inactive status and closed assignment, open actual dashboard unified lookup, exact original identity, external status and no current site, bound RTL read-only grid, close privacy, unchanged temporal dashboard snapshot and durable movement/attendance/revision/audit counts. Preserve same-day historical roster semantics; no extra fixture or grouped readbacks. Mandatory movements scenario marker and positive/negative structural checks. No production, schema, matrix, timeout or package-policy changes. Populated automatic register and archived-status coverage remain pending. Windows CI pending.

## Phase 12B.6 — archived unified lookup and real logout privacy (screen_064)

Base `cef21a108d8e20f7a146064ec8079dff2e568fcc`: PR #261 merged after exact-head Core 47579168443 and Release 47579168428 success, all 18 native legs and nine deterministic shards, development Portable x86 artifact 15957674647; actual external lookup marker verified on both movements logs. After all original 102-person paging and group checks, add one explicitly synthetic inactive archived identity without assignment to the same disposable SQLCipher fixture. Verify the live dashboard still has 102 active rows overall, exact archived identity/status/site in the bound RTL lookup grid, unchanged durable records, and scrub populated lookup on genuine logout. This is read acceptance, not an archive write workflow. Preserve six return grouped readbacks, 22 primary and 24 bulk groups, all prior SQL guards and package policy. Mandatory return marker with direct and negative evidence guards. Populated automatic register and wider visual acceptance remain pending. Windows CI pending.

## Phase 12B.7 — populated automatic-prepared register (screen_002)

Base `b06a5150267d0dc0dbe3d1958d22978ade2ca5ec`: PR #262 merged after exact-head Core 47586220787 and Release 47586220800 success, 18 native legs and nine deterministic shards, development Portable x86 artifact 15961282003. Both return logs verified actual archived lookup and logout privacy. Previous fixture insert was corrected to bind all ten columns, including normalized service number. Reuse only the isolated bulk fixture after all original report/Excel assertions, with two manual revised records and one unprepared identity. Configure a fixture-only fallback and invoke the original scheduler's single-date algorithm for today using the existing fixture clock. Independently verify its persisted automatic row, actual dashboard counter, RTL register row, exact saved date/source/status/UTC evidence, selection and close guard, search excluding manual records, clear and close privacy, unchanged manual history, ledger and audit on reads. No fabricated attendance rows or production changes. Require the bulk-specific runtime marker and positive/negative guards. No additional grouped readbacks, matrix, timeout or package-policy changes. Populated automatic review/commit and visual parity remain pending. Windows CI pending.

## Phase 12B.8 — automatic register reviewed correction (screen_002)

Base `bd69b4405759312c6159c73a445a91422cf19be0`: PR #263 merged after exact-head Core 47861804639 and Release 47861804787 success, all 18 native legs and nine deterministic shards, Portable x86 artifact 16080213188. Both bulk logs contain actual populated register marker. Extend same isolated scheduler fixture only after prior read/close acceptance. Open real review for the one selected automatically prepared person, prove preview/cancel writes no attendance history or audit, reopen and require fresh preview, confirm once through the canonical audited mutation pipeline. Independently verify only the selected row is revised, source becomes manual while original AUTO08H idempotency provenance remains, previous status and actor audit are durable, existing two manual rows and single scheduler ledger remain. Register remains historically auto-prepared by canonical provenance, refresh clears selection and shows revised status; dashboard refresh reconciles all three absent rows. No schema, production, timeout, matrix or package policy change; preserve previous grouped checks. Mandatory bulk runtime marker and positive/negative structural guards. Visual parity and additional bounded range/recovery review coverage remain pending. Full Windows CI pending.

## Phase 12B.9 — bounded leave through automatic register (screen_002)

Base `00436a7e2c01649d45990973cbe2d1f90c872395`: PR #264 merged after exact-head Core 47871006768 and Release 47871006987 success, all 18 native legs and nine deterministic shards, Portable x86 artifact 16083529948. Both bulk logs contain actual automatic revision acceptance marker. Extend the existing isolated bulk fixture only after previous revision acceptance. Actual bound date pickers reject missing/reversed dates; editing an approved end date invalidates confirmation; fresh preview binds original person and inclusive dates. No preview writes; single canonical commit creates one active leave range and exactly one same-day correction/audit, retains AUTO08H provenance and both other manual records. Register and dashboard reconcile corrected status and counters. Preserve previous grouped checks, production code, database schema, matrix, timeout and packaging. Mandatory bulk runtime marker plus direct and negative guards. Permission replacement, recovery review and wider visual acceptance remain pending. Full Windows CI pending.

## Phase 12B.10 — bounded permission replacement through automatic register (screen_002)

Base `6d2f2d2cb956c28d2d790b180c68d8bcfe8d16a5`: PR #265 merged after exact-head Core 47890271620 and Release 47890271580 success, all 18 native legs and nine deterministic shards, development Portable x86 and independent development SHA-256 audit. Extend the isolated bulk fixture after the bounded leave checkpoint: reopen the realized native dashboard card; prove no prior dates are inherited; preview the original identity and exact inclusive permission dates without ending the active leave; confirm once through the canonical mutation path. Independently require preserved ended leave, one new active permission, one same-day revision and audit, original AUTO08H provenance, two untouched manual rows, and reconciled register/dashboard counts. Retain all prior positive and negative evidence guards and require the new bulk runtime marker on both architectures. No production behavior, schema, matrix, timeout or package-policy changes. Windows CI pending; recovery and visual acceptance remain pending.

## Phase 12B.11 — automatic register lost receipt recovery (screen_002)

Base `023e82e4a89b728e1777a9f795453400e04e7cf7`: PR #266 merged after exact-head Core 47896815798 and Release 47896815802 success, 18 native legs, nine deterministic shards, Portable x86 artifact 16094729442 and independent development SHA-256 audit. Extend the isolated bulk fixture with an actual native register and review view using a probe-only delegating adapter. Drop the first response only after the real SQLCipher commit returns; prove ambiguous UI state locks the approved intent, no automatic retry or preview, and explicit confirmation reuses the exact token and operation ID with the original durable audit receipt. Verify one correction, one receipt, one audit, ended ranges preserved, untouched manual records, original AUTO08H provenance and reconciled dashboard. Keep the production host, schema, matrix, timeout and packaging policy unchanged. Mandatory runtime marker on both bulk legs and positive/negative evidence guards. Windows CI pending; wider visual and clean-machine acceptance remain pending.

## Phase 12B.12 — populated automatic register logout privacy (screen_002)

Base `d7e7a5dd4a0ed195f3c2e2736c3d3da3585ff0de`: PR #267 merged after exact-head Core 47903865449 and Release 47903865971 success, 18 native legs, nine deterministic shards, development Portable x86 artifact 16100795247 and independent development SHA-256 audit. Reuse the actual shell/dashboard and original register after recovery; open a genuine bounded leave preview without confirmation, logout using the canonical shell and independently verify durable nonce revocation. Require all dashboard/register rows and selection, status choices, dates and preview identities to be cleared, stale commands disabled and direct stale calls unable to restore data or perform a write. Preserve the three attendance rows, six revisions, two ended ranges, automatic provenance, mutation receipts, scheduler ledger and all audits except the single canonical logout. Preserve common logout evidence for other partitions without adding a second logout. No production, schema, matrix, timeout or packaging changes. Mandatory bulk runtime marker and direct/negative guards. Windows CI pending; wider real-machine visual and full release acceptance remain outstanding.

## Phase 12C.1 — roster archive same-day guard (screen_012)

Base `8f63c26860f322b7a3d57f51750744f4665229d0`: PR #268 merged after exact-head Core 47913654127 and Release 47913654257 success, all 18 native legs, nine deterministic shards, Portable x86 artifact 16106120072 and independent development SHA-256 audit. Shift runtime acceptance to the next explicitly outstanding route instead of repeating automatic register checks. All 69 route source candidates exist; final matrix is still 0/69 fully accepted, legacy production distribution is retained. In the primary fixture after bounded attendance, open actual RTL archive review and bind reason and acknowledgements; use the current-page option and independently prove same-day assignment, real canonical blocker, no confirmation even after both acknowledgements, privacy on close and unchanged attendance, movement, audit and receipt counts. No successful archive is attempted because the current fixture's same-day assignment is ineligible. Require new primary checkpoint on both architectures with positive/negative evidence guards. No production, schema, matrix, timeout or packaging changes. Next: successful eligible archive and account suspension, followed by outstanding routes and role/visual acceptance; Windows CI pending.

### Phase 12C.1 correction — public roster option evidence

Core 47922511048 succeeded; Release 47922511089 passed preflight, all nine deterministic shards, their verifier and pre-package E2E, but all 18 native probe legs failed at compile time with CS1061 in Program.cs:1045. NativeBulkTransferOption.Row is internal to NativePresentation, not accessible from the separate probe assembly. Compare the existing public PersonId, Number and Revision properties instead, strengthening the exact identity check without changing production visibility or dropping any runtime assertion. Add direct and negative structural guards for the three public comparisons. No production code, schema, matrix, timeout, or packaging changes. No runtime archive acceptance was reached in the failed run. Fresh exact-head Windows Core and Release required before merge.

## Phase 12C.2 — eligible archive and linked account suspension (screen_012)

Base `023afeaabf948a7561b5bbfef2553223cc7ec55f`: PR #269 merged after exact-head Core 47925500877 and Release 47925500776 success, all 18 native legs, nine deterministic shards, development Portable x86 artifact 16107119324 and independent development SHA-256 audit. After existing movements reports, seed one synthetic prior-date identity, assignment and linked supervisor account/session in the disposable encrypted fixture only; do not rewrite prior test identities. Use actual native roster search, archive preview, bound reason and both explicit acknowledgements, real canonical commit and exact verified receipt. Independently verify prospective assignment closure, preserved identity history, archived row revision, linked account suspension and durable session revocation without revoking the founder, exact two audits and one receipt, no new movement, preserved other attendance/revisions. Verify active and archived roster refresh. The new identity has no attendance; target-specific historical attendance and real supervisor sign-in/rejection are not claimed by this slice. Mandatory movements runtime marker on both architectures with direct/negative evidence guards. No production, schema, matrix, timeout or packaging changes; Windows CI pending.

## Phase 12C.3 — archived individual's attendance preservation and authentication denial (screen_012)

Base `7445d820eacf11bf1964607e2294fc2f92c45d35`: PR #270 merged after exact-head Core 47930316708 and Release 47930316763 success, 18 native legs, nine deterministic shards, development Portable x86 artifact 16111266479 and independent SHA-256 audit. Extend the disposable movements fixture with one synthetic prior-day target attendance row using existing absent status metadata and original assignment. Actual canonical preview must count one attendance day; commit preserves all 14 saved fields and earlier records. Resolve fixture linked nonce before archive, reject it afterwards; attempt canonical authentication with correct generated password and require explicit disabled-account rejection, not global single-session error. No extra session, audit or receipt; founder remains authenticated. Pre-archive linked session is fixture-seeded, not genuine sign-in because original global single-session policy remains. Mandatory movements marker and positive/negative guards. No production, schema, matrix, timeout or packaging changes. Windows CI pending.

## Phase 12C.4 — mixed and eligible atomic archive batch (screen_012)

Base `573a5442395288365bc8feb71fbf84b57ca6756c`: PR #271 merged after exact-head Core 47936234392 and Release 47936234409 success, 18 native legs, nine deterministic shards, development Portable x86 artifact 16114127883 and independent SHA-256 audit. After all previous movements and single archive checks, seed three distinct synthetic identities in the same isolated database, two prior-day assignments and one same-day assignment. Real native review of all three must reject the whole batch, even after dual acknowledgement and direct confirmation attempt. Verify all three active and unchanged, then deselect blocked member, require fresh preview and both acknowledgements, execute actual canonical archive and verify exact ordered receipt. Preserve excluded individual, close only the two approved assignments, retain identities/history, reconcile active/archived roster and exact two audits/one receipt. Mandatory movements runtime marker on both architectures, direct/negative guards. No production, schema, timeout, physical matrix or packaging changes. Role/visual parity remains pending; Windows CI pending.

## Phase 12C.5 — native roster archive role and revoked approval boundary (screen_012)

Base `0af01b76e11e0744330941b6a66bae34be605d54`: PR #272 merged after exact-head Core 47944554765 and Release 47944554803 success, 18 native legs and nine deterministic shards. In the existing isolated movements fixture, seed a new eligible target and a distinct linked supervisor account. The real founder obtains an eligible preview and dual acknowledgement, then logs out without committing. Verify durable revocation, scrubbed review, rejected old-session commit, actual canonical supervisor sign-in, denial of administrative navigation, stale UI calls, direct adapter preview/commit and forged privileged role. Preserve target assignment, identity history, attendance, movements, receipts and archive/suspension audits. Require the new evidence marker on both architectures. No production code, schema, matrix, timeout or packaging changes. Windows CI pending; other role and physical visual acceptance remain outstanding.

## Phase 12C.6 — ordinary administration archive acceptance (screen_012)

Base `b8557a83e566d85ee3c01e1a819161d117674b66`: PR #273 merged after exact-head Core 47956707710 and Release 47956707880 success, 18 native legs and nine deterministic shards, development Portable x86 artifact 16123606236. Following real supervisor logout, seed a distinct active linked ordinary administrator in the isolated movements database. Canonical sign-in must permit administration while rejecting the former founder's approval; require fresh selection, session-bound preview and both acknowledgements before exact target archive. Verify one receipt and one archive audit, no account suspension, unchanged attendance/movement history, active operator session and archived roster reconciliation, then logout. Preserve grouped SQL assertion counts (primary 79, bulk 83); exact expected logout count 3 in movements only. Mandatory runtime marker and positive/negative guards; no production, schema, matrix, timeout or packaging changes. Windows CI and physical visual acceptance pending.

### Phase 12C.6 timeout correction

Run 47961775371: x64 movements and all nine deterministic shards passed; x86 movements reached the 1200s process ceiling after mixed archive and before role/session completion. Separate mixed batch and role/session acceptance into a fresh mandatory `archive-roles` matrix scenario on both architectures. Reuse real UI-created people and attendance revisions, retain the historical attendance/linked-account archive checks in movements, and require all mixed, supervisor and ordinary-administrator markers plus three actual logouts in archive-roles. The archive-only fixture has no prior movement chain; movement history remains exercised by the original movements scenario. Keep the 1200s movements bound and 30-minute job bound; isolated archive roles process is bounded at 900s. No package bypass; all 20 matrix legs must pass before packaging. No production code or schema changes. Windows CI pending.

## Phase 12C.7 — archive review arranged WPF layout (screen_012)

Base `363a1516fb8bee9a033361d88d148b223f3b1daf`: PR #274 merged after exact-head Core 47970498680 and Release 47970498636 success, all 20 native legs, nine deterministic shards, development Portable x86 artifact 16129002037 and independent package SHA-256 audit. In the isolated ordinary-administrator archive review, inspect actual loaded RTL controls and their arranged bounds at 1200x760 and 1024x720 window sizes. Require exact Arabic grid headers, read-only candidate review, enabled reason and close/preview, unchecked acknowledgements and disabled confirmation across resize. Restore original size and use actual bound checkboxes to authorize existing canonical commit; require confirmation button enabled only after both. Mandatory archive-roles marker on both architectures and positive/negative guards. No production, schema, matrix, timeout or packaging changes. This measures a test window, not physical display/DPI, full shell or clean-machine UAT; Windows CI pending.

## Phase 12D.1 — single internal/external transfer entry and confirmation (screens 013–017)

Base `7c3c5b37803f384e7e2735a8cda3071ceaaa8b11`: PR #275 merged after exact-head Core 47975015003 and Release 47975015068 success, all 20 native legs, nine deterministic shards, development Portable x86 artifact 16131886991 and independent SHA-256 audit. Archive review RTL layout accepted in arranged WPF test windows; physical visual acceptance remains open. Move to the next route family. Reuse existing populated single internal/external transfer and canonical readback in the movements fixture; assert actual buttons disabled in all-sites scope, direct denied entry, exact selected identity and RTL, same-source/unknown internal targets and blank/short external destinations denied, correct mode-specific controls, confirmation enabled only after canonical preview, and scrubbed review/obsolete-row denial after commit and close. Two required scenario markers; no extra canonical previews, SQL assertions, production/schema/matrix/timeout/packaging changes. Full Windows CI pending; bulk transfers and physical visual acceptance not claimed.

## Phase 12D.2 — actual atomic internal bulk transfer (screens 013–015)

Base `f6bd7347593d44d5b299d115613e4678174754d8`: PR #276 merged after exact-head Core 47984711688 and Release 47984711621 success, all 20 native legs, nine deterministic shards, development Portable x86 artifact 16134967989 and independent package SHA-256 audit. Reuse the three UI-created people and two genuine historical attendance revisions in the isolated archive-roles partition before archive role checks. Create a genuine destination through the canonical site catalogue; reject all-sites entry, row highlight without explicit selection and same-source destination. Require exact two-person preview, actual bound consent and invalidation on changed selection, fresh preview and explicit consent. Commit one canonical batch, verify two movements, two audits, one receipt, exact selected destination assignments, unchanged source attendance/revisions and excluded third assignment. Close clears review; source/destination/all-site roster reconciled. Mandatory archive-roles marker on both architectures; preserve all 79/83 grouped SQL checks, existing 20 matrix legs, 900/1200-second process limits and packaging policy. No production changes. Windows CI pending. External batch, movement archive and physical visual acceptance remain open.

## Phase 12D.3 — actual atomic external bulk transfer (screens 013, 016–017)

Base `e7bb6b7a4ba83c04c78c821bebeb3689caaf548d`: PR #277 merged after exact-head Core 47991077789 and Release 47991077722 success, 20 native legs, nine deterministic shards, development Portable x86 artifact 16138063481 and independent SHA-256 audit. Previous x86 archive-roles job already took 10m47s; avoid accumulating new work in it. Add mandatory independent external-batch scenario on both architectures (22 legs total), reusing real UI-created persons and attendance/revisions in a fresh encrypted fixture. Seed three linked supervisor accounts and two synthetic active sessions for selected persons only (not actual concurrent login); verify linked session resolution before exit. Require real RTL current-page selection, all-sites denial, short destination rejection, canonical preview and actual dual consent. Destination edit revokes both approvals; fresh exact preview and dual acknowledgement authorize one atomic batch. Verify two external movements, four audits (two movement/two suspension), one receipt, two inactive people, closed assignments, suspended accounts, revoked sessions, preserved excluded person/account and attendance history, active founder and durable logout. Require both markers and negative guard regressions; update all three exact matrix contracts; maintain existing 30-minute job and previous scenario bounds, new isolated process bound 720s. No production/schema/package changes. Windows CI pending; movement archive and physical route acceptance remain open.

## Phase 12D.4 — movement archive actual readback and logout privacy (screen_018)

Base `fbb253d9c86f3e00acc69747f99005c34ac1678c`: PR #278 merged after exact-head Core 48108881436 and Release 48108881424 success, all 22 native legs, nine deterministic shards, Portable x86 artifact 16191722274 and independent package SHA-256 audit. The partition-scoped logout ordering correction passed. Reuse already committed internal and external two-person batches in their independent fixtures; open real read-only RTL archive, verify six Arabic headers and exact SQLCipher movement snapshots, actual bound details and actor, close detail, correct type filter and obsolete-row denial. External partition also checks empty opposite and return filters, exact number search and excluded person, then logs out with populated detail, verifies scrubbed state and stale direct-call denial. Internal partition closes before existing archive roles. Independent counts prove no new business mutations or audits during reads. Require both new runtime markers in their respective mandatory scenarios and negative guards; retain all 22 matrix legs, prior deadlines, 79/83 grouped SQL assertions and package gates. No production or schema changes. Windows CI pending; populated return archive, pagination beyond 50 and physical route acceptance not claimed.

## Phase 12D.5 — genuine return movement archive and pagination (screen_018)

Base `4e5e817c663f3cc84d09c510b423a99d3982747a`: PR #279 merged after exact-head Core 48116935181 and Release 48116935147 success, all 22 native legs, nine deterministic shards, Portable x86 artifact 16196026582 and independent SHA-256 audit. Reuse the real canonical return and prior separation in the return fixture; require actual RTL archive excludes separation and displays exact return detail/actor. After existing multi-page group-report assertions, append 50 synthetic external movement records for distinct disposable paging identities to test read-only archive pagination (not canonical exits; no personnel/assignment state changed). Require 51 visible records, exact ordered IDs against independent SQL readback, first 50/last one, stale-row rejection, previous-page restore, type and exact number search reset, and no durable writes during reads. Downstream lookup retains original two genuine movements plus the 50 explicit synthetic rows. Mandatory new return marker on x86/x64, positive and negative guards. Keep 22 matrix legs, original timeouts and package gates; no production/schema changes. Windows CI pending; physical visual UAT remains open.

## Phase 12E.1 — separation review and historical archive after return

Base `01fd8a6f0f13626ef05aa2abff0d5f6d3bf60365`: PR #280 merged after exact-head Core 48304194980 and Release 48304194973 success, all 22 native legs, nine deterministic shards, development Portable x86 artifact 16289096001 and independent SHA-256 audit. Extend the existing genuine separation WPF flow without extra preview or commit: exact RTL identity and reason field, invalid reason rejection, immediate early confirmation denial, existing mandatory five-second wait and bound confirmation, scrubbed review and inactive/stale identity rejection. In the independent return scenario, verify genuine historical separation remains visible with exact historical reason/date/actor after canonical return; exercise immutable RTL archive, detail, exact number search and stale-row denial, and unchanged durable records on close. Require both new runtime markers on x86/x64 with positive/negative guards. Preserve all existing tests, 22 matrix legs, process ceilings, production/schema and package policy. Windows CI pending; physical visual UAT remains open.

### Phase 12E.1 — bounded CI timing correction

Runs 48312857332 (Release) and 48312857038 (Core) on `bff6d2eb1b0fc82eb572879a6d0c353274c3c5b9` failed independently: x86 return passed historical separation and movement archive pagination, reached the final archived lookup around 584s, and was killed at the 600s process ceiling; Core recovery authenticated the real founder and reached settings, but the single test-only SetOutputDirectory setup request timed out under runner load. Release's independent real WebView2 gate passed, all nine deterministic shards and the other 21 native legs passed. Raise only the isolated return process ceiling to 780s within the existing 30-minute job, retain every required marker, and give only the disposable recovery output setup request an explicit 45s timeout, with no retry or changes to the shipped bridge's 15s default. Update strict guard/negative mutations; keep recovery's 180s native and 240s process deadlines and all packaging gates. Both workflows must pass again on the corrected head; no physical UAT claimed.

## Phase 12E.2 — return review and separation/return role boundaries

Base `634a958e259279505774f6204bc69127b022d16f`: PR #281 merged after exact-head Core 48319986641 and Release 48319986556 success, all 22 native legs, nine deterministic shards, Portable x86 artifact 16297161326 and independent SHA-256 audit. Both bounded timing corrections passed. Extend existing actual return review with exact RTL identity, explicit valid destination, invalid destination rejection, reversible explicit acknowledgement and bound confirmation, scrubbed state and denial for stale/active rows. In existing real supervisor session, verify separation, return and separation archive commands remain disabled and denied actions leave reviews closed. Add deterministic general/ordinary manager tests for reason/destination changes and loss of role without commit. Require both new scenario markers on x86/x64. No additional canonical database requests in WPF fixtures, no production/schema/matrix/timeout/package changes. Windows CI pending; physical UAT and complete route parity remain open.

## Phase 12F.1 — native historical report and Excel control acceptance (screens 025–026)

Base `3f5ce031c786c5bef81ad6181955da78c57024b8`: PR #282 merged after Core 48332924035 and Release 48332923939 succeeded on source head `3e2bfc2377174805d03c5fab8891f934a3f1cc66`; development Portable x86 artifact 16305070652. Reuse existing individual and group report fixtures in bulk and movements. Inspect actual loaded RTL controls, read-only grids, exact Arabic column headers, canonical row identity and bound export/confirmation buttons after preview. Retain independent workbook and audit checks; require both new runtime markers on both architectures in both scenarios, with static negative mutations. No new canonical requests, production/schema/matrix/timeout/package changes. Windows CI and physical visual UAT pending; no final route parity claimed.

## Phase 12F.2 — reconcile parallel report work and exercise direct entry

Base `ba18c1dc4ee819d551b49420f7c460578798db39`: PR #284 merged after exact-head Core 48353094500 and Release 48353094480 success; 22 native legs, nine deterministic shards, development Portable x86 artifact 16313000338 and independent SHA-256 audit. Parallel PR #283 passed Core 48352897153 and Release 48352897051 on `c15caf4c9ccf6493fdd0ed5a736b2ae7bfdd5016` before reconciliation. Preserve both sets of changes and require fresh tests on combined head. Bulk uses actual Reports landing group button and verifies unapproved picker, no report or new file, then executes original canonical group report/Excel checks. Movements retains original Administration entry. Require new bulk marker on x86/x64 alongside both historical report control markers. One authorized directory refresh on bulk entry; no schema, production logic, deadlines, matrix or package policy change. Combined CI and physical acceptance pending.

## Phase 12G.1 — native attendance status catalogue review (screens 027–031)

Base `7533ea3c043ace1f8c41fc1698a9996fb51344b6`: PR #283 merged after exact-head Core 48368887572 and Release 48368887543 success on 387d1b76b11951f71e0857a52c3505193a20ecb8; 22 native legs, nine deterministic shards, development Portable x86 artifact 16322357246 and independent SHA-256 audit. Reuse primary fixture before personnel writes. Open actual RTL status catalogue, verify exact Arabic immutable grid and active definition count, bind invalid/valid creation fields, verify preview and changed-field approval revocation, exact selected edit identity, separate deactivation acknowledgement and its withdrawal, then cancel and close without writes. Compare independent definition/history/audit counts. Add deterministic manager role-change and acknowledgement tests. Mandatory primary runtime marker on x86/x64, positive/negative guards. No schema, timeouts, matrix or package policy changes. Actual status commits, default protection and site catalogue acceptance remain next; Windows CI and physical UAT pending.

## Phase 12G.2 — native attendance status commits and default protection

Base `0319835471412707ba430c1352c340848162383a`: PR #285 merged after exact-head Core 48378709267 and Release 48378709118 success on ccf7ebb8599d897b5c099e3a36279f1a6f442a22; all 22 native legs, nine deterministic shards, development Portable x86 artifact 16326748540 and independent SHA-256 audit. Extend isolated primary scenario after the attendance/archive checks. Use actual bound WPF create, edit of the old seeded absence (never circumvent same-day history constraints), logical disable of the created status, and configured default rejection. Verify immutable status identity, revision, historical intervals, exact three audit events, stale row rejection, unchanged complete attendance and revision snapshots; restore the fixture default settings row before scheduler tests. Require new marker in both primary architectures and static positive/negative guards. No production/schema/workflow matrix/timeouts/package policy changes. Windows CI and physical UAT pending; site catalogue remains next.

### Phase 12G.2 — preflight SQL discriminator correction

Runs 48596310782 (Core) and 48596310816 (Release) on `2d7a124b7535a6065ed4583dcdd2d3086d6f2cd7` failed the shared static preflight: `primary: grouped SQL assertion count changed`. All 22 native legs (including both primary status-commit markers), nine deterministic shards and real Windows E2E passed; packaging correctly remained blocked. The old regex misclassified six parameterized CountForStatusAsync calls as grouped tuples (85 rather than the unchanged 79). Discriminate method arguments from tuple syntax; preserve 22/79 primary and 24/83 bulk grouped baselines, separately require 13 unique parameterized status checks with the expected identity/value distribution and immutable attendance snapshot comparisons, and add removal-negative checks. No production, runtime probe, workflow, timeout, schema or package change. Fresh exact-head CI required.


## Phase 12G.3 — native site catalogue review (screens 032–035)

Base `dd3c119ac8608057af8084bffe87951a857726f7`: PR #286 merged after exact-head Core 48610706755 and Release 48610706894 success on f103042cfadc28546e863be481ecc11c388638d8; development Portable x86 artifact 16439695129. Extend the existing cross-site fixture: actual RTL read-only site grid, exact rows, protected unspecified identity, invalid and reserved names, review invalidation, cancellation and independent durable counts, then retain existing canonical site creation/readback and verify closed catalogue rejects stale identity. Mandatory movements marker on both architectures with static removal guards. No production business logic, schema, matrix, timeout or package changes. Fresh Windows CI and physical UAT pending; rename and retirement commit acceptance remain separate, followed by roster screen 036.


## Phase 12G.4 — native site rename and retirement reviewed impact (screens 034–035)

PR #287 merged at 7ea8a878aa4a9491829522c60c05a108efcaad2b after exact-head Core 48617791847 / Release 48617791998 passed with development Portable x86 artifact 16444168575. Prior main Release 48617229028 reached the 960-second x86 primary deadline during scheduler progression; failed jobs rerun successfully with no test or timeout change. Phase 12G.4 passed Core 48626367373 / Release 48626367448 on its previous stacked base; retargeted to main, fresh exact-head CI and green post-merge base Core 48633066638 / Release 48633066517 required before merge. Reuse the canonical cross-site creation and fourth-person assignment to review an empty site's rename and retirement and the same-day populated blocker. Actual RTL controls, stable identity, changed-name revocation, exact canonical destination/count, explicit consent and withdrawal, blocked same-day confirmation, cancellation and independent durable counts. No extra canonical writes, no production/schema/matrix/timeout/package change. Fresh CI and physical UAT pending; actual rename and retirement commits require a distinct prior-day fixture.


### Phase 12G.4 — repeated x86 primary watchdog exhaustion

Exact-head Core 48633303950 passed; Release 48633303814 failed only in the x86 primary probe (job 149462762917), while both movements legs, all other native legs and nine deterministic shards passed. Both this run and prior main 48617229028 reached scheduler permission day 1 after the real status commit marker and durable logout, then exhausted the cumulative 960-second process budget. Previous successful x86 primary job 149438072057 completed permission day 1, day 2, expiry and fallback; the slow runner trace shows approximately twice the elapsed intervals of that successful runner. No functional assertion failure or proof of a scheduler deadlock. Scope the process watchdog to 1200 seconds for x86 primary only; x64 primary remains 960 seconds, the job ceiling remains 30 minutes, independent 60-second condition waits and all other scenario budgets remain unchanged. Record actual elapsed process time and budget on successful exit; timeout still kills the process, prints both streams and fails Release. Keep all mandatory checkpoints, tests, encrypted database settings, exit-code checks and packaging dependencies. Static positive and removal-negative guards updated together. Fresh exact-head Core/Release required; no merge until both pass. This is bounded CI runtime accommodation, not a change to production scheduler or proof of improved application performance.


## Phase 12G.5 — actual native site rename and populated retirement commits

Base de8b8e35a272381084bb82c58445a12b840ba195: PR #288 merged after exact-head Core 48644992785 and Release 48644992607 passed, development Portable x86 artifact 16455994970; primary x86 completed in 558.6 seconds. Post-merge main CI pending. Append an independent prior-day site/person/attendance fixture to the movements partition after its earlier archive checks; do not rewrite earlier fixture data. Actual bound rename, stable identity, exact dated history intervals and refreshed site option; actual retirement of one eligible assigned person with explicit bound consent and verified atomic receipt, exact old/new assignment interval, active person identity, three total audits and two receipts, no hard delete and complete unchanged attendance, revisions and identity snapshots. Mandatory movements marker on both architectures, static removal guards. No production logic, schema, matrix, timeout or package change. Fresh Windows CI and physical UAT pending; next roster screens 036–045.

### Phase 12G.5 — correct historical catalogue acceptance

Core 48655885219 passed, Release 48655885435 failed in both movement jobs 149543435677 and 149543435972 at Program.cs:3304, after successful verified retirement receipt and durable assignment/audit checks. Both production catalogue readers intentionally call ListSitesAsync(includeInactive: true); an inactive site's identity remains available for historical filters. The former probe incorrectly required absence from SiteOptions. Replace that wait with actual refresh completion and assert exactly one retained inactive row at revision 3, no rename/retire commands on either stale or current inactive row, former site excludes the moved person, destination includes the same active identity at revision 2. Preserve all SQL checks and markers. No production change or deadline change. Main Release 48655399668 separately failed with Junction fixture creation timed out in x86 bulk; failed jobs rerun on unchanged main. Require fresh head and green main before merge.

### Phase 12G.5 — parent refresh closes the catalogue before historical readback

Release 48774607364 failed in movement jobs 149947225913 and 149947226098 with Sequence contains no matching element after the confirmed retirement and SQL assertions. Source review: NativeSiteRetirementViewModel.Close resets then raises CommittedAndClosed; NativeSiteCatalogViewModel starts refresh then raises its own CommittedAndClosed, and AdministrationPageViewModel.RefreshAsync calls HideRows, which force-cancels the catalogue and clears Sites. The previous test tried to read that closed catalogue. Assert actual closed/scrubbed boundary, reopen using the bound administration command, require exactly one inactive identity at revision 3 and no stale/current mutation commands, close again, then verify the former-site and destination filters. Keep all independent SQL snapshots, mandatory markers and timeout values. Add explicit stage diagnostics and static negative guards. Main Release 48655399668 rerun is now green. Fresh exact-head CI still mandatory; no production changes.

### Phase 12G.5 — retained search and independent site-commit CI partition

Release 48778667379: x64 movement job 149961121387 passed retirement commit, parent close, reopen and historical row checks, then failed destination identity assertion. Source: previous archive acceptance searches 925902 and SelectStatusAsync/SelectSiteAsync do not clear search. Explicitly search 925903 and prove positive original identity before mutation; exact source-zero/destination-one filtered readbacks preserve the search and selected site. x86 job 149961121340 reached the added site fixture only after ~1167 seconds and exhausted 1200-second cumulative movement watchdog. Move only the new site-commit acceptance into mandatory independent site-commits jobs for x86 and x64, reusing the real bulk login and attendance fixture, deliberately setting a different person's search first, then verifying durable logout. The existing movements partition retains every prior review, movement and archive test and 1200-second watchdog; new independent jobs have 720-second process limit and original 30-minute job / 60-second condition limits. Packaging requires all legs, static guard updated to require both architectures and exact evidence in new partition; no production logic, schema or build-policy changes. Fresh CI mandatory.


## Phase 12H.1 — native roster layout review (screens 036, 044–045)

PR #289 merged at 479cb83ad320db8dd3b8edc99488ea07a1542656 after exact-head Core 48784313594 and Release 48784313652 success; development Portable x86 artifact 16523468266. Main Core 48791019048 and Release 48791019353 pending at branch creation. Begin roster family acceptance with a bounded read-only layout review in the existing independent site-commits partition. Open the actual bound administration button, require the canonical RTL immutable six-column grid and exact definition count, deny protected system-row mutations, review a new caption and invalidate approval after editing, cancel and close without writes; verify independent definition/value/audit counts. Both architecture legs require a dedicated runtime marker with positive and removal-negative guards. Keep 24 native legs, nine deterministic shards, existing process deadlines and development/full packaging policy. No production or schema changes. Fresh Windows CI, actual column commits, import/export route acceptance and physical UAT remain pending.


## Phase 12H.2 — actual native roster column commits (screens 036, 044–045)

PR #290 merged at 0067cb1be339d7a2622d854750e4cc1e512833ab after exact-head Core 48791484381 and Release 48791484431 success; development Portable x86 artifact 16528122944. Previous main Core/Release 48791019048/48791019353 also passed. Main after #290 Core 48797302669 and Release 48797302618 pending at branch creation. Add an independent mandatory roster-commits scenario on x86 and x64, using the real WPF/SQLCipher bulk fixture. Explicit bound create, rename, deactivate, close/reopen, immutable column identity/key, snapshot changes, protected definitions and all pre-existing custom value/attendance snapshots, exactly one audit and receipt per reviewed commit, inactive retained row, stale row rejection and durable logout. The created column is empty; populated-column type denial and value preservation require a distinct acceptance fixture. Keep all previous 24 native legs and deadlines; new legs use a 720s watchdog within the existing 30-minute job. All 26 native legs and nine deterministic shards precede development/full packaging. No production logic, schema or packaging mode changes. Fresh Windows CI and physical UAT pending; import/export route acceptance remains next.


## Phase 12H.3 — populated native roster column integrity (screens 044–045)

PR #291 merged at 436ed12bd3d71b1cb4ee46ecd8c3718f910ce256 after exact-head Core 48797930446 and Release 48797930325 success; development Portable x86 artifact 16534440309. Previous main Core/Release 48797302669/48797302618 passed; new main Core 48808331737 and Release 48808331785 pending at branch creation. Preserve the independently required empty-column acceptance and add populated-roster-commits on both architectures. After genuine bound column creation, insert two distinct nonempty synthetic values for two existing test persons into the disposable encrypted database (fixture seeding only, not evidence of the value-editing UI). Reopen canonical catalogue, verify exact stored count, reject stale empty row, disabled actual bound type selector and direct draft type change, then review and commit rename and logical retirement. Require the same immutable column ID/key, unchanged full value/attendance/protected-definition snapshots, exact audit/receipt counts, retained inactive definition with both values, durable logout and dedicated runtime markers. All previous tests and deadlines retained; additional independent process limit 720s, existing 30-minute job limit; 28 native legs and nine deterministic shards precede packaging. No production logic, schema or package mode changes. Fresh Windows CI and physical UAT pending; next import screens 037–040 and export 041–043.


## Phase 12I.1 — native Excel import preview (screens 037–039)

PR #292 merged at 13b57bebdd76c5a37dc0e0d007d1a19e38a416b3 after exact-head Core 48808825317 and Release 48808825197 success; development Portable x86 artifact 16538978032. Previous main Core/Release 48808331737/48808331785 passed. Post-merge main Core 48837149642 and Release 48837149592 queued at branch creation. Add isolated mandatory import-preview on x86/x64: real WPF navigation, actor-bound picker capture, synthetic two-sheet XLSX with standard relationships, original parser/backend preview, complete bound read-only accepted/rejected grids, duplicate existing identity rejection, new-site approval, all-sheet scope invalidates previous approvals and stale picker, fresh two-sheet preview, cancellation, unchanged durable business-table counts and logout. The probe directly supplies workbook bytes to the same view model used by the native picker; it does not automate the modal Windows dialog. Staged preview tokens may be written by the canonical service; no personnel/site/attendance/import-batch business writes are authorized. Preserve previous 28 native legs and deadlines; add two 720s isolated processes within the existing 30-minute job bound. All 30 native legs and nine deterministic shards gate packaging. No production logic, schema or package-mode changes. Fresh Windows CI and physical UAT pending. Actual reviewed import commit, rejection history (040), boundary cases and export (041–043) remain separate gates.

Phase 12I.1 CI repair (run 48843150617): both x86/x64 probes published successfully but failed at first-sheet review. The canonical bridge Analyze response included totalRows, whereas Preview omitted it; native reconciliation deliberately compares the two and rejected the incomplete response before exposing any review. Restore totalRows from accepted + custom updates + issues, identical to Analyze and the signed plan. Keep strict equality, all 30 required native legs, all approvals and nonmutation checks. Add explicit missing-review diagnostics and synthetic review summaries for both worksheet modes; no relaxation or schema change. Exact-head Windows validation remains required.


## Phase 12I.2 — native Excel import commit and saved outcome (screens 039–040)

PR #293 merged at 5e7e2012548a8860bfb53bab3926710f3c683599 after exact-head Core 48863049042 and Release 48863049004 success (development Portable x86 artifact 16566077256). Add independent mandatory import-commit x86/x64 cases, retaining import-preview. Use synthetic two-sheet workbook bytes and actual bound WPF approvals/commit button; verify 2 new people, 1 rejected existing identity, 1 new site, exact batch/issue/receipt and operation audit counts, no second confirmation, full unchanged pre-existing identity/assignment/attendance/custom-value snapshots. Reopen saved owner history through WPF, verify canonical batch receipt and rejected row, read-only RTL grids, stale selection denial after refresh, no implicit export authorization and durable logout. 32 mandatory native acceptance legs; new process 720s; prior gates, deadlines, package mode and production logic/schema remain unchanged. The real modal file picker, rejected-row XLSX export and physical UAT remain separate acceptance work. Do not mark functionalParityVerified true until full gate coverage and acceptance.


## Phase 12I.3 — native saved import rejection XLSX export (screen 040)

PR #294 merged at 59e19f1887f6be8b76b69ec70f04508bbfed211e after exact-head Core 48873493575 and Release 48873493471 success (development Portable x86 artifact 16570492785). Add independent mandatory import-issues-export cases on x86 and x64; preserve both prior import acceptance scenarios. Reuse real reviewed two-sheet commit in an isolated encrypted fixture, configure a safe local output directory in test-only settings without enabling background backup, assert the actual bound export button denies execution before approval, require explicit acknowledgement, verify approval alone writes no files, then invoke the actual WPF export command. Verify receipt belongs to the saved batch and output stays inside configured folder; inspect genuine OpenXML parts, RTL sheet, literal cells, exact saved rejection and headers, prior sentinel, unchanged file hash after denied repeat and no partial files; compare full business table and audit snapshots; verify history refresh and durable logout scrub receipts. 34 mandatory native legs with separate 720s process limit; prior deadlines and package mode unchanged. No production code/schema changes. Modal picker, existing-target collision through a new approved attempt, and physical UAT remain separate gates. Next: remaining roster export screens 041–043; do not mark functional parity complete before all acceptance gates.


## Phase 12J.1 — general roster export entry and scoped result (screens 041–043)

PR #295 merged at b8c7d6cde08b33c1a69d5a72086a452b530319e0 after exact-head Core 48881532358 and Release 48881532283 success (development Portable x86 artifact 16573673805). Add independent required roster-export-route scenario on x86/x64. Reuse canonical encrypted bulk fixture; activate actual bound Administration and Reports general roster export entry buttons, verify no implicit preview or file, retain period/site/search through navigation, check exact one-person filtered preview, close and reopen fresh review, confirm an isolated local destination and actual bound filename, verify scoped receipt and final 100% progress plus readonly result grid and independent RTL XLSX readback excluding other identities. Preserve prior file, attendance counts and global output preference; close and durable logout scrub state. 36 required native legs; existing scenarios/deadlines and development package policy retained, independent 720s process. No production logic or database schema changed. Site selection and folder path supplied through existing view-model methods in fixture; modal picker, live cancellation and physical UAT remain separate acceptance. Do not mark functional parity complete before all gates.


## Phase 12J.2 — monthly roster export cancellation and rollback (screen 043)

PR #296 merged at dcbf0a53d5c338c4ba38df693d5d3b99098255fd after exact-head Core 48891264572 and Release 48891264571 success (development Portable x86 artifact 16580269746). Add separate mandatory roster-export-cancel x86/x64 cases. Real WPF report entry, preview and confirmation; deterministically invoke native stop command at initial exporting notification, before backend work, and verify no receipt, no stale approval and no file. Separately exercise actual SQLCipher writer cancellation at the per-site row-progress checkpoint after consolidated publication, verifying rollback of the new consolidated workbook and owned partial file; no timing race or fake writer. Confirm existing filename through WPF and require no clobber, no receipt and fresh review; explicitly review a new name and recover a complete two-workbook set. Preserve prior bytes, business table snapshots and global output preference; close and durable logout scrub state. 38 mandatory native legs; existing deadlines and package mode unchanged, independent 720s process. No production logic/schema changes. Actual physical cancellation button during a long export, folder picker and physical UAT remain separate gates; the mid-write cancellation here is service-level rather than a timed UI click.

Phase 12J.2 CI repair (run 48898463845): x64 roster-export-cancel failed its combined early-stop state assertion. Monthly scope notifications may synchronously reenter Excel.Notify; an outer captured event handler can run again after unsubscription and overwrite stop evidence. Latch the observation before command execution, log individual state flags, and explicitly reject a pre-canceled token before entering the real backend. Separately x86 primary crossed local midnight at OpenDailyReviewAsync (Program.cs:937); its current-day identity guard must remain intact. On the disposable primary runner only, select a timezone with a safe local-day window if starting in the final hour, log it and restore the original zone. Do not change system clock, product dates, guard, watchdog, package mode or the 38 mandatory native legs. Exact-head Windows revalidation required; no claim of a successful new run until CI confirms.

## Phase 12K.1 — native user account catalogue and creation review (screens 046–047)

PR #297 merged at f78b2163d3ae212b2ceef1bc10ea60ee0709dcef after exact-head Core 48975272361 and Release 48975272466 passed (development Portable x86 artifact 16617139127). Post-merge main Core 48982551910 and Release 48982551912 were pending at branch planning. Add a separate required account-review process on each architecture, reusing the fresh encrypted WPF founder and three-person fixture before attendance writes. Verify the canonical RTL immutable account grid, founder action denial, empty and exact account search, allowed creation roles, incomplete preview denial, actual bound active-person search, selection, role and username, reviewed identity, changed metadata revocation, cancellation without new users/audits/receipts/person writes and durable logout. All previous 38 legs retained; 40 total before packaging, 720-second independent watchdog, unchanged package modes and production/schema code. No account creation commit, password change, disable/reactivate or physical acceptance is claimed in this review slice. Exact-head Core/Release and green merged main required before adoption.

## Phase 12K.2 — native account creation commit (screen 047)

PR #298 merged at 929f7590ff81925f039feafc90b11af9ecd16d10 after exact-head Core 48982911227 and Release 48982911183 passed, all 40 native legs and development Portable x86 artifact 16621927328. Previous main Core 48982551910 and Release 48982551912 passed. Post-merge Core 48990268891 and Release 48990268886 pending at branch planning. Add independent account-commit x86/x64 processes: reuse actual bound review, change metadata and explicitly review again; use real WPF PasswordBox and routed confirm click, verify mismatch denial with no writes, exact receipt, cleared secrets, duplicate click denial, independent encrypted user/role-history/audit/receipt readback, unchanged person and attendance counts and refreshed account grid. After founder logout, authenticate the new supervisor using the real password and reject account management, then prove durable logout. Preserve original review-only partition and all 40 previous mandatory legs; 42 total, separate 720s budget and unchanged production/schema/package policy. Physical interaction, ordinary-admin account creation, password rotation and disable/reactivate remain distinct gates. Exact-head Core/Release and green merged main required.

## Phase 12K.3 — ordinary administration account scope (screens 046–047)

PR #299 merged at 2c37764150ef9ea4e9e3d05c8bcc33e1a4c7b43b after exact-head Core 48990515457 and Release 48990515469 passed, all 42 native legs and development Portable x86 artifact 16624508234. Previous main Core 48990268891 and Release 48990268886 passed. New main Core 48996549434 and Release 48996549479 pending at branch planning. Add independent account-roles x86/x64 scenario using the fresh encrypted three-person founder fixture. Create ordinary administration via real WPF controls, authenticate that account, verify restricted empty catalogue and founder search denial, require supervisor-only role picker and deny elevated intent both in the native review and directly in the canonical service with real principal and unchanged durable counts. Create a supervisor via actual WPF PasswordBox confirmation, verify scoped readback, attribution and two exact account receipts/audits, preserve personnel/attendance counts, authenticate supervisor and deny user management, prove all three durable logouts. No production/schema changes. Preserve all 42 mandatory legs, 44 total, independent 720-second processes and existing packaging policy. Password rotation, deactivation/reactivation and physical UAT remain separate gates; exact-head Core/Release and green merged main required.

## Phase 12K.4 — native password rotation (screen 048)

PR #300 merged at f48594b718a00b52af904852ad9ce5e09f7b3c46 after exact-head Core 48996772620 and Release 48996772608 passed, all 44 native legs and development Portable x86 artifact 16628420550. Previous main Core 48996549434 and Release 48996549479 passed. New main Core 49001502091 and Release 49001502124 pending at branch planning. Add independent account-password x86/x64 scenario: genuine founder-created supervisor and original login, explicit logout and founder reauthentication under single-session policy; actual account grid action with exact reviewed row, reject founder self/stale row and mismatched passwords with no writes, actual WPF PasswordBox routed confirmation, verified receipt and secret scrubbing, credential hash/salt rotation and unchanged durable identity, exactly one rotation audit/receipt and unchanged roster/attendance/role history, refreshed revision and rejection of old credentials, new credential login with original role and final durable logout. Prior supervisor session remains revoked (no fabricated concurrent session). Preserve prior 44 legs, 46 total, independent 720-second processes before packaging. No production/schema changes. Deactivate/reactivate, concurrent revocation edge cases and physical UAT remain separate gates; exact-head Core/Release and green merged main required.

## Phase 12K.5 — native account deactivation and reactivation (screen 049)

PR #301 merged at 722190d91b232352f3527b13b33ea29c91149352 after exact-head Core 49001696559 and Release 49001696573 passed, all 46 native legs and development Portable x86 artifact 16629903522. Previous main Core 49001502091 and Release 49001502124 passed. New main Core 49010745419 and Release 49010745399 pending at branch planning. Add independent account-lifecycle x86/x64 scenario using actual WPF account-row actions and confirmation, protect founder, reject canceled deactivation without writes, verify durable inactive revision and rejected login, require explicit reactivation reason and invalidate review on edits, verify active revision, original credentials/identity/role/history and roster unchanged, exact two audit/receipt writes, prior session remains revoked and new login requires a fresh nonce. No hard deletion, fabricated concurrent sessions or production/schema change. Preserve all 46 previous legs; 48 total, independent 720-second processes before packaging. Negative eligibility and concurrent lifecycle edge cases, audit screens and physical UAT remain separate gates. Require exact-head Core/Release and green merged main.

## Phase 12K.6 — account eligibility and CI readback efficiency (screen 049)

PR #302 merged at e9c773e1b945680554ff680c7809c289f35f2014 after exact-head Core 49010934081 and Release 49010934084 passed, all 48 native legs and development Portable x86 artifact 16633868040. Prior main Core 49010745419 and Release 49010745399 green; new main Core 49016526356 and Release 49016526336 pending. Baseline Release 49010934084: 48m55s overall, 48 native legs, x86 bulk 20.3m (started 24.7m), movements 16.9m, primary 15.2m, return 10.2m; package/acceptance/hash after last test about 3.9m. Core 9m job. Runner queue varied up to 30.2m; do not promise speedup or change hosted quota. Optimize existing consecutive read-only SQLCipher count assertions using existing independently opened nonpooled connection per group: 83 new groups, 350 exact prior SQL/expected comparisons, 267 fewer connection openings across source paths (not all execute in any one leg). Retain every query and expected value, same assertion positions, no production code, database security, timeouts, matrix, build or package policy changes. Guard plain and interpolated grouped inventories. Extend existing account-lifecycle process without more jobs: after successful deactivation/reactivation and logout, deactivate again and create a real replacement account for the same person through the authorized canonical service; native reactivation must reject duplicate active linkage, leave durable counts unchanged, keep original disabled, and allow replacement login only. Existing acceptance marker remains after both paths. Compare subsequent exact-head job wall times with baseline; physical UAT and inactive-roster eligibility cases remain distinct gates. No speed claim until measured.

## CI efficiency 12K.6b — preserve cases, reduce Windows runner allocation

PR #303 merged at 89dd574b21bb95305530df47681a1a3bb336ea18; exact-head Core 49016955108 and Release 49016955101 succeeded with all 48 native scenario/architecture cases, development artifact 16637062026. Prior main Core 49016526356 and Release 49016526336 succeeded. Post-merge Core 49022815274 and Release 49022815278 pending. Baseline #302 Release 48.9m vs #303 51.2m; x86 bulk 20.3 -> 13.0m, movements 16.9 -> 16.1m, primary 15.2 -> 14.8m, return 10.2 -> 9.7m. The #303 critical primary leg started at 32.3m, ended 47.0m; native runner scheduling outweighed the local improvement. Keep 24 exact native scenarios on each of x86/x64 (48 total), all current 1162+ deterministic test inventory and packaging gates. Matrix 24 -> 17 batches per architecture, 48 -> 34 Windows native jobs; 10 heavy or runner-sensitive cases standalone, 7 pairs of short cases. Each case independently publishes test-only binaries to a unique path, executes original unchanged branch and timeout, cleans process/tree and opposite-probe environment, logs case result and elapsed time. A failing case is recorded and remaining pair executes; any failure or missing exact ordered pass evidence fails the entire batch. Keep 30-minute job ceiling and fail-fast false, no runner quota/production/security/test/package changes. New matrix and negative guards reject missing, duplicate, excluded and skipped cases or failure bypass. Measure overall elapsed and case timings on exact-head green results before claiming a speedup. Remaining account inactive-roster eligibility, audit and settings screen acceptance not advanced in this CI-only change.
