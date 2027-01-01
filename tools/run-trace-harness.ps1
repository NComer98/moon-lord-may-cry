[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$Scenario,

    [ValidateSet("vanilla", "modded")]
    [string]$Mode,

    [string]$OutputCsv,

    [switch]$ColdWorld,

    [int]$TimeoutSeconds = 180,

    [int]$Port = 7788
)

$ErrorActionPreference = "Stop"

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$scenarioPath = (Resolve-Path $Scenario).Path
$scenarioObj = Get-Content -Raw $scenarioPath | ConvertFrom-Json

if ([string]::IsNullOrWhiteSpace($Mode)) {
    if (-not [string]::IsNullOrWhiteSpace($scenarioObj.captureMode)) {
        $Mode = $scenarioObj.captureMode
    } else {
        $Mode = "vanilla"
    }
}

if ([string]::IsNullOrWhiteSpace($OutputCsv)) {
    if (-not [string]::IsNullOrWhiteSpace($scenarioObj.outputCsvPath)) {
        if ([System.IO.Path]::IsPathRooted($scenarioObj.outputCsvPath)) {
            $OutputCsv = $scenarioObj.outputCsvPath
        } else {
            $OutputCsv = Join-Path $repoRoot $scenarioObj.outputCsvPath
        }
    } else {
        $OutputCsv = Join-Path $repoRoot "tests\fixtures\traces\$($scenarioObj.name).csv"
    }
} elseif (-not [System.IO.Path]::IsPathRooted($OutputCsv)) {
    $OutputCsv = Join-Path $repoRoot $OutputCsv
}

# Resolve tModLoader directory dynamically without hardcoding user-specific paths.
$tmlDir = $env:TML_STEAM_PATH
$dotnetExe = $null
$localPropsPath = Join-Path $repoRoot "src\tModLoader.local.props"
if (Test-Path $localPropsPath) {
    [xml]$localProps = Get-Content $localPropsPath
    $propsNode = $localProps.Project.PropertyGroup | Select-Object -First 1
    if ([string]::IsNullOrWhiteSpace($tmlDir) -and $propsNode.tMLSteamPath) {
        $tmlDir = $propsNode.tMLSteamPath
    }
    if ($propsNode.DotNetExecutable) {
        $dotnetExe = $propsNode.DotNetExecutable
    }
}

