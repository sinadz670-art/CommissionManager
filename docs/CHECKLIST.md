# Unified source tree checklist

- [x] Compare the original source trees and capture a read-only production fingerprint baseline.
- [x] Introduce independent edition builds and share application, domain, engine, persistence, and reporting code.
- [x] Keep each edition's calendar, financial presentation, schema, storage, and installer identity.
- [x] Preserve the original automated regression cases and add edition isolation cases.
- [x] Add a distribution build that stages both editions and builds separate installers and ZIPs.
- [x] Run both Release suites, exercise both published applications on hidden desktops, and compare staged, portable, and installer payloads.
- [x] Recheck production fingerprints and document the installer lifecycle limitation.
- [ ] Integrate complete English history into main after approval and verification.
- [ ] Publish a new combined release after explicit approval.
- [ ] Consider retiring the English branch after history, tests, and distribution are verified on main. Branch deletion requires separate approval.

