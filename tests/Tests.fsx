#load "../src/SepaAudit.Core.fsx"

open System
open SepaAudit

let mutable failures = 0

let check (label: string) (condition: bool) =
    if condition then
        printfn "ok - %s" label
    else
        eprintfn "FAIL - %s" label
        failures <- failures + 1

let ibanDe = "DE89370400440532013000"
let ibanDe2 = "DE44500105175407324931"
let ibanFr = "FR1420041010050500013M02606"

let txnXml (e2e: string) (amount: string) (currency: string) (creditorIban: string) (bic: string) =
    sprintf """      <CdtTrfTxInf>
        <PmtId><EndToEndId>%s</EndToEndId></PmtId>
        <Amt><InstdAmt Ccy="%s">%s</InstdAmt></Amt>
        <CdtrAcct><Id><IBAN>%s</IBAN></Id></CdtrAcct>
        <CdtrAgt><FinInstnId><BICFI>%s</BICFI></FinInstnId></CdtrAgt>
      </CdtTrfTxInf>""" e2e currency amount creditorIban bic

let messageXml (nb: string) (ctrl: string) (date: string) (debtorIban: string) (transactionsXml: string) =
    sprintf """<?xml version="1.0" encoding="UTF-8"?>
<Document xmlns="urn:iso:std:iso:20022:tech:xsd:pain.001.001.09">
  <CstmrCdtTrfInitn>
    <GrpHdr>
      <MsgId>MSG-TEST-1</MsgId>
      <NbOfTxs>%s</NbOfTxs>
      <CtrlSum>%s</CtrlSum>
    </GrpHdr>
    <PmtInf>
      <PmtInfId>PMT-TEST-1</PmtInfId>
      <ReqdExctnDt><Dt>%s</Dt></ReqdExctnDt>
      <DbtrAcct><Id><IBAN>%s</IBAN></Id></DbtrAcct>
%s
    </PmtInf>
  </CstmrCdtTrfInitn>
</Document>""" nb ctrl date debtorIban transactionsXml

let findingsOf (xml: string) =
    match auditXml xml with
    | Ok findings -> findings
    | Error err ->
        check ("auditXml unexpectedly failed: " + err) false
        []

let hasCode (code: string) (findings: Finding list) =
    findings |> List.exists (fun f -> f.Code = code)

let validMessage () =
    messageXml "1" "100.00" "2026-12-24" ibanDe (txnXml "E2E-1" "100.00" "EUR" ibanDe2 "DEUTDEFF")

check "IBAN accepts classic German IBAN with spaces"
    (match validateIban "DE89 3704 0044 0532 0130 00" with
     | Ok "DE89370400440532013000" -> true
     | _ -> false)
check "IBAN rejects checksum corruption"
    (match validateIban "DE00370400440532013000" with
     | Error msg when msg.Contains("checksum") -> true
     | _ -> false)
check "IBAN rejects wrong country length"
    (match validateIban "DE8937040044053201300" with
     | Error msg when msg.Contains("22 characters") -> true
     | _ -> false)
check "IBAN rejects unsupported country"
    (match validateIban "ZZ89370400440532013000" with
     | Error msg when msg.Contains("unsupported") -> true
     | _ -> false)
check "IBAN accepts French format" (match validateIban ibanFr with Ok _ -> true | _ -> false)
check "BIC accepts 8 and 11 character values"
    ((match validateBic "deutdeff" with Ok "DEUTDEFF" -> true | _ -> false) &&
     (match validateBic "DEUTDEFF500" with Ok _ -> true | _ -> false))
check "BIC rejects short value" (match validateBic "BAD" with Error _ -> true | _ -> false)
check "Decimal parses invariant input" (tryDecimal "125.50" = Some 125.50m)
check "Currency accepts EUR" (isValidCurrency "EUR")
check "Currency rejects lower-case code" (not (isValidCurrency "eur"))

let validFindings = findingsOf (validMessage())
check "valid message has no findings" (List.isEmpty validFindings)

let countMismatch = findingsOf (messageXml "2" "100.00" "2026-12-24" ibanDe (txnXml "E2E-1" "100.00" "EUR" ibanDe2 "DEUTDEFF"))
check "NbOfTxs mismatch detected" (hasCode "NB_OF_TXS_MISMATCH" countMismatch)

let sumMismatch = findingsOf (messageXml "1" "90.00" "2026-12-24" ibanDe (txnXml "E2E-1" "100.00" "EUR" ibanDe2 "DEUTDEFF"))
check "CtrlSum mismatch detected" (hasCode "CTRL_SUM_MISMATCH" sumMismatch)

let missingMsgId = (validMessage()).Replace("<MsgId>MSG-TEST-1</MsgId>", "")
check "missing MsgId detected" (hasCode "MISSING_MSGID" (findingsOf missingMsgId))

let badTxn =
    findingsOf
        (messageXml "1" "100.123" "2026-12-24" ibanDe
            (txnXml "" "100.123" "EU" "DE00370400440532013000" "BAD"))