if ([string]::IsNullOrWhiteSpace($tmlDir)) {
    $tmlDir = "C:\Program Files (x86)\Steam\steamapps\common\tModLoader"
}
$tmlDir = $tmlDir.TrimEnd('\', '/')
$tmlDll = Join-Path $tmlDir "tModLoader.dll"
if (-not (Test-Path $tmlDll)) {
    throw "tModLoader.dll not found at '$tmlDll'. Set TML_STEAM_PATH or configure src/tModLoader.local.props."
}

# Resolve SDK dotnet (for `dotnet build`) and runtime dotnet (for `tModLoader.dll`).
# tModLoader ships Microsoft.NETCore.App 8.0.0 under <tMLDir>\dotnet\dotnet.exe.
$bundledDotnet = Join-Path $tmlDir "dotnet\dotnet.exe"
$systemDotnet = Join-Path $env:ProgramFiles "dotnet\dotnet.exe"

if ([string]::IsNullOrWhiteSpace($dotnetExe)) {
    if (Test-Path $systemDotnet) {
        $dotnetExe = $systemDotnet
    } else {
        $dotnetExe = "dotnet"
    }
}

if (Test-Path $bundledDotnet) {
    $tmlRuntimeExe = $bundledDotnet
    $rollForwardPolicy = "Disable"
} else {
    $tmlRuntimeExe = $dotnetExe
    $rollForwardPolicy = "LatestPatch"
}

# Read tML's define constant from tMLMod.targets so packaging stays aligned across tML updates.
$defineConstants = "JETBRAINS_ANNOTATIONS"
$tmlTargetsPath = Join-Path $tmlDir "tMLMod.targets"
if (Test-Path $tmlTargetsPath) {
    $match = Select-String -Path $tmlTargetsPath -Pattern '\$\(DefineConstants\);(TML_[^<"]+)' | Select-Object -First 1
    if ($match) {
        $defineConstants = "$($match.Matches[0].Groups[1].Value);$defineConstants"
    }
}

# Prepare isolated save directory under gitignored .local/trace-save/.
$traceSaveDir = Join-Path $repoRoot ".local\trace-save"
$modsDir = Join-Path $traceSaveDir "Mods"
$worldsDir = Join-Path $traceSaveDir "Worlds"
$worldPath = Join-Path $worldsDir "MLMCTrace.wld"

New-Item -ItemType Directory -Force -Path $modsDir, $worldsDir | Out-Null

if ($ColdWorld -and (Test-Path $worldPath)) {
    Remove-Item -Force $worldPath
    $twldPath = [System.IO.Path]::ChangeExtension($worldPath, ".twld")
    if (Test-Path $twldPath) { Remove-Item -Force $twldPath }
    $bakPath = "$worldPath.bak"
    if (Test-Path $bakPath) { Remove-Item -Force $bakPath }
}

$outputDir = Split-Path -Parent $OutputCsv
if (-not [string]::IsNullOrWhiteSpace($outputDir)) {
    New-Item -ItemType Directory -Force -Path $outputDir | Out-Null
}

function Build-ModIntoIsolatedSave {
    param(
        [string]$ProjectDir,
        [string]$CsprojPath,
        [string]$AssemblyName
    )

    Write-Host "[run-trace-harness] Compiling $AssemblyName (BuildMod=false)..."
    & $dotnetExe build $CsprojPath -c Release -p:BuildMod=false --nologo
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet build failed for $AssemblyName (exit $LASTEXITCODE)."
    }

    $dllPath = Join-Path $ProjectDir "bin\Release\net8.0\$AssemblyName.dll"
    if (-not (Test-Path $dllPath)) {
        throw "Expected compiled DLL not found: $dllPath"
    }

    Write-Host "[run-trace-harness] Packaging $AssemblyName.tmod into isolated save directory..."
    Push-Location $tmlDir
    try {
        $env:DOTNET_ROLL_FORWARD = $rollForwardPolicy
        & $tmlRuntimeExe $tmlDll -server -build $ProjectDir -eac $dllPath -define $defineConstants -unsafe false -tmlsavedirectory $traceSaveDir
        if ($LASTEXITCODE -ne 0) {
            throw "tModLoader -build failed for $AssemblyName (exit $LASTEXITCODE)."
        }
    } finally {
        Pop-Location
    }

    $tmodPath = Join-Path $modsDir "$AssemblyName.tmod"
    if (-not (Test-Path $tmodPath)) {
        throw "Expected packaged mod not found in isolated Mods dir: $tmodPath"
    }
}

$harnessDir = Join-Path $repoRoot "tools\MoonLordMayCryTraceHarness"
$harnessCsproj = Join-Path $harnessDir "MoonLordMayCryTraceHarness.csproj"
Build-ModIntoIsolatedSave -ProjectDir $harnessDir -CsprojPath $harnessCsproj -AssemblyName "MoonLordMayCryTraceHarness"

$enabledMods = @("MoonLordMayCryTraceHarness")
if ($Mode -eq "modded") {
    $mainModDir = Join-Path $repoRoot "src\MoonLordMayCry"
    $mainModCsproj = Join-Path $mainModDir "MoonLordMayCry.csproj"
    Build-ModIntoIsolatedSave -ProjectDir $mainModDir -CsprojPath $mainModCsproj -AssemblyName "MoonLordMayCry"
    $enabledMods = @("MoonLordMayCry", "MoonLordMayCryTraceHarness")
}

