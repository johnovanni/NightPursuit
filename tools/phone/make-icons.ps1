<#
.SYNOPSIS
  Makes the phone version's home-screen icons from the Windows game's icon (§6.7): the 256x256 image of
  src/NightPursuit.App/NightPursuit.ico, scaled with Lanczos to src/NightPursuit.Web/wwwroot/icons/icon-180.png (the
  apple-touch-icon, on black: iPhone fills see-through corners with black anyway and rounds the corners itself),
  icon-192.png and icon-512.png (the manifest's, with the icon's own see-through rounded corners kept). Run it again
  after changing the .ico, and commit what it writes.
.EXAMPLE
  pwsh tools/phone/make-icons.ps1
#>
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$ico = Join-Path $root 'src\NightPursuit.App\NightPursuit.ico'
$to = Join-Path $root 'src\NightPursuit.Web\wwwroot\icons'
if (-not (Get-Command ffmpeg -ErrorAction SilentlyContinue)) { throw 'ffmpeg is not on PATH.' }
if (-not (Get-Command ffprobe -ErrorAction SilentlyContinue)) { throw 'ffprobe is not on PATH.' }
New-Item -ItemType Directory -Force $to | Out-Null

# The .ico holds several images (256, 64, 48, 32, 24, 16); ffmpeg reads each as a stream. Take the 256x256 one by its
# size, not by its place in the file.
$sizes = & ffprobe -v error -select_streams v -show_entries stream=index,width,height -of csv=p=0 $ico
if ($LASTEXITCODE -ne 0) { throw "ffprobe could not read $ico" }
$stream = $sizes | ForEach-Object { $f = $_ -split ','; [pscustomobject]@{ Index = [int]$f[0]; W = [int]$f[1]; H = [int]$f[2] } } |
    Where-Object { $_.W -eq 256 -and $_.H -eq 256 } | Select-Object -First 1
if (-not $stream) { throw "No 256x256 image in $ico" }

function Write-Icon([int]$size, [bool]$onBlack) {
    $out = Join-Path $to "icon-$size.png"
    $scale = "scale=${size}:${size}:flags=lanczos"
    # On black: the icon over a black square of the same size (no see-through pixels left).
    $filter = if ($onBlack) { "color=c=black:s=${size}x${size}[bg];[0:$($stream.Index)]$scale,format=rgba[fg];[bg][fg]overlay=format=auto,format=rgb24" }
              else { "[0:$($stream.Index)]$scale,format=rgba" }
    # -fflags +bitexact and -map_metadata -1 keep the output the same from run to run, so git sees no change.
    & ffmpeg -hide_banner -loglevel error -y -i $ico -filter_complex $filter -frames:v 1 -map_metadata -1 -fflags +bitexact `
        -flags +bitexact $out
    if ($LASTEXITCODE -ne 0) { throw "ffmpeg could not write $out" }
    '{0} ({1:N0} bytes)' -f $out, (Get-Item $out).Length
}

Write-Icon 180 $true
Write-Icon 192 $false
Write-Icon 512 $false
