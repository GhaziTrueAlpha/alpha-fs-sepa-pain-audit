# SEPA pain.001 Auditor

SEPA pain.001 payment files fail at the bank for subtle header totals, bad IBAN checksums, duplicate end-to-end IDs, or invalid execution dates. This F# script parses the XML with namespace-agnostic local names, validates control totals and transaction fields, and emits text or JSON audit reports with CI-friendly exit codes.

**Stack:** F#  
**Edition:** Public  
**Maintainer:** Alpha Insiders

## Features
- Extracts group header totals, payment-info dates, debtor accounts, and transaction details without namespace brittleness
- Validates IBAN country lengths and mod-97 checksums, BIC structure, currency codes, positive amounts, and two-decimal scale
- Checks NbOfTxs and CtrlSum against transactions plus duplicate EndToEndId values and execution dates
- Reports multi-currency warnings and supports strict mode, text output, and single-document JSON reports

## Quick start
```bash
dotnet fsi src/SepaAudit.fsx examples/sample.xml ; dotnet fsi src/SepaAudit.fsx --json --strict examples/sample.xml ; dotnet fsi tests/Tests.fsx
```

## Project layout
- `CHANGELOG.md`
- `LICENSE`
- `README.md`
- `VERSION`
- `docs/DEVLOG.md`
- `examples/sample.xml`
- `src/SepaAudit.Core.fsx`
- `src/SepaAudit.fsx`
- `tests/Tests.fsx`

## Versioning
This repository follows a versioned commit timeline: each commit in the history records a concrete milestone, starting from 0.1.0 up to v1.0.0. See `CHANGELOG.md` for the full release timeline.

## License
MIT © 2026 Alpha Insiders
