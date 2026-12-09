<#
.SYNOPSIS
  Renders the Windows game's baseline pictures and timings (3 exe launches), then writes hashes.txt.
.EXAMPLE
  pwsh tools/phone/baseline.ps1 -Out snapshots/phone-baseline
#>
param([Parameter(Mandatory)][string]$Out)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$exe = Join-Path $root 'src\NightPursuit.App\bin\Release\net10.0-windows\NightPursuit.exe'
if (-not (Test-Path $exe)) { throw "Build Release first: dotnet build NightPursuit.slnx -c Release ($exe is missing)" }
if (-not [System.IO.Path]::IsPathRooted($Out)) { $Out = Join-Path (Get-Location).Path $Out }
New-Item -ItemType Directory -Force $Out | Out-Null
# Start clean, so pictures or logs left from an earlier run never get into hashes.txt.
Get-ChildItem $Out -File | Where-Object { $_.Extension -in ".png", ".log", ".txt" } | Remove-Item

$scenes = 'default,close-cars,offroad,uphill,wreck,arsenal,strike,enemies,boss,boss-mirror,missile-warning,weapons-hud,boss-lock,help,traffic,police,roadblock,busted,sound-off,no-sound,finale-spinoff,finale-roll,finale-flip,escape,reversing'
$screens = 'title,settings,pause,quit,briefing,briefing-all,controls,complete,complete-extra,mission-failed,gameover,ended,finished,initials,highscores'

function Invoke-Launch([string[]]$ArgList) {
    $p = Start-Process -FilePath $exe -ArgumentList $ArgList -Wait -PassThru
    if ($p.ExitCode -ne 0) { throw "NightPursuit.exe $($ArgList -join ' ') exited with $($p.ExitCode); see the .log files in $Out" }
}

# Launch 1: every scene at three sizes and two text sizes; windshield damage -1 (the run's own), 0 and 80 (every
# non-finale scene, a superset of "0,80 on default"); the finale scenes on both sides.
Invoke-Launch @('--snapshot', (Join-Path $Out 'scene.png'), '--scene', $scenes, '--size', '1280x720,1920x1080,800x450',
    '--text-size', 'normal,largest', '--damage', '-1,0,80', '--finale-side', 'left,right')
# Launch 2: every screen at 1280x720.
Invoke-Launch @('--snapshot', (Join-Path $Out 'screen.png'), '--screen', $screens, '--size', '1280x720')
# Launch 3: timings.
Invoke-Launch @('--perf', (Join-Path $Out 'perf.txt'))

$png = Get-ChildItem $Out -Filter *.png | Sort-Object { $_.Name } -CaseSensitive -Culture ''
$lines = foreach ($f in $png) { '{0}  {1}' -f (Get-FileHash $f.FullName -Algorithm SHA256).Hash.ToLowerInvariant(), $f.Name }
[System.IO.File]::WriteAllLines((Join-Path $Out 'hashes.txt'), [string[]]$lines)
"$($png.Count) PNGs; hashes in $(Join-Path $Out 'hashes.txt')"
$logs = Get-ChildItem $Out -Filter *.log -ErrorAction SilentlyContinue
if ($logs) { "Log files (check for errors): " + ($logs.Name -join ', ') }
