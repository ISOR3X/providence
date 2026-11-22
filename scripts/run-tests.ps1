<#
.SYNOPSIS
    Builds Providence, runs the in-game tests unattended and prints the result. Exits 0 when all passed.
.PARAMETER Filter
    Only the suites or tests with this text in their name (persistence, placement, explorer, or part of a test name).
.PARAMETER Save
    The save to load; the tests need a map with colonists, animals and items. Spaces are fine.
.PARAMETER TimeoutSeconds
    Kills the game if it has not finished by then.
.PARAMETER NoBuild
    Skips the build, to run what is already deployed.
#>
param(
    [string]$Filter = "",
    [string]$Save = "New Arrivals2",
    [int]$TimeoutSeconds = 300,
    [switch]$NoBuild
)

$repo = Split-Path $PSScriptRoot -Parent
$mods = if ($env:RIMWORLD_MODS_PATH) { $env:RIMWORLD_MODS_PATH } else { "C:\Program Files (x86)\Steam\steamapps\common\RimWorld\Mods" }
$exe = Join-Path (Split-Path $mods -Parent) "RimWorld.exe"
$result = Join-Path $env:USERPROFILE "AppData\LocalLow\Ludeon Studios\RimWorld by Ludeon Studios\ProvidenceTests.txt"

if (-not $NoBuild) {
    $env:SkipVoidNative = "true"
    dotnet build (Join-Path $repo "src\Providence\Providence.csproj") -c Release --nologo -v q
    if ($LASTEXITCODE -ne 0) { Write-Error "Build failed."; exit 2 }
}

if (Test-Path $result) { Remove-Item $result }

# -NoWindow fires the GUI events the tests step from; -Headless fires none. The save name's space needs the inner quotes.
$gameArgs = @("-NoWindow", "-ProvidenceTests", "`"-ProvidenceTestsSave=$Save`"")
if ($Filter) { $gameArgs += "`"-ProvidenceTestsFilter=$Filter`"" }
$game = Start-Process $exe -ArgumentList $gameArgs -PassThru
if (-not $game.WaitForExit($TimeoutSeconds * 1000)) {
    $game.Kill()
    Write-Error "The game did not finish in $TimeoutSeconds s and was killed."
    exit 3
}

if (-not (Test-Path $result)) { Write-Error "The game exited without writing $result."; exit 3 }
$text = Get-Content $result
$text
if ($text -contains "ALL PASSED") { exit 0 } else { exit 1 }
