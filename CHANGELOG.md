# Changelog

## 1.2.4

### Commission settings and reports

- Populate seller settings from the assigned method’s active components and defaults. Keep independently saved overrides when names and order change.
- Configure independent percentage-based Product Sales rewards using each product’s standard amount and highest qualifying quantity tier. Existing fixed rewards keep their original results. Convert them explicitly in a new method version.
- Show assigned product tiers, quantities, rates and payouts in performance entry, seller reports and Excel exports. Period calculation settings remain read-only.
- Set independent supervisor rates on sales, recruitment and product components. Seller overrides can explicitly set 0%. Supervisor reports and workbooks show each component’s rate and amount. Seller reports and workbooks exclude supervisor information.

### Desktop interface

- Navigate numbered, collapsible component cards with a jump list and expand and collapse actions.
- Edit defaults, rates and tiers in grouped forms with clearer typography, spacing, focus and contrast. The editor retains expanded cards and scroll position on save.
- Both editions share the updated presentation, with Persian RTL and International English LTR layouts.

### Compatibility and verification

- Forward SQLite migrations preserve legacy assignments, captured currencies, and finalized calculations. Existing supervisor multipliers remain available for legacy assignments.
- The Persian Edition uses Rial and the Persian calendar. The International Edition uses the Gregorian calendar, 165 bundled currencies and custom currencies, with currency-specific precision and rounding.
- Both editions use separate installer identities and storage, and work offline. The Windows x64 installers are unsigned.
- Verification covers 117 Persian and 140 International automated tests, report parity and isolated WPF editing with eight components.

## 1.2.0 · unified source

- Build Persian and International editions from one source tree with profile-specific localization, calendars, installer identities, and data roots.
- Preserve the existing Persian and International schemas and financial calculations.
- Reject backups from the other edition before modifying the active database.
- Produce both Windows x64 installers, both portable ZIPs, and one SHA-256 manifest from one distribution command.
# Commission Manager changelog

## 1.2.0 — International Edition

- Added English LTR presentation, Gregorian dates, configurable international currencies, and English seller and supervisor Excel exports.
- Store exact integer minor units and capture currency definitions by method and period. Use the existing commission formulas and round each payable to its currency precision.
- Added separate Windows x64 installer and portable distribution. Independent application storage and SQLite identity protect the Persian edition.
- Added isolated Windows desktop verification and currency regression tests.

## 1.2.0

- Added a versioned commission method builder. Add, remove, duplicate, rename, and reorder any combination of independent sales, recruitment, and Product Sales components. Authorized users can set display names for a draft period.
- Added fixed Rial Product Sales rewards based on the highest achieved quantity tier. Product rewards contribute to seller benefits.
- Generated seller defaults, draft performance forms, seller reports, and Excel sections from the assigned components. Saved calculation settings remain read-only.
- Added supervisor Excel export for current and historical revisions, including per-component rates and payouts and per-seller totals.
- Split dashboard Product Sales rewards from sales and supervisor liabilities. Suppress an aggregate sales figure when multiple component amounts may overlap.
- Added a forward SQLite migration that maps legacy method versions to their three original components. Existing finalized result rows and snapshot JSON retain their original values.
- Verified the Release build and all 93 automated tests. The Windows x64 installer is unsigned.

## 1.1.2

- Made the assigned method version, standard sales target, standard rate and standard retail and wholesale rewards read-only and copyable in period performance.
- Limited performance writes to sales, customers, invoices and retail and wholesale counts. Added a SQLite trigger to protect the four standard values on existing participations.
- Added regressions for existing assignments, new defaults, SQLite upgrades, historical reports and Excel values. Preserved the approved Rial formulas and rounding.

## 1.1.1

- Fixed Add Level, Remove Level and row reordering in the commission, retail and wholesale grids. Grid operations now select cells and synchronize the active edit before changing rows.
- Moved required-value and range validation to Save. Blank entries remain editable, and invalid fields receive a Persian inline message. The designated Standard row remains protected even while another row is being renamed.
- Replaced recursive dispatcher dialogs with a single logged fault and a controlled shutdown if unexpected UI state becomes invalid. Expected business and file errors remain recoverable.
- Added automated WPF regressions and rebuilt the Windows x64 release without a schema or financial-policy change.

## 1.1.0

- Password-protected the shared Base Settings route, with an editable local JSON file and fail-closed behavior.
- Removed the supervisor multiplier from seller WPF and XLSX views. Kept the dedicated supervisor report and approved calculations.
- Presented inclusive whole-Rial upper limits with exact fractional-boundary handling.
- Fixed nested wheel routing, right-hand report whitespace, small-grid viewport sizing and same-page scroll restoration.
- Added live numeric grouping, validation and caret handling. Suppressed false dirty states from initial formatting.
- Made the participation method version read-only, with transactional and SQLite enforcement.
- Improved editable grid borders, focus indication, Tab and Shift+Tab, and inline validation.

## 1.0.1 baseline

## Fixed

- Validate SQLite structure and finalized-record completeness before accepting a backup.
- Limit the history page audit query at the database.
- Fit the initial window to the desktop work area and make the sidebar scroll at compact heights.

- Reject invalid saved theme, retention and backup-folder settings before applying them.

## Changed

- Render an explicit theme background on the desktop root layout.
- Publish through a staging directory before replacing the stable local app.
- Keep engine rule version 1.0.0 and the approved Rial formulas.

## Improved

- Preserve the prior local app at a separate path during publication.
- Added benchmark, desktop capture and regression evidence against isolated fixtures.

## Added

- Root Commission Manager shortcut, application icon and release checksums.
- 26 automated cases covering independent financial expectations, restore guards and audit query ordering.

## Security

- Missing financial lock definitions or required finalized records block database acceptance.
- NuGet advisory check includes direct and transitive dependencies.

## Known limitations

- Installer is unsigned and SQLite data uses Windows filesystem access controls.
- Mixed-direction codes can display in a reordered visual sequence.
- Native DPI and full dialog-workflow verification remain incomplete.

