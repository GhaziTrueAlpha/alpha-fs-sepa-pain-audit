# SEPA pain.001 Auditor

> SEPA pain.001 payment files fail at the bank for subtle header totals, bad IBAN checksums, duplicate end-to-end IDs, or invalid execution dates. This F# script parses the XML with namespace-agnostic local names, validates control totals and transaction fields, and emits text or JSON audit reports with CI-friendly exit codes.

**Stack:** F#

**Status:** v0.2.0 development checkpoint (2019-11-28)

## Recent checkpoints
- v0.1.0 (2019-11-20): Add SEPA pain.001 XML extraction module and sample message
- v0.2.0 (2019-11-28): tighten Implement IBAN normalization, country lengths, and mod-97 checksum validation implementation notes...

## Next milestone
- v0.3.0: Implement IBAN normalization, country lengths, and mod-97 checksum validation
