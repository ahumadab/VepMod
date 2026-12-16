# Starts instances of a Thunderstore profile's game and waits for each to reach the main menu, a smoke test after a deploy:
#   ./tooling/launch-game.ps1 -Profile VieuxPoulpe [-Instances 2] [-TimeoutSeconds 180] [-GamePath <REPO.exe>]
#   ./tooling/launch-game.ps1 -Close
# Exits non-zero when an instance misses the main menu or VepMod's load line. -Close, run after a launch, stops only the
# processes this script started.
[CmdletBinding(DefaultParameterSetName = "Launch")]
param(
    [Parameter(Mandatory, ParameterSetName = "Launch")]
    [string]$Profile,
    [Parameter(ParameterSetName = "Launch")]
    [ValidateRange(1, 2)]
    [int]$Instances = 1,
    [Parameter(ParameterSetName = "Launch")]
    [int]$TimeoutSeconds = 180,
    [Parameter(ParameterSetName = "Launch")]
    [string]$GamePath = "C:\Program Files (x86)\Steam\steamapps\common\REPO\REPO.exe",
    [Parameter(Mandatory, ParameterSetName = "Close")]
    [switch]$Close
)

$ErrorActionPreference = "Stop"

# One line per started process: its PID and start time, which a later process given the same PID does not share.
$StartedFile = Join-Path $env:TEMP "vepmod-launch-game.pids"

if ($Close) {
    if (-not (Test-Path $StartedFile)) {
        Write-Host "No game instance started by this script"
        exit 0
    }
    foreach ($line in Get-Content $StartedFile) {
        $id, $startTicks = $line -split " "
        $process = Get-Process -Id $id -ErrorAction SilentlyContinue
        if ($process -and $process.StartTime.Ticks -eq [long]$startTicks) {
            Stop-Process -Id $id -Force
            Write-Host "Closed REPO (PID $id)"
        }
    }
    Remove-Item $StartedFile
    exit 0
}

$bepInExDir = "$env:APPDATA\Thunderstore Mod Manager\DataFolder\REPO\profiles\$Profile\BepInEx"
$preloader = "$bepInExDir\core\BepInEx.Preloader.dll"
if (-not (Test-Path $preloader)) {
    Write-Error "No BepInEx preloader in Thunderstore profile '$Profile': $preloader"
    exit 1
}

# BepInEx holds its log open for writing.
function Read-Log([string]$path) {
    $stream = [IO.File]::Open($path, "Open", "Read", "ReadWrite")
    try { (New-Object IO.StreamReader $stream).ReadToEnd() -split "\r?\n" | Where-Object { $_ } }
    finally { $stream.Dispose() }
}

# BepInEx shares its open log for reading only, so opening it for writing fails while a game runs.
function Get-HeldLogs {
    Get-ChildItem $bepInExDir -Filter "LogOutput.log*" | Where-Object {
        try { [IO.File]::Open($_.FullName, "Open", "Write", "ReadWrite").Dispose(); $false } catch { $true }
    } | ForEach-Object FullName
}

# Each instance opens LogOutput.log, or the next LogOutput.log.<n> while another game holds it, so a fixed name would
# read the wrong one: an instance's file is the first one written after its start that no game held at its start.
function Wait-NewLog($process, [datetime]$startedAt, [string[]]$held, [datetime]$deadline) {
    while ((Get-Date) -lt $deadline -and -not $process.HasExited) {
        $log = Get-ChildItem $bepInExDir -Filter "LogOutput.log*" |
            ForEach-Object { $_.Refresh(); $_ } |
            Where-Object { $_.LastWriteTime -ge $startedAt -and $held -notcontains $_.FullName } |
            Select-Object -First 1
        if ($log) { return $log.FullName }
        Start-Sleep -Milliseconds 500
    }
}

$deadline = (Get-Date).AddSeconds($TimeoutSeconds)
$launched = @()
foreach ($n in 1..$Instances) {
    $held = Get-HeldLogs
    $startedAt = Get-Date
    # A shortcut (.lnk) to REPO.exe freezes the game while Unity initialises input (its log stops at
    # "Using Windows.Gaming.Input"), with or without mods: the game is always started as a process.
    $process = Start-Process $GamePath -WorkingDirectory (Split-Path $GamePath) -PassThru `
        -ArgumentList "--doorstop-enabled true --doorstop-target-assembly `"$preloader`""
    Add-Content $StartedFile "$($process.Id) $($process.StartTime.Ticks)"
    $launched += [pscustomobject]@{
        Number = $n
        Process = $process
        StartedAt = $startedAt
        Log = Wait-NewLog $process $startedAt $held $deadline
        MenuAt = $null
    }
}

$mainMenu = "Leave to Main Menu"
$vepModLoaded = "com\.vep\.vepMod v\S+ has loaded!"
while ((Get-Date) -lt $deadline -and ($launched | Where-Object { -not $_.MenuAt -and -not $_.Process.HasExited })) {
    foreach ($instance in $launched | Where-Object { $_.Log -and -not $_.MenuAt }) {
        if ((Read-Log $instance.Log) -match $mainMenu) { $instance.MenuAt = Get-Date }
    }
    Start-Sleep -Seconds 1
}

$failed = $false
foreach ($instance in $launched) {
    $logName = if ($instance.Log) { Split-Path $instance.Log -Leaf } else { "no log" }
    Write-Host "Instance $($instance.Number) (PID $($instance.Process.Id), $logName):"
    $why = if ($instance.Process.HasExited) { "the game exited" } else { "timed out after $TimeoutSeconds s" }
    if (-not $instance.Log) {
        Write-Host "  no BepInEx log: $why" -ForegroundColor Red
        $failed = $true
        continue
    }
    $lines = @(Read-Log $instance.Log)
    $menuIndex = [array]::FindIndex($lines, [Predicate[string]] { param($line) $line -match $mainMenu })
    if ($menuIndex -lt 0) {
        Write-Host "  main menu not reached: $why" -ForegroundColor Red
        Write-Host "  last line: $($lines[-1])"
        $failed = $true
        $menuIndex = $lines.Count
    }
    else {
        $seconds = [int]($instance.MenuAt - $instance.StartedAt).TotalSeconds
        Write-Host "  main menu reached in $seconds s" -ForegroundColor Green
    }
    $beforeMenu = $lines | Select-Object -First $menuIndex
    $loaded = $beforeMenu -match $vepModLoaded
    if (-not $loaded) {
        Write-Host "  VepMod's load line missing" -ForegroundColor Red
        $failed = $true
    }
    # VepMod's loggers write as VepMod and VepMod.<Class>.
    $beforeMenu -match "$vepModLoaded|^\[(Error|Fatal)\s*:\s*(Unity Log|VepMod(\.\w+)?)\]" |
        ForEach-Object { Write-Host "  $_" }
}
exit [int]$failed
