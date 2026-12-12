<#
.SYNOPSIS
Converts a list of downloaded sources into the media of the examples (samples/blitz/<example>/media/<work>/...).

.DESCRIPTION
A general form of convert.ps1: instead of the island's fixed assets it reads a list (examples-media.json) of items,
each a path under -Source and a path under -Media ("also": more places the same file goes to):
  effect   a sound to mono OGG (Vorbis, quality 4, 44.1 kHz)
  loop     a sound to stereo OGG, or mono with "mono": true (a sound that is placed in 3D)
  music    a sound to stereo OGG, cut to "seconds" at most (the end fades out over 2 s when it is cut)
  texture  a picture to JPG (4:2:0, quality 3), or to PNG when it has "png": true; the longest side is scaled down
           to 1024 at most ("size": "w:h" scales to that size)
  model    a .blend, .fbx, .obj, .glb, .gltf or .dae to .b3d, in metres standing on y = 0, through Blender
           (models.py; a skinned model with "actions" is exported with its bones and keys by export_b3d_anim.py)
Blender and ffmpeg are not part of the repository: Blender's path is a parameter; ffmpeg must be on the PATH. Nothing
in the source folder is run, and nothing is unpacked here: unpack each download into its own folder first.

.PARAMETER Source
The folder the list's "in" paths are under.

.PARAMETER Media
The folder the list's "out" paths are under (default samples/blitz).

.PARAMETER List
The list (default examples-media.json beside this script).

.PARAMETER Blender
blender.exe of Blender 5.x.

.EXAMPLE
pwsh tools/BlenderExport/convert-list.ps1 -Source C:\scratch\media-dl
#>
param(
    [Parameter(Mandatory)][string]$Source,
    [string]$Media = "",
    [string]$List = "",
    [string]$Blender = "$env:LOCALAPPDATA\Bolt\tools\blender-5.3.0-windows-x64\blender.exe"
)
$ErrorActionPreference = "Stop"
$here = if ($PSScriptRoot) { $PSScriptRoot } else { Split-Path -Parent $MyInvocation.MyCommand.Path }
if (-not $Media) { $Media = Join-Path $here "..\..\samples\blitz" }
if (-not $List) { $List = Join-Path $here "examples-media.json" }
$Source = [IO.Path]::GetFullPath($Source)
$Media = [IO.Path]::GetFullPath($Media)
$List = [IO.Path]::GetFullPath($List)
$items = (Get-Content $List -Raw | ConvertFrom-Json).items

function Invoke-Ffmpeg([string[]]$arguments) {
    & ffmpeg -v error -y @arguments
    if ($LASTEXITCODE -ne 0) { throw "ffmpeg failed: $arguments" }
}

foreach ($item in $items) {
    if ($item.kind -eq "model") { continue }
    $in = Join-Path $Source $item.in
    $out = Join-Path $Media $item.out
    if (-not (Test-Path $in)) { throw "$($item.in) is not in $Source" }
    New-Item -ItemType Directory -Force (Split-Path $out) | Out-Null
    switch ($item.kind) {
        "effect" { Invoke-Ffmpeg @("-i", $in, "-vn", "-ac", "1", "-ar", "44100", "-c:a", "libvorbis", "-q:a", "4", $out) }
        "loop" {
            $channels = if ($item.mono) { "1" } else { "2" }
            Invoke-Ffmpeg @("-i", $in, "-vn", "-ac", $channels, "-ar", "44100", "-c:a", "libvorbis", "-q:a", "4", $out)
        }
        "music" {
            $cut = @()
            if ($item.seconds) {
                $length = [double](& ffprobe -v error -show_entries format=duration -of csv=p=0 $in)
                if ($length -gt $item.seconds) { $cut = @("-t", "$($item.seconds)", "-af", "afade=t=out:st=$($item.seconds - 2):d=2") }
            }
            Invoke-Ffmpeg (@("-i", $in, "-vn") + $cut + @("-ac", "2", "-ar", "44100", "-c:a", "libvorbis", "-q:a", "4", $out))
        }
        "texture" {
            $scale = if ($item.size) { "scale=$($item.size):flags=lanczos" }
                     else { "scale='min(1024,iw)':'min(1024,ih)':force_original_aspect_ratio=decrease:flags=lanczos" }
            if ($item.png) { Invoke-Ffmpeg @("-i", $in, "-vf", "$scale,format=rgb24", $out) }
            elseif ($out -like "*.png") { Invoke-Ffmpeg @("-i", $in, "-vf", "$scale,format=rgba", $out) }
            else { Invoke-Ffmpeg @("-i", $in, "-vf", "$scale,format=yuvj420p", "-q:v", "3", $out) }
        }
        default { throw "unknown kind $($item.kind)" }
    }
}

if ($items | Where-Object kind -eq "model") {
    & $Blender --background --factory-startup --disable-autoexec --python (Join-Path $here "models.py") -- $List $Source $Media
    if ($LASTEXITCODE -ne 0) { throw "Blender failed ($LASTEXITCODE)" }
}

foreach ($item in $items) {
    foreach ($copy in $item.also) {
        $to = Join-Path $Media $copy
        New-Item -ItemType Directory -Force (Split-Path $to) | Out-Null
        Copy-Item (Join-Path $Media $item.out) $to
    }
}

$total = 0
foreach ($item in $items) {
    $total += (Get-Item (Join-Path $Media $item.out)).Length
}
"{0} files, {1:N0} KB" -f $items.Count, ($total / 1KB)
