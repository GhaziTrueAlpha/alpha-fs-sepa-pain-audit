# SEPA pain.001 Auditor

> SEPA pain.001 payment files fail at the bank for subtle header totals, bad IBAN checksums, duplicate end-to-end IDs, or invalid execution dates. This F# script parses the XML with namespace-agnostic local names, validates control totals and transaction fields, and emits text or JSON audit reports with CI-friendly exit codes.

**Stack:** F#

**Status:** v0.15.0 development checkpoint (2025-09-07)

## Recent checkpoints
- v0.10.0 (2024-08-20): Audit transaction IDs, duplicate end-to-end references, amounts, currencies, IBANs, and BICs
- v0.11.0 (2024-08-28): summarize Render per-file text diagnostics with severity and summary lines implementation notes in DEVLOG
- v0.12.0 (2025-06-09): Render per-file text diagnostics with severity and summary lines
- v0.13.0 (2025-06-14): record Emit single-document JSON audit reports with escaped findings implementation notes in DEVLOG
- v0.14.0 (2025-08-27): Emit single-document JSON audit reports with escaped findings
- v0.15.0 (2025-09-07): prepare Add F# script CLI with text and JSON output modes implementation notes in DEVLOG

## Next milestone
- v0.16.0: Add F# script CLI with text and JSON output modes
