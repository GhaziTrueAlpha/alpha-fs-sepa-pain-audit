# SEPA pain.001 Auditor

> SEPA pain.001 payment files fail at the bank for subtle header totals, bad IBAN checksums, duplicate end-to-end IDs, or invalid execution dates. This F# script parses the XML with namespace-agnostic local names, validates control totals and transaction fields, and emits text or JSON audit reports with CI-friendly exit codes.

**Stack:** F#

**Status:** v0.11.0 development checkpoint (2024-08-28)

## Recent checkpoints
- v0.6.0 (2024-06-03): review Audit group header counts, control sums, and transaction presence implementation notes in DEVLOG
- v0.7.0 (2024-07-15): Audit group header counts, control sums, and transaction presence
- v0.8.0 (2024-07-20): outline Audit transaction IDs, duplicate end-to-end references, amounts, currencies, IBANs, and BICs...
- v0.9.0 (2024-08-04): refine Audit transaction IDs, duplicate end-to-end references, amounts, currencies, IBANs, and BICs...
- v0.10.0 (2024-08-20): Audit transaction IDs, duplicate end-to-end references, amounts, currencies, IBANs, and BICs
- v0.11.0 (2024-08-28): summarize Render per-file text diagnostics with severity and summary lines implementation notes in DEVLOG

## Next milestone
- v0.12.0: Render per-file text diagnostics with severity and summary lines