check "missing E2E detected" (hasCode "MISSING_E2E_ID" badTxn)
check "amount scale detected" (hasCode "AMOUNT_SCALE" badTxn)
check "invalid currency detected" (hasCode "INVALID_CURRENCY" badTxn)
check "invalid creditor IBAN detected" (hasCode "INVALID_CREDITOR_IBAN" badTxn)
check "invalid BIC detected" (hasCode "INVALID_BIC" badTxn)

let badDebtor =
    findingsOf
        (messageXml "1" "10.00" "2026-12-24" "DE00370400440532013000"
            (txnXml "E2E-1" "10.00" "EUR" ibanDe2 "DEUTDEFF"))
check "invalid debtor IBAN detected" (hasCode "INVALID_DEBTOR_IBAN" badDebtor)

let dupTxns =
    txnXml "E2E-1" "10.00" "EUR" ibanDe2 "DEUTDEFF" + "\n" +
    txnXml "E2E-1" "10.00" "EUR" ibanDe2 "DEUTDEFF"
let dupFindings = findingsOf (messageXml "2" "20.00" "2026-12-24" ibanDe dupTxns)
check "duplicate E2E detected" (hasCode "DUPLICATE_E2E_ID" dupFindings)

let badDate =
    findingsOf
        (messageXml "1" "10.00" "2026-02-30" ibanDe
            (txnXml "E2E-1" "10.00" "EUR" ibanDe2 "DEUTDEFF"))
check "invalid execution date detected" (hasCode "INVALID_EXECUTION_DATE" badDate)

let missingDateXml = (validMessage()).Replace("<ReqdExctnDt><Dt>2026-12-24</Dt></ReqdExctnDt>", "")
check "missing execution date detected" (hasCode "MISSING_EXECUTION_DATE" (findingsOf missingDateXml))

let multiTxns =
    txnXml "E2E-1" "10.00" "EUR" ibanDe2 "DEUTDEFF" + "\n" +
    txnXml "E2E-2" "10.00" "USD" ibanDe2 "DEUTDEFF"
let multiFindings = findingsOf (messageXml "2" "20.00" "2026-12-24" ibanDe multiTxns)
check "multi-currency warning detected"
    (multiFindings |> List.exists (fun f -> f.Code = "MULTI_CURRENCY" && f.Severity = Warning))

let noNs = (validMessage()).Replace(" xmlns=\"urn:iso:std:iso:20022:tech:xsd:pain.001.001.09\"", "")
check "namespace-free XML accepted" (List.isEmpty (findingsOf noNs))

check "malformed XML returns Error"
    (match auditXml "<Document><CstmrCdtTrfInitn>" with
     | Error _ -> true
     | Ok _ -> false)
check "empty XML returns Error"
    (match auditXml "" with
     | Error _ -> true
     | Ok _ -> false)

let missingHeader = auditXml "<Document><CstmrCdtTrfInitn><PmtInf/></CstmrCdtTrfInitn></Document>"
check "missing GrpHdr returns Error"
    (match missingHeader with
     | Error msg when msg.Contains("GrpHdr") -> true
     | _ -> false)

let text =
    renderText "sample.xml"
        [ { Severity = Warning
            Code = "MULTI_CURRENCY"
            Context = "CstmrCdtTrfInitn"
            Message = "multiple currencies present: EUR, USD" } ]
check "text report has warning line" (text.Contains("sample.xml: WARNING MULTI_CURRENCY"))
check "text report has summary" (text.Contains("Summary: 0 error(s), 1 warning(s)"))

let json =
    renderJsonReport
        [ ("a\"b.xml",
           [ { Severity = Error
               Code = "X"
               Context = "ctx"
               Message = "line1\nline2\t\"quoted\"\rctrl\u0001end" } ]) ]
check "json marks not ok" (json.Contains("\"ok\":false"))
check "json escapes filename quote" (json.Contains("a\\\"b.xml"))
check "json escapes newline" (json.Contains("line1\\nline2"))
check "json escapes tab" (json.Contains("\\t"))
check "json escapes carriage return" (json.Contains("\\r"))
check "json escapes quote" (json.Contains("\\\"quoted\\\""))
check "json escapes control characters" (json.Contains("ctrl\\u0001end"))

let warningOnly =
    [ { Severity = Warning
        Code = "MULTI_CURRENCY"
        Context = "CstmrCdtTrfInitn"
        Message = "multiple currencies present: EUR, USD" } ]
let errorOnly =
    [ { Severity = Error
        Code = "NB_OF_TXS_MISMATCH"
        Context = "GrpHdr"
        Message = "mismatch" } ]
check "shouldFail ignores warnings in normal mode" (not (shouldFail false warningOnly))
check "shouldFail fails warnings in strict mode" (shouldFail true warningOnly)
check "shouldFail fails errors in normal mode" (shouldFail false errorOnly)
check "shouldFail passes clean findings" (not (shouldFail true []))

if failures > 0 then
    eprintfn "%d test(s) failed" failures
    exit 1
else
    printfn "All SepaAudit tests passed"
