module SepaAudit

open System
open System.Globalization
open System.Text
open System.Text.RegularExpressions
open System.Xml.Linq

type Severity =
    | Error
    | Warning

type Finding =
    { Severity: Severity
      Code: string
      Context: string
      Message: string }

type RawTxn =
    { PmtInfId: string
      EndToEndId: string
      AmountText: string
      Currency: string
      DebtorIban: string
      CreditorIban: string
      Bic: string option }

type RawMessage =
    { MsgId: string
      NbOfTxsText: string option
      CtrlSumText: string option
      PaymentDates: (string * string option) list
      Transactions: RawTxn list }

let private firstDescendant (name: string) (el: XElement) : XElement option =
    el.Descendants() |> Seq.tryFind (fun d -> d.Name.LocalName = name)

let private firstChild (name: string) (el: XElement) : XElement option =
    el.Elements() |> Seq.tryFind (fun d -> d.Name.LocalName = name)

let private childValue (name: string) (el: XElement) : string option =
    firstChild name el |> Option.map (fun e -> e.Value.Trim())

let private descValue (name: string) (el: XElement) : string option =
    firstDescendant name el |> Option.map (fun e -> e.Value.Trim())

let private accountIban (owner: string) (el: XElement) : string =
    match firstDescendant owner el with
    | Some acct -> defaultArg (descValue "IBAN" acct) ""
    | None -> ""

let parseMessage (xml: string) : Result<RawMessage, string> =
    try
        let doc = XDocument.Parse(xml)
        if obj.ReferenceEquals(doc.Root, null) then
            Error "document has no root element"
        else
            let body =
                doc.Root.DescendantsAndSelf()
                |> Seq.tryFind (fun e -> e.Name.LocalName = "CstmrCdtTrfInitn")
            match body with
            | None -> Error "missing CstmrCdtTrfInitn element"
            | Some cstmr ->
                match firstChild "GrpHdr" cstmr with
                | None -> Error "missing GrpHdr element"
                | Some header ->
                    let msgId = defaultArg (childValue "MsgId" header) ""
                    let nbOfTxs = childValue "NbOfTxs" header
                    let ctrlSum = childValue "CtrlSum" header
                    let pmtInfs =
                        cstmr.Elements()
                        |> Seq.filter (fun e -> e.Name.LocalName = "PmtInf")
                        |> Seq.toList
                    let parsedPmt =
                        pmtInfs
                        |> List.map (fun pmt ->
                            let pmtId = defaultArg (childValue "PmtInfId" pmt) ""
                            let execDate =
                                firstDescendant "ReqdExctnDt" pmt
                                |> Option.map (fun e ->
                                    match firstChild "Dt" e with
                                    | Some dt -> dt.Value.Trim()
                                    | None -> e.Value.Trim())
                            let debtorIban = accountIban "DbtrAcct" pmt
                            let txns =
                                pmt.Descendants()
                                |> Seq.filter (fun e -> e.Name.LocalName = "CdtTrfTxInf")
                                |> Seq.toList
                                |> List.map (fun tx ->
                                    let endToEnd = defaultArg (descValue "EndToEndId" tx) ""
                                    let amountElement = firstDescendant "InstdAmt" tx
                                    let amountText =
                                        match amountElement with
                                        | Some e -> e.Value.Trim()
                                        | None -> ""
                                    let currency =
                                        match amountElement with
                                        | Some e ->
                                            e.Attributes()
                                            |> Seq.tryFind (fun a -> a.Name.LocalName = "Ccy")
                                            |> Option.map (fun a -> a.Value.Trim())
                                            |> Option.defaultValue ""
                                        | None -> ""
                                    let creditorIban = accountIban "CdtrAcct" tx
                                    let bic =
                                        match descValue "BICFI" tx with
                                        | Some value -> Some value
                                        | None -> descValue "BIC" tx
                                    { PmtInfId = pmtId
                                      EndToEndId = endToEnd
                                      AmountText = amountText
                                      Currency = currency
                                      DebtorIban = debtorIban
                                      CreditorIban = creditorIban
                                      Bic = bic })
                            pmtId, execDate, txns)
                    let paymentDates = parsedPmt |> List.map (fun (id, dateOpt, _) -> (id, dateOpt))
                    let transactions = parsedPmt |> List.collect (fun (_, _, ts) -> ts)
                    Ok
                        { MsgId = msgId
                          NbOfTxsText = nbOfTxs
                          CtrlSumText = ctrlSum
                          PaymentDates = paymentDates
                          Transactions = transactions }
    with ex ->
        Error ("malformed XML: " + ex.Message)