$enabledJsonPath = Join-Path $modsDir "enabled.json"
# Force a JSON array even for a single element (PowerShell 5.1 unrolls 1-item pipelines in ConvertTo-Json).
$enabledJson = "[" + (($enabledMods | ForEach-Object { ConvertTo-Json -InputObject $_ -Compress }) -join ",") + "]"
[System.IO.File]::WriteAllText($enabledJsonPath, $enabledJson, (New-Object System.Text.UTF8Encoding($false)))

$worldExists = Test-Path $worldPath
Write-Host "[run-trace-harness] Running headless server (mode=$Mode, worldCached=$worldExists, timeout=${TimeoutSeconds}s)..."
Write-Host "[run-trace-harness] Scenario: $scenarioPath"
Write-Host "[run-trace-harness] Output:   $OutputCsv"

$stdoutFile = Join-Path $traceSaveDir "last-server-stdout.log"
$stderrFile = Join-Path $traceSaveDir "last-server-stderr.log"
if (Test-Path $stdoutFile) { Remove-Item -Force $stdoutFile }
if (Test-Path $stderrFile) { Remove-Item -Force $stderrFile }

$argList = @(
    "`"$tmlDll`"",
    "-server",
    "-nosteam",
    "-tmlsavedirectory", "`"$traceSaveDir`"",
    "-world", "`"$worldPath`"",
    "-autocreate", "1",
    "-worldname", "MLMCTrace",
    "-seed", "12345",
    "-noupnp",
    "-port", "$Port",
    "-maxplayers", "1",
    "-autoshutdown"
)

$env:DOTNET_ROLL_FORWARD = $rollForwardPolicy
$env:MLMC_SCENARIO = $scenarioPath
$env:MLMC_OUTPUT_CSV = $OutputCsv

$sw = [System.Diagnostics.Stopwatch]::StartNew()
$proc = Start-Process -FilePath $tmlRuntimeExe `
    -ArgumentList $argList `
    -WorkingDirectory $tmlDir `
    -RedirectStandardOutput $stdoutFile `
    -RedirectStandardError $stderrFile `
    -PassThru `
    -NoNewWindow

$finished = $proc.WaitForExit($TimeoutSeconds * 1000)
if ($finished) {
    # Parameterless WaitForExit() flushes redirected streams and ensures ExitCode is populated on Windows PS 5.1.
    $proc.WaitForExit()
    $proc.Refresh()
}
$sw.Stop()

if (-not $finished) {
    try { $proc.Kill() } catch {}
    Write-Host "[run-trace-harness] Server STDOUT tail:"
    if (Test-Path $stdoutFile) { Get-Content $stdoutFile -Tail 40 }
    throw "tModLoader headless server timed out after $TimeoutSeconds seconds."
}

$stdoutText = if (Test-Path $stdoutFile) { Get-Content -Raw $stdoutFile } else { "" }
$stderrText = if (Test-Path $stderrFile) { Get-Content -Raw $stderrFile } else { "" }

$traceLines = ($stdoutText -split "`r?`n") | Where-Object { $_.Contains("[MLMC-TRACE]") }
foreach ($line in $traceLines) {
    Write-Host $line
}

$exitCode = $proc.ExitCode
if ($null -ne $exitCode -and $exitCode -ne 0) {
    Write-Host "[run-trace-harness] Server STDERR:"
    Write-Host $stderrText
    throw "tModLoader server exited with non-zero code $exitCode."
}

if ($stdoutText.Contains("[MLMC-TRACE] ERROR:")) {
    throw "TraceHarness reported an error during execution. See $stdoutFile"
}

if (-not (Test-Path $OutputCsv)) {
    Write-Host "[run-trace-harness] Server STDOUT tail:"
    ($stdoutText -split "`r?`n") | Select-Object -Last 40 | ForEach-Object { Write-Host $_ }
    throw "Expected output CSV was not generated: $OutputCsv"
}

$worldLabel = if ($worldExists) { "warm" } else { "cold" }
Write-Host ("[run-trace-harness] DONE ({0}, {1}) in {2:F2} s -> {3}" -f $Mode, $worldLabel, $sw.Elapsed.TotalSeconds, $OutputCsv)
