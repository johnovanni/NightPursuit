<#
.SYNOPSIS
  Readies the phone version's sound: converts every content/sounds/*.wav to
  src/NightPursuit.Web/wwwroot/sounds/<name>.m4a (AAC, 96 kb/s, mono, 44,100 Hz), which every current Safari and
  Chrome can decode; and copies the two music tracks the phone plays (§6.5) to src/NightPursuit.Web/wwwroot/music:
  Midnight_At_The_Embassy.mp3 as theme.mp3 (before the boss) and Cold_Coffee_Standoff.mp3 as boss.mp3 (from the boss's
  appearance). content stays the one source of truth: run this again after changing a WAV or one of the two tracks, and
  commit what it writes (the phone tests check that it matches). A converted file with no WAV left is removed.
.EXAMPLE
  pwsh tools/phone/convert-sounds.ps1
#>
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$from = Join-Path $root 'content\sounds'
$to = Join-Path $root 'src\NightPursuit.Web\wwwroot\sounds'
if (-not (Get-Command ffmpeg -ErrorAction SilentlyContinue)) { throw 'ffmpeg is not on PATH.' }
New-Item -ItemType Directory -Force $to | Out-Null

$wavs = Get-ChildItem $from -Filter *.wav | Sort-Object Name
if ($wavs.Count -eq 0) { throw "No .wav files in $from" }
foreach ($wav in $wavs) {
    $out = Join-Path $to ($wav.BaseName + '.m4a')
    # -map_metadata -1 and the bitexact flags keep the output the same from run to run (no encoder or time tags), so an
    # unchanged WAV gives an unchanged file and git sees no change.
    & ffmpeg -hide_banner -loglevel error -y -i $wav.FullName -map_metadata -1 -fflags +bitexact -flags:a +bitexact `
        -c:a aac -b:a 96k -ac 1 -ar 44100 -movflags +faststart $out
    if ($LASTEXITCODE -ne 0) { throw "ffmpeg could not convert $($wav.Name)" }
}

# A converted file whose WAV is gone would be published for nothing.
$names = $wavs | ForEach-Object { $_.BaseName }
Get-ChildItem $to -Filter *.m4a | Where-Object { $_.BaseName -notin $names } | ForEach-Object {
    Remove-Item $_.FullName
    "Removed $($_.Name) (no WAV)"
}

$m4a = Get-ChildItem $to -Filter *.m4a
$total = ($m4a | Measure-Object Length -Sum).Sum
'{0} files converted; {1:N0} bytes ({2:N2} MB) in {3}' -f $m4a.Count, $total, ($total / 1MB), $to

# The music, copied as it is (git stores the same bytes only once). Linked from the project instead, the tracks were
# published but not served by the development server (D265).
$music = Join-Path $root 'src\NightPursuit.Web\wwwroot\music'
New-Item -ItemType Directory -Force $music | Out-Null
$tracks = [ordered]@{ 'theme.mp3' = 'Midnight_At_The_Embassy.mp3'; 'boss.mp3' = 'Cold_Coffee_Standoff.mp3' }
foreach ($name in $tracks.Keys) {
    Copy-Item (Join-Path $root "content\music\$($tracks[$name])") (Join-Path $music $name) -Force
    "Copied content/music/$($tracks[$name]) to wwwroot/music/$name"
}