let private ibanLengths : Map<string, int> =
    Map.ofList
        [ "AD", 24
          "AT", 20
          "BE", 16
          "BG", 22
          "CH", 21
          "CY", 28
          "CZ", 24
          "DE", 22
          "DK", 18
          "EE", 20
          "ES", 24
          "FI", 18
          "FR", 27
          "GB", 22
          "GI", 23
          "GR", 27
          "HR", 21
          "HU", 28
          "IE", 22
          "IS", 26
          "IT", 27
          "LI", 21
          "LT", 20
          "LU", 20
          "LV", 21
          "MC", 27
          "MT", 31
          "NL", 18
          "NO", 15
          "PL", 28
          "PT", 25
          "RO", 24
          "SE", 24
          "SI", 19
          "SK", 24
          "SM", 27
          "XK", 20 ]

let validateIban (raw: string) : Result<string, string> =
    let iban = raw.Trim().Replace(" ", "").Replace("-", "").ToUpperInvariant()
    if iban.Length < 15 || iban.Length > 34 then
        Error "IBAN length must be 15-34 characters"
    elif not (Regex.IsMatch(iban, "^[A-Z]{2}[0-9]{2}[A-Z0-9]+$")) then
        Error "IBAN has invalid characters or structure"
    else
        let country = iban.Substring(0, 2)
        match Map.tryFind country ibanLengths with
        | None -> Error ("unsupported IBAN country code " + country)
        | Some expected when expected <> iban.Length ->
            Error (sprintf "IBAN for %s must be %d characters, got %d" country expected iban.Length)
        | Some _ ->
            let rearranged = iban.Substring(4) + iban.Substring(0, 4)
            let mutable remainder = 0
            for ch in rearranged do
                if ch >= '0' && ch <= '9' then
                    remainder <- (remainder * 10 + (int ch - int '0')) % 97
                else
                    let value = int ch - int 'A' + 10
                    remainder <- (remainder * 100 + value) % 97
            if remainder <> 1 then Error "IBAN mod-97 checksum failed" else Ok iban

let validateBic (raw: string) : Result<string, string> =
    let bic = raw.Trim().ToUpperInvariant()
    if Regex.IsMatch(bic, "^[A-Z]{6}[A-Z0-9]{2}([A-Z0-9]{3})?$") then Ok bic
    else Error ("invalid BIC: " + raw)

let tryDecimal (raw: string) : decimal option =
    match Decimal.TryParse(raw.Trim(), NumberStyles.AllowLeadingSign ||| NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture) with
    | true, value -> Some value
    | _ -> None

let isValidCurrency (currency: string) : bool =
    Regex.IsMatch(currency, "^[A-Z]{3}$")

