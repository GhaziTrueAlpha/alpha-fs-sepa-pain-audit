#load "SepaAudit.Core.fsx"

open System
open SepaAudit

let usage =
    String.Join(Environment.NewLine, [|
        "sepa-audit - validate SEPA pain.001 payment initiation XML"
        ""
        "Usage: dotnet fsi src/SepaAudit.fsx [--json] [--strict] FILE..."
        ""
        "Options:"
        "  --json      emit a single JSON report with per-file findings"
        "  --strict    treat warnings (for example multi-currency) as failures"
        "  --help      show this help"
        ""
        "Checks: header NbOfTxs/CtrlSum, execution dates, duplicate EndToEndId,"
        "IBAN mod-97 checksums and country lengths, BIC format, currency codes,"
        "positive 2-decimal amounts, and multi-currency messages."
        ""
        "Exit codes: 0 clean, 1 errors or strict warnings, 2 usage or read error"
    |])

type Options =
    { Files: string list
      Json: bool
      Strict: bool
      Help: bool }

let parseArgs (args: string list) : Result<Options, string> =
    let rec loop files json strict help remaining =
        match remaining with
        | [] ->
            if help then Ok { Files = List.rev files; Json = json; Strict = strict; Help = true }
            elif List.isEmpty files then Error "no XML files supplied"
            else Ok { Files = List.rev files; Json = json; Strict = strict; Help = false }
        | "--help" :: rest -> loop files json strict true rest
        | "-h" :: rest -> loop files json strict true rest
        | "--json" :: rest -> loop files true strict help rest
        | "--strict" :: rest -> loop files json true help rest
        | arg :: rest when arg.StartsWith("-") -> Error ("unknown option: " + arg)
        | arg :: rest -> loop (arg :: files) json strict help rest
    loop [] false false false args

let args = fsi.CommandLineArgs |> Array.skip 1 |> List.ofArray

let exitCode =
    match parseArgs args with
    | Error err ->
        eprintfn "error: %s" err
        eprintfn "%s" usage
        2
    | Ok opts when opts.Help ->
        printfn "%s" usage
        0
    | Ok opts ->
        let results = opts.Files |> List.map (fun path -> path, auditFile path)
        let firstError =
            results
            |> List.tryPick (fun (_, result) ->
                match result with
                | Error err -> Some err
                | Ok _ -> None)
        match firstError with
        | Some err ->
            eprintfn "error: %s" err
            2
        | None ->
            let files =
                results
                |> List.choose (fun (path, result) ->
                    match result with
                    | Ok findings -> Some (path, findings)
                    | Error _ -> None)
            let allFindings = files |> List.collect snd
            if opts.Json then
                printfn "%s" (renderJsonReport files)
            else
                for (path, findings) in files do
                    printf "%s" (renderText path findings)
            if shouldFail opts.Strict allFindings then 1 else 0

if exitCode <> 0 then exit exitCode
