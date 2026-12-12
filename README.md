# SEPA pain.001 Auditor

> SEPA pain.001 payment files fail at the bank for subtle header totals, bad IBAN checksums, duplicate end-to-end IDs, or invalid execution dates. This F# script parses the XML with namespace-agnostic local names, validates control totals and transaction fields, and emits text or JSON audit reports with CI-friendly exit codes.

**Stack:** F#

**Status:** v0.22.0 development checkpoint (2026-12-12)

## Recent checkpoints
- v0.17.0 (2026-09-27): Audit payment execution dates and flag multi-currency messages
- v0.18.0 (2026-10-22): Add F# test script covering IBAN, control totals, duplicates, dates, and currency warnings
- v0.19.0 (2026-11-03): polish Harden JSON control escaping and malformed XML element errors implementation notes in DEVLOG
- v0.20.0 (2026-11-21): Harden JSON control escaping and malformed XML element errors
- v0.21.0 (2026-11-25): tighten Finalize strict exit behavior, CLI help contract, and release checks implementation notes in DEVLOG
- v0.22.0 (2026-12-12): outline Finalize strict exit behavior, CLI help contract, and release checks implementation notes in DEVLOG

## Next milestone
- v1.0.0: Finalize strict exit behavior, CLI help contract, and release checks
