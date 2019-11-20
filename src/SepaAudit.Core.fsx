module SepaAudit

open System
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