let auditMessage (msg: RawMessage) : Finding list =
    let findings = ResizeArray<Finding>()
    let add severity code context message =
        findings.Add({ Severity = severity; Code = code; Context = context; Message = message })
    if String.IsNullOrWhiteSpace msg.MsgId then
        add Error "MISSING_MSGID" "GrpHdr" "MsgId is required"
    let txCount = List.length msg.Transactions
    if txCount = 0 then
        add Error "NO_TRANSACTIONS" "CstmrCdtTrfInitn" "message contains no CdtTrfTxInf transactions"
    match msg.NbOfTxsText with
    | None | Some "" -> add Error "MISSING_NB_OF_TXS" "GrpHdr" "NbOfTxs is required"
    | Some text ->
        match Int32.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture) with
        | true, n ->
            if n <> txCount then
                add Error "NB_OF_TXS_MISMATCH" "GrpHdr" (sprintf "NbOfTxs is %d but file contains %d transaction(s)" n txCount)
        | _ -> add Error "INVALID_NB_OF_TXS" "GrpHdr" ("NbOfTxs is not an integer: " + text)
    let validPositiveSum =
        msg.Transactions
        |> List.choose (fun txn ->
            if String.IsNullOrWhiteSpace txn.AmountText then None
            else
                match tryDecimal txn.AmountText with
                | Some value when value > 0m -> Some value
                | _ -> None)
        |> List.fold (+) 0m
    match msg.CtrlSumText with
    | None | Some "" -> add Error "MISSING_CTRL_SUM" "GrpHdr" "CtrlSum is required"
    | Some text ->
        match tryDecimal text with
        | None -> add Error "INVALID_CTRL_SUM" "GrpHdr" ("CtrlSum is not a decimal: " + text)
        | Some declared ->
            if declared <> validPositiveSum then
                add Error "CTRL_SUM_MISMATCH" "GrpHdr" (sprintf "CtrlSum is %M but valid transaction amounts total %M" declared validPositiveSum)
    for (pmtId, dateOpt) in msg.PaymentDates do
        let ctx = if String.IsNullOrWhiteSpace pmtId then "PmtInf" else "PmtInf " + pmtId
        match dateOpt with
        | None -> add Error "MISSING_EXECUTION_DATE" ctx "ReqdExctnDt is required"
        | Some dateText ->
            match DateTime.TryParseExact(dateText, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None) with
            | true, _ -> ()
            | _ -> add Error "INVALID_EXECUTION_DATE" ctx ("ReqdExctnDt must be YYYY-MM-DD: " + dateText)
    let mutable seenE2E = Map.empty<string, int>
    msg.Transactions |> List.iteri (fun index txn ->
        let ctx = sprintf "txn[%d] PmtInf=%s E2E=%s" (index + 1) txn.PmtInfId txn.EndToEndId
        if String.IsNullOrWhiteSpace txn.PmtInfId then
            add Error "MISSING_PMT_INF_ID" ctx "PmtInfId is required"
        if String.IsNullOrWhiteSpace txn.EndToEndId then
            add Error "MISSING_E2E_ID" ctx "EndToEndId is required"
        else
            match Map.tryFind txn.EndToEndId seenE2E with
            | Some firstIndex ->
                add Error "DUPLICATE_E2E_ID" ctx (sprintf "EndToEndId %s duplicates txn[%d]" txn.EndToEndId (firstIndex + 1))
            | None -> seenE2E <- Map.add txn.EndToEndId index seenE2E
        let amountOpt = if String.IsNullOrWhiteSpace txn.AmountText then None else tryDecimal txn.AmountText
        match amountOpt with
        | None -> add Error "INVALID_AMOUNT" ctx ("InstdAmt is missing or not a decimal: " + txn.AmountText)
        | Some value ->
            if value <= 0m then
                add Error "NON_POSITIVE_AMOUNT" ctx (sprintf "InstdAmt must be positive, got %M" value)
            elif Decimal.Round(value, 2) <> value then
                add Error "AMOUNT_SCALE" ctx (sprintf "InstdAmt has more than 2 decimal places: %M" value)
        if not (isValidCurrency txn.Currency) then
            add Error "INVALID_CURRENCY" ctx ("InstdAmt Ccy must be a 3-letter code: " + txn.Currency)
        match validateIban txn.DebtorIban with
        | Ok _ -> ()
        | Error err -> add Error "INVALID_DEBTOR_IBAN" ctx err
        match validateIban txn.CreditorIban with
        | Ok _ -> ()
        | Error err -> add Error "INVALID_CREDITOR_IBAN" ctx err
        match txn.Bic with
        | None -> ()
        | Some bicText when String.IsNullOrWhiteSpace bicText -> ()
        | Some bicText ->
            match validateBic bicText with
            | Ok _ -> ()
            | Error err -> add Error "INVALID_BIC" ctx err)
    let currencies =
        msg.Transactions
        |> List.map (fun txn -> txn.Currency)
        |> List.filter (fun c -> not (String.IsNullOrWhiteSpace c))
        |> List.distinct
    if currencies.Length > 1 then
        add Warning "MULTI_CURRENCY" "CstmrCdtTrfInitn" ("multiple currencies present: " + String.Join(", ", currencies))
    findings |> Seq.toList

