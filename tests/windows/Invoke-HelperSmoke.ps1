param(
    [Parameter(Mandatory=$true)][string]$HelperDirectory,
    [Parameter(Mandatory=$true)][string]$FixtureDirectory,
    [Parameter(Mandatory=$true)][string]$ReportDirectory
)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
New-Item -ItemType Directory -Path $ReportDirectory -Force | Out-Null
$helper = Join-Path $HelperDirectory 'LDSDK.Helper.exe'
$state = Join-Path $env:LOCALAPPDATA 'IOFabrik\LDSDK'
$script:cases = New-Object System.Collections.Generic.List[object]

function New-Request([string]$source, [string]$operation = 'exportExplode') {
    $id = [Guid]::NewGuid().ToString('D')
    $work = Join-Path $state ('operations\' + $id)
    New-Item -ItemType Directory -Path $work -Force | Out-Null
    if ($operation -eq 'rebuild') {
        # A rebuild reads only project files that belong to its own operation.
        New-Item -ItemType Directory -Path (Join-Path $work 'input') | Out-Null
        Copy-Item -Recurse -LiteralPath (Join-Path $source 'RSLogix5000Content') -Destination (Join-Path $work 'input')
        $source = Join-Path $work 'input'
    }
    $request = @{protocolVersion=4; operationId=$id; operation=$operation; sourcePath=$source; workDirectory=$work}
    [IO.File]::WriteAllText((Join-Path $work 'request.json'), ($request | ConvertTo-Json))
    return $request
}

function Start-Helper($request, [switch]$WaitForExport) {
    $process = New-Object Diagnostics.Process
    $process.StartInfo.FileName = $helper
    $process.StartInfo.Arguments = '--request "' + (Join-Path $request.workDirectory 'request.json') + '"'
    $process.StartInfo.UseShellExecute = $false
    $process.StartInfo.CreateNoWindow = $true
    $process.StartInfo.RedirectStandardOutput = $true
    $process.StartInfo.RedirectStandardError = $true
    $started = [DateTime]::UtcNow
    if (-not $process.Start()) { throw 'Helper did not start.' }
    $stderr = $process.StandardError.ReadToEndAsync()
    $prefix = ''
    if ($WaitForExport) {
        # The protocol announces export after the private input copy is closed.
        $deadline = [DateTime]::UtcNow.AddSeconds(30)
        do {
            $line = $process.StandardOutput.ReadLineAsync()
            $remaining = $deadline - [DateTime]::UtcNow
            if ($remaining.TotalMilliseconds -le 0 -or -not $line.Wait($remaining) -or $null -eq $line.Result) {
                throw 'Did not observe the export stage.'
            }
            $prefix += $line.Result + [Environment]::NewLine
            $update = $line.Result | ConvertFrom-Json
        } until ($update.stage -eq 'export' -and $update.operationId -eq $request.operationId)
    }
    return @{process=$process; prefix=$prefix; stdout=$process.StandardOutput.ReadToEndAsync(); stderr=$stderr; started=$started; request=$request}
}

function Complete-Helper($run) {
    # A test timeout does not prove SDK cleanup. Leave the helper and its guard
    # intact so a test timeout cannot interrupt unrelated vendor work.
    $minutes = if ($run.request.operation -eq 'rebuild') { 10 } else { 3 }
    if (-not $run.process.WaitForExit($minutes * 60000)) { throw ('Helper test exceeded ' + $minutes + ' minutes; inspect the still-running operation.') }
    $elapsed = ([DateTime]::UtcNow - $run.started).TotalSeconds
    $out = $run.prefix + $run.stdout.Result
    $err = $run.stderr.Result
    $work = $run.request.workDirectory
    [IO.File]::WriteAllText((Join-Path $work 'stdout.log'), $out)
    [IO.File]::WriteAllText((Join-Path $work 'stderr.log'), $err)
    $result = Get-Content -Raw -LiteralPath (Join-Path $work 'result.json') | ConvertFrom-Json
    $stages = @($out -split '[\r\n]+' | Where-Object { $_ } | ForEach-Object { ($_ | ConvertFrom-Json).stage })
    return @{request=$run.request; result=$result; exitCode=$run.process.ExitCode; seconds=$elapsed; stages=$stages}
}

function Require([bool]$condition, [string]$message) { if (-not $condition) { throw $message } }
function Record([string]$name, $run, $extra) {
    $script:cases.Add(@{name=$name; passed=$true; exitCode=$run.exitCode; seconds=$run.seconds; result=$run.result; stages=$run.stages; evidence=$extra})
    Write-Output ($name + ': passed (' + [Math]::Round($run.seconds, 2) + ' seconds)')
}

$failure = $null
try {
    foreach ($sample in @('TemperatureControl.ACD','Equipment_Phase_Sequencer.ACD','Delta_4_axis_PICK_PLACE_with_Orient.ACD')) {
        $source = Join-Path $FixtureDirectory $sample
        $before = (Get-FileHash -Algorithm SHA256 -LiteralPath $source).Hash
        $run = Complete-Helper (Start-Helper (New-Request $source))
        Require ($run.exitCode -eq 0 -and $run.result.success) ('Conversion failed for ' + $sample)
        Require $run.result.sdkCleanupConfirmed 'SDK cleanup was not confirmed.'
        Require ($run.result.manifest.signature.algorithm -eq 'Ed25519') 'Signed generation record is missing.'
        Require ($run.result.manifest.source.path -eq '') 'Helper recorded a source locator.'
        Require ($run.result.manifest.source.sha256 -eq $before) 'Provenance does not identify the exported source.'
        Require ($run.result.manifest.source.sizeBytes -eq (Get-Item -LiteralPath $source).Length) 'Wrong source size.'
        Require (@($run.result.manifest.files).Count -eq @(Get-ChildItem $run.result.outputRoot -File -Recurse).Count) 'Incomplete output inventory.'
        foreach ($file in $run.result.manifest.files) {
            $generated = Join-Path $run.result.outputRoot $file.path
            Require ((Get-FileHash -Algorithm SHA256 -LiteralPath $generated).Hash -eq $file.sha256) ('Wrong output hash: ' + $file.path)
            Require ((Get-Item -LiteralPath $generated).Length -eq $file.sizeBytes) ('Wrong output size: ' + $file.path)
        }
        Require ($before -eq (Get-FileHash -Algorithm SHA256 -LiteralPath $source).Hash) 'Original source changed.'
        Require (-not (Test-Path (Join-Path $run.request.workDirectory 'input.ACD'))) 'Temporary ACD remained after success.'
        Require (-not (Test-Path (Join-Path $run.request.workDirectory 'export.L5X'))) 'Temporary L5X remained after success.'
        $content = Join-Path $run.result.outputRoot 'RSLogix5000Content'
        Require (Test-Path (Join-Path $content 'RSLogix5000Content.xml')) 'Root document is missing.'
        Require (Test-Path (Join-Path $content 'export-options.yaml')) 'Options are missing.'
        $root = [xml](Get-Content -Raw (Join-Path $content 'RSLogix5000Content.xml'))
        Record ('sample-' + $sample) $run @{sourcePreserved=$true; sourceSHA256=$before; softwareRevision=$root.RSLogix5000Content.SoftwareRevision; fileCount=@(Get-ChildItem $content -File -Recurse).Count}

        # Build a new ACD from that preview and compare it with the same files.
        $rebuild = Complete-Helper (Start-Helper (New-Request $run.result.outputRoot 'rebuild'))
        Require ($rebuild.exitCode -eq 0 -and $rebuild.result.success) ('Rebuild failed for ' + $sample + ': ' + $rebuild.result.failureCode)
        Require $rebuild.result.sdkCleanupConfirmed 'SDK cleanup was not confirmed after the rebuild.'
        Require (($rebuild.stages -join ',') -eq 'reconstruct,build,export,explode') 'Unexpected rebuild stages.'
        $acd = Join-Path $rebuild.request.workDirectory 'rebuilt.ACD'
        Require ($rebuild.result.manifest.source.sha256 -eq (Get-FileHash -Algorithm SHA256 -LiteralPath $acd).Hash) 'The signed preview does not identify the new ACD.'
        Require (-not (Test-Path (Join-Path $rebuild.request.workDirectory 'rebuilt.L5X'))) 'Temporary L5X remained after the rebuild.'
        Record ('rebuild-' + $sample) $rebuild @{unchecked=@($rebuild.result.unchecked)}
    }

    # Damaged project files must fail before the SDK starts.
    $damaged = New-Request $run.result.outputRoot 'rebuild'
    [IO.File]::WriteAllText((Join-Path $damaged.sourcePath 'RSLogix5000Content\RSLogix5000Content.xml'), '<<<<<<< conflict')
    $run = Complete-Helper (Start-Helper $damaged)
    Require ($run.result.failureCode -eq 'invalidInput') 'Damaged project files were accepted.'
    Require ($run.stages -notcontains 'build') 'Damaged project files reached the SDK.'
    Record 'damaged-input-refusal' $run @{sdkNotStarted=$true}

    # Start a real conversion, change only the test's live source after copying,
    # and send a competing request from a second independent helper process.
    $live = Join-Path $ReportDirectory 'Snapshot.ACD'
    Copy-Item (Join-Path $FixtureDirectory 'TemperatureControl.ACD') $live
    $firstRequest = New-Request $live
    $first = Start-Helper $firstRequest -WaitForExport
    [IO.File]::WriteAllText($live, 'A later Studio save must not replace the request copy.')
    $secondRequest = New-Request (Join-Path $FixtureDirectory 'TemperatureControl.ACD')
    $second = Complete-Helper (Start-Helper $secondRequest)
    Require ($second.result.failureCode -eq 'busy') 'Competing process was not refused as busy.'
    Require (-not (Test-Path (Join-Path $secondRequest.workDirectory 'input.ACD'))) 'Busy request copied its source.'
    Record 'cross-process-busy' $second @{sourceNotCopied=$true}
    $completed = Complete-Helper $first
    Require $completed.result.success 'Source change invalidated conversion from the copied input.'
    Require ($completed.result.manifest.source.sha256 -eq (Get-FileHash -Algorithm SHA256 -LiteralPath (Join-Path $FixtureDirectory 'TemperatureControl.ACD')).Hash) 'Provenance followed the later live source.'
    Record 'source-changed-after-copy' $completed @{completedFromCopy=$true}

    # A Windows junction must be refused before SDK use.
    $junction = Join-Path $ReportDirectory 'junction'
    New-Item -ItemType Junction -Path $junction -Target $FixtureDirectory | Out-Null
    try {
        $run = Complete-Helper (Start-Helper (New-Request (Join-Path $junction 'TemperatureControl.ACD')))
        Require ($run.result.failureCode -eq 'unsafePath') 'Junction source was accepted.'
        Require (-not (Test-Path (Join-Path $run.request.workDirectory 'input.ACD'))) 'Junction request copied its source.'
        Record 'windows-junction-refusal' $run @{sourceNotCopied=$true}
    } finally { [IO.Directory]::Delete($junction) }

    # Studio may keep a writable handle open between saves while allowing
    # shared readers. That idle handle must not prevent private capture.
    $shared = Join-Path $ReportDirectory 'StudioOpen.ACD'
    Copy-Item (Join-Path $FixtureDirectory 'TemperatureControl.ACD') $shared
    $sharedHash = (Get-FileHash -Algorithm SHA256 -LiteralPath $shared).Hash
    $writer = [IO.File]::Open($shared, [IO.FileMode]::Open, [IO.FileAccess]::ReadWrite,
        ([IO.FileShare]::ReadWrite -bor [IO.FileShare]::Delete))
    try {
        $run = Complete-Helper (Start-Helper (New-Request $shared))
        Require ($run.exitCode -eq 0 -and $run.result.success) 'An idle Studio writer prevented source capture.'
        Require $run.result.sdkCleanupConfirmed 'SDK cleanup was not confirmed for shared capture.'
        Require ($run.result.manifest.source.sha256 -eq $sharedHash) 'Shared capture provenance does not match the source.'
        Record 'studio-open-shared-read-capture' $run @{sourceSHA256=$sharedHash; writerHeldOpen=$true}
    } finally { $writer.Dispose() }
    Require ((Get-FileHash -Algorithm SHA256 -LiteralPath $shared).Hash -eq $sharedHash) 'Shared capture changed the source.'

    # A locked source must fail before export.
    $locked = Join-Path $ReportDirectory 'Locked.ACD'
    Copy-Item (Join-Path $FixtureDirectory 'TemperatureControl.ACD') $locked
    $handle = [IO.File]::Open($locked, 'Open', 'ReadWrite', 'None')
    try {
        $run = Complete-Helper (Start-Helper (New-Request $locked))
        Require ($run.result.failureCode -eq 'copyFailed') 'Locked source did not report a copy failure.'
        Require ($run.stages -notcontains 'export') 'A locked source reached the SDK export stage.'
        Record 'locked-source-copy-failure' $run @{sdkNotStarted=$true}
    } finally { $handle.Dispose() }

} catch { $failure = $_.Exception.Message }

$manifest = @(Get-ChildItem -LiteralPath $HelperDirectory -File -Recurse | ForEach-Object {
    @{path=$_.FullName.Substring($HelperDirectory.TrimEnd('\').Length + 1); bytes=$_.Length; sha256=(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash}
})
$report = @{passed=($null -eq $failure); failure=$failure; testedAtUtc=[DateTime]::UtcNow.ToString('o'); cases=@($script:cases.ToArray()); payload=$manifest; runtime=@(& dotnet --list-runtimes)}
[IO.File]::WriteAllText((Join-Path $ReportDirectory 'helper-smoke.json'), ($report | ConvertTo-Json -Depth 12))
if ($failure) { throw $failure }
