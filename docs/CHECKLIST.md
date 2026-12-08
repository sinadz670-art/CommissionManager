# Implementation checklist

- [x] Document the financial rules.
- [x] Build the .NET 10 solution and verify NuGet target compatibility.
- [x] Implement and test the exact decimal engine and approved Rial policy.
- [x] Implement sellers, method versions, sales periods, performance entry and audit.
- [x] Implement finalized snapshots, locks and audited revisions.
- [x] Implement the dashboard, historical filters, seller and supervisor reports and XLSX export.
- [x] Implement Persian dates, RTL, local font and system/light/dark themes.
- [x] Implement database migrations and verified SQLite backups and restoration.
- [x] Build the self-contained Windows x64 application and compile the Inno Setup installer.
- [x] Inspect the Windows dashboard, method editor, seller reports and backup page. Reopen populated test data after closing the application.
- [x] Verify the final installer lifecycle on Windows.

## Automated verification

Locked NuGet restore and solution build completed with zero warnings and zero errors. The test suite passed 31 cases covering the engine, SQLite workflows and Excel export.

## Windows desktop verification

Opened the locally installed application and inspected the dashboard. In an isolated populated profile, opened historical reports, restarted the app, created a draft in the desktop UI and copied three seller defaults into the draft.

## Installation and data preservation

Verified the Windows x64 setup, registered version, Start Menu shortcut and optional Desktop shortcut. Reinstalled and uninstalled in an isolated installation directory. The database and daily backup retained identical SHA-256 hashes. The package and portable ZIP contain the runtime and native SQLite and graphics libraries.

## Offline smoke check

The installed application's process had zero TCP connections and zero UDP endpoints during the local dashboard check. This check used process monitoring on the Windows development host.

## 1.0.1 stabilization

- Release build completed with zero warnings and errors.
- 57 automated cases passed.
- Stable root shortcut, installer, portable ZIP and checksums were verified.

## 1.1.0 owner changes

- [x] Protect Base Settings through the shared navigation route, reload JSON, and fail closed.
- [x] Hide the supervisor multiplier from seller screens and XLSX while preserving supervisor calculations.
- [x] Display integer Rial upper boundaries as inclusive and retain the original engine thresholds.
- [x] Verify page scrolling, wheel handoff, and same-page scroll restoration in isolated WPF sessions.
- [x] Verify live numeric grouping, caret position, Backspace, saving and exact integer SQLite storage.
- [x] Verify the period version is read-only in the renderer, store and SQLite.
- [x] Verify editable-cell borders, RTL Tab and Shift+Tab, and keyboard saving.
- [x] Rebuild the Windows release and run all 73 automated tests.
- [x] Verify the final artifact hashes and root shortcut target, and package the review evidence.

## 1.1.1 level editor hotfix

- [x] Reproduce Add Level with the 1.1.0 WPF assemblies and correlate its exception with the application log and Windows Event Viewer.
- [x] Test cell selection, 20 consecutive adds per table, deletion, reordering, interrupted edits, invalid and incomplete inputs, decimal values, valid saves and reopen.
- [x] Exercise all three Add Level buttons and keyboard navigation in the self-contained app using synthetic data.
- [x] Verify one notification and safe shutdown for an unexpected dispatcher error.
- [x] Verify the shortcut and release hashes.

## 1.1.2 assigned period settings

- [x] Render all five settings as selectable, copyable read-only values outside the Tab sequence.
- [x] Save only performance inputs. Keep the existing assignment lock and add a forward SQLite migration for the four standard values.
- [x] Test direct writes against the SQLite triggers, retained draft settings, new participations, migrated data, revisions, historical calculations and XLSX.
- [x] Run all 79 tests and verify the actual self-contained app with synthetic data.

## 1.2.0 dynamic calculation components

- [x] Build ordered method components, dynamic seller defaults, protected period inputs, historical reports and both XLSX exports.
- [x] Verify the forward SQLite migration on a 1.1.2 fixture and on an isolated copy of the production backup.
- [x] Check fixed product quantity tiers, separate supervisor commissions, immutable snapshots and finalized report confidentiality.
- [x] Run the complete Release suite, including the previously shipped 79 cases.
- [x] Exercise the self-contained WPF workflow, both themes, native export dialogs and restart against synthetic data.
- [x] Preserve the production database, preferences, existing backups and security configuration, and verify stable shortcut startup.
- [x] Verify the final installer and portable lifecycle, check release hashes and archive the measured 1.2.0 evidence.