let auditXml (xml: string) : Result<Finding list, string> =
    match parseMessage xml with
    | Error err -> Error err
    | Ok msg -> Ok (auditMessage msg)

let auditFile (path: string) : Result<Finding list, string> =
    try
        let xml = IO.File.ReadAllText(path)
        auditXml xml
    with ex ->
        Error ("cannot read " + path + ": " + ex.Message)

let severityName (severity: Severity) : string =
    match severity with
    | Error -> "ERROR"
    | Warning -> "WARNING"

let formatFinding (source: string) (finding: Finding) : string =
    sprintf "%s: %s %s [%s] %s" source (severityName finding.Severity) finding.Code finding.Context finding.Message

let countFindings (findings: Finding list) : int * int =
    let errors = findings |> List.filter (fun f -> f.Severity = Error) |> List.length
    errors, findings.Length - errors

let shouldFail (strict: bool) (findings: Finding list) : bool =
    let errors, warnings = countFindings findings
    errors > 0 || (strict && warnings > 0)

let renderText (source: string) (findings: Finding list) : string =
    let errors, warnings = countFindings findings
    let lines = findings |> List.map (formatFinding source)
    String.Join(Environment.NewLine, lines @ [ sprintf "%s: Summary: %d error(s), %d warning(s)" source errors warnings ]) + Environment.NewLine

let escapeJson (value: string) : string =
    let sb = StringBuilder()
    sb.Append('"') |> ignore
    for ch in value do
        match ch with
        | '"' -> sb.Append("\\\"") |> ignore
        | '\\' -> sb.Append("\\\\") |> ignore
        | '\n' -> sb.Append("\\n") |> ignore
        | '\r' -> sb.Append("\\r") |> ignore
        | '\t' -> sb.Append("\\t") |> ignore
        | c when int c < 32 ->
            sb.Append("\\u") |> ignore
            sb.Append((int c).ToString("x4")) |> ignore
        | c -> sb.Append(c) |> ignore
    sb.Append('"') |> ignore
    sb.ToString()

let private encodeFinding (finding: Finding) : string =
    sprintf "{\"severity\":%s,\"code\":%s,\"context\":%s,\"message\":%s}"
        (escapeJson (severityName finding.Severity))
        (escapeJson finding.Code)
        (escapeJson finding.Context)
        (escapeJson finding.Message)

let renderJsonReport (files: (string * Finding list) list) : string =
    let allFindings = files |> List.collect snd
    let errors, warnings = countFindings allFindings
    let encodeFile (source, findings) =
        let items = findings |> List.map encodeFinding
        sprintf "{\"file\":%s,\"findings\":[%s]}" (escapeJson source) (String.Join(",", items))
    let encodedFiles = files |> List.map encodeFile
    sprintf "{\"ok\":%s,\"errors\":%d,\"warnings\":%d,\"files\":[%s]}"
        (if errors = 0 then "true" else "false") errors warnings (String.Join(",", encodedFiles))
