# Commission Manager

- Work locally. Git and GitHub actions require explicit user approval.
- Follow the calculation rules in docs/BUSINESS_RULES.md.
- Keep financial rules in the engine and unresolved decisions in docs/BUSINESS_RULES.md. Never introduce a default that changes a payable amount for an unapproved rule.
- Preserve SQLite data and finalized snapshots. Add forward migrations and use the SQLite Backup API.
- Build and test each completed phase. Keep docs/CHECKLIST.md and README.md current.
- Keep the desktop app, installation and all runtime assets fully offline.

- Publish the root shortcut and stable local executable through scripts/Publish-Local.ps1. Never point the launcher at debug output.
- Keep destructive verification in synthetic scratch profiles. Run scripts/Package-Audit.py after collecting fresh TRX, screen captures and benchmark measurements.
- Keep credentials, business data, and generated audit or release output out of source control. Use security.example.json for the public configuration template.
- Preserve stable component IDs across method versions. Keep assigned period values and finalized snapshots immutable, and include the legacy snapshot reader and legacy migration tests in future component changes.
## International Edition isolation

- Work in this English edition source directory or an explicitly approved English worktree. Never launch against, publish over, or install into the Persian profile. The International publish script creates distribution files only.
- Keep the International SQLite application identifier, installer identity, data path, and password configuration distinct. Preserve captured currency definitions and exact minor-unit amounts.
- Run desktop verification on a separate invisible Win32 desktop using synthetic data. The owner’s normal desktop and preferences remain untouched.
