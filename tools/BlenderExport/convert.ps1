<#
.SYNOPSIS
Converts the island demo's downloaded assets into samples/blitz/island/media (models, textures, sounds, sky).

.DESCRIPTION
1. Unpacks each downloaded archive in the source folder into its own folder, source/unpacked/<name>.
2. Runs Blender headless (factory settings, no scripts from .blend files) with island_assets.py, which writes
   the models (*.b3d) and the generated gold textures, and takes the boat's texture out of its .blend.
3. Scales and converts the textures with ffmpeg (longest side 1024 or less; normal maps end in _n); cut-out
   (foliage) textures get black colour where their alpha is under one half, so Blitz3D's masked flag works on them.
   Every file goes into the folder of its work, media/<work> (island-folders.json); AUTHOR.txt and LICENSE.txt there stay.
4. Converts the sky faces and the sounds (OGG; the brook is made into a seamless loop with a crossfade).
Blender and ffmpeg are not part of the repository: Blender's path is a parameter; ffmpeg and 7-Zip must be
installed. Nothing in the source folder is run.

.PARAMETER Blender
blender.exe of Blender 5.x.

.PARAMETER Fixtures
Only export the exporter's test files (tests/Bolt.Tests/Scene/Loading/Exported) and stop.

.PARAMETER Preview
A folder for a picture of each model as Blender sees it (for checking by eye).

.EXAMPLE
pwsh tools/BlenderExport/convert.ps1 -Blender C:\tools\blender-5.3.0-windows-x64\blender.exe
#>
param(
    [string]$Blender = "$env:LOCALAPPDATA\Bolt\tools\blender-5.3.0-windows-x64\blender.exe",
    [string]$SevenZip = "C:\Program Files\7-Zip\7z.exe",
    [string]$Source = (Join-Path $PSScriptRoot "..\..\samples\blitz\island\source"),
    [string]$Media = (Join-Path $PSScriptRoot "..\..\samples\blitz\island\media"),
    [string]$Preview = "",
    [switch]$Fixtures
)
$ErrorActionPreference = "Stop"
$Source = [IO.Path]::GetFullPath($Source)
$Media = [IO.Path]::GetFullPath($Media)

function Invoke-Blender([string[]]$arguments) {
    & $Blender --background --factory-startup --disable-autoexec @arguments
    if ($LASTEXITCODE -ne 0) { throw "Blender failed ($LASTEXITCODE)" }
}

if ($Fixtures) {
    $out = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot "..\..\tests\Bolt.Tests\Scene\Loading\Exported"))
    Invoke-Blender @("--python", (Join-Path $PSScriptRoot "test_fixtures.py"), "--", $out)
    return
}

# ---------------------------------------------------------------- 1. unpack

$archives = [ordered]@{
    "clouds1.zip" = "clouds1"; "dry_log_0.7z" = "dry_log"; "kenney_pirate-kit_2.1.zip" = "pirate_kit"
    "PACK V3_0.7z" = "palm_v3"; "palm_tree_v2_lowpolyedition.zip" = "palm_v2_low"; "rock.zip" = "rock"
    "stream-waterfall.zip" = "stream"; "tiny weeds.7z" = "tiny_weeds"; "tropical plant.7z" = "tropical_plant"
    "tropical shrubs.7z" = "tropical_shrubs"; "wooden-floor.zip" = "wooden_floor"
}
$unpacked = Join-Path $Source "unpacked"
foreach ($name in $archives.Keys) {
    $folder = Join-Path $unpacked $archives[$name]
    if ((Test-Path $folder) -and (Get-ChildItem $folder | Select-Object -First 1)) { continue }
    if (-not (Test-Path (Join-Path $Source $name))) { throw "$name is not in $Source (see docs/reports/m5-island-assets.md)" }
    New-Item -ItemType Directory -Force $folder | Out-Null
    & $SevenZip x -y -bso0 -bsp0 "-o$folder" (Join-Path $Source $name)
    if ($LASTEXITCODE -ne 0) { throw "7-Zip could not unpack $name" }
}

# ---------------------------------------------------------------- 2. models

# The folder of each file's work. Nothing is emptied: the files this script writes are written over, and the folders of
# the textures that tools/IslandMedia/make_island_media.py draws are not in the list.
$folders = @{}
$list = Get-Content (Join-Path $PSScriptRoot "island-folders.json") -Raw | ConvertFrom-Json
foreach ($entry in $list.PSObject.Properties) {
    if ($entry.Name -eq "_comment") { continue }
    foreach ($file in $entry.Value) { $folders[$file] = $entry.Name }
}
function Get-Place([string]$file) {
    if (-not $folders[$file]) { throw "$file is not in island-folders.json" }
    $folder = Join-Path $Media $folders[$file]
    New-Item -ItemType Directory -Force $folder | Out-Null
    Join-Path $folder $file
}
$blenderArguments = @("--python", (Join-Path $PSScriptRoot "island_assets.py"), "--", $Source, $Media)
if ($Preview) { $blenderArguments += @("--preview", $Preview) }
Invoke-Blender $blenderArguments

# ---------------------------------------------------------------- 3. textures

function Invoke-Ffmpeg([string[]]$arguments) {
    & ffmpeg -v error -y @arguments
    if ($LASTEXITCODE -ne 0) { throw "ffmpeg failed: $arguments" }
}

# kind: colour (JPG), normal (JPG without chroma subsampling), cutout (PNG, black where alpha < 128), png, copy
$pictures = @(
    @("unpacked\palm_v3\diffuse.tga", "palm_v3.png", "cutout", "1024:1024"),
    @("unpacked\palm_v3\normal.tga", "palm_v3_n.jpg", "normal", "1024:1024"),
    @("unpacked\palm_v2_low\diffus512.tga", "palm_v2.png", "cutout", ""),
    @("unpacked\palm_v2_low\normal512.tga", "palm_v2_n.jpg", "normal", ""),
    @("unpacked\tropical_plant\diffuse.tga", "tropical_plant.png", "cutout", ""),
    @("unpacked\tropical_plant\normal.tga", "tropical_plant_n.jpg", "normal", ""),
    @("unpacked\tiny_weeds\01\diffuse.tga", "thistle.png", "cutout", ""),
    @("unpacked\tiny_weeds\01\normal.tga", "thistle_n.jpg", "normal", ""),
    @("unpacked\pirate_kit\Models\OBJ format\Textures\colormap.png", "pirate_colormap.png", "copy", ""),
    @("unpacked\dry_log\log_and_moss_diffuse.png", "log.jpg", "colour", ""),
    @("unpacked\dry_log\log_normal.png", "log_n.jpg", "normal", ""),
    @("barrel_diffuse_0.png", "barrel.jpg", "colour", ""),
    @("barrel_normal_0.png", "barrel_n.jpg", "normal", ""),
    @("unpacked\boat\woodplanksold.jpg", "boat_planks.jpg", "colour", "1024:1024"),
    @("unpacked\rock\rock\0.png", "rock_cliff.jpg", "colour", ""),
    @("unpacked\rock\rock\1.png", "rock_cliff_n.jpg", "normal", ""),
    @("unpacked\rock\rock\2.png", "rock_boulder.jpg", "colour", ""),
    @("unpacked\rock\rock\3.png", "rock_boulder_n.jpg", "normal", ""),
    @("unpacked\rock\rock\8.png", "rock_dark.jpg", "colour", ""),
    @("unpacked\rock\rock\9.png", "rock_dark_n.jpg", "normal", ""),
    @("PlainRocks_S.jpg", "plain_rocks.jpg", "colour", "1024:1024"),
    @("PlainRocks_N.jpg", "plain_rocks_n.jpg", "normal", "1024:1024"),
    @("Sand4_S.jpg", "sand.jpg", "colour", "1024:1024"),
    @("Sand4_N.jpg", "sand_n.jpg", "normal", "1024:1024"),
    @("GreenCalm_S.jpg", "green_calm.jpg", "colour", "1024:1024"),
    @("GreenCalm_N.jpg", "green_calm_n.jpg", "normal", "1024:1024"),
    @("SeaWaves_S.jpg", "sea_waves.jpg", "colour", "1024:1024"),
    @("SeaWaves_N.jpg", "sea_waves_n.jpg", "normal", "1024:1024"),
    @("HairyBark_S_0.jpg", "hairy_bark.jpg", "colour", "512:1024"),
    @("HairyBark_N_0.jpg", "hairy_bark_n.jpg", "normal", "512:1024"),
    @("unpacked\wooden_floor\wooden-floor\woodfloor_c.jpg", "wood_floor.jpg", "colour", "1024:1024"),
    @("unpacked\wooden_floor\wooden-floor\woodfloor_n.png", "wood_floor_n.jpg", "normal", "1024:1024"),
    @("caustics_0.png", "caustics.png", "copy", ""),
    @("noise512.png", "noise.png", "copy", ""),
    @("Bubble.png", "bubble.png", "copy", "")
)
foreach ($n in 1..5) {
    $pictures += , @("unpacked\tropical_shrubs\0$n\diffuse.tga", "shrub_$n.png", "cutout", "")
    $pictures += , @("unpacked\tropical_shrubs\0$n\normal.tga", "shrub_${n}_n.jpg", "normal", "")
}
foreach ($n in 2..5) {
    $pictures += , @("unpacked\tiny_weeds\0$n\diffuse.tga", "weed_$($n - 1).png", "cutout", "")
    $pictures += , @("unpacked\tiny_weeds\0$n\normal.tga", "weed_$($n - 1)_n.jpg", "normal", "")
}

$keyed = "geq=r='if(lt(alpha(X,Y),128),0,max(r(X,Y),1))':g='if(lt(alpha(X,Y),128),0,g(X,Y))':" +
         "b='if(lt(alpha(X,Y),128),0,b(X,Y))':a='alpha(X,Y)'"
foreach ($p in $pictures) {
    $in = Join-Path $Source $p[0]
    $out = Get-Place $p[1]
    $scale = if ($p[3]) { "scale=$($p[3]):flags=lanczos," } else { "" }
    switch ($p[2]) {
        "copy" { Copy-Item $in $out }
        "colour" { Invoke-Ffmpeg @("-i", $in, "-vf", "${scale}format=yuvj420p", "-q:v", "3", $out) }
        "normal" { Invoke-Ffmpeg @("-i", $in, "-vf", "${scale}format=yuvj444p", "-q:v", "2", $out) }
        "cutout" { Invoke-Ffmpeg @("-i", $in, "-vf", "${scale}format=rgba,$keyed", "-pix_fmt", "rgba", $out) }
    }
}

# ---------------------------------------------------------------- 4. sky

foreach ($face in "up", "down", "north", "south", "east", "west") {
    Invoke-Ffmpeg @("-i", (Join-Path $unpacked "clouds1\clouds1\clouds1_$face.bmp"), "-vf", "format=yuvj444p", "-q:v", "2",
        (Get-Place "clouds_$face.jpg"))
}

# ---------------------------------------------------------------- 5. sounds

Copy-Item (Join-Path $Source "dungeon_ambient_1_0.ogg") (Get-Place "cave_drips.ogg")   # loops as it is
Copy-Item (Join-Path $Source "wind-01_0.ogg") (Get-Place "wind.ogg")                   # loops as it is
# the brook: the recording's first 2 s crossfaded into its end, so the end runs into the start; mono for 3D sound
$loop = "[0:a]asplit[x][y];[x]atrim=start=2,asetpts=PTS-STARTPTS[a];[y]atrim=end=2,asetpts=PTS-STARTPTS[b];" +
        "[a][b]acrossfade=d=2:c1=qsin:c2=qsin,pan=mono|c0=0.5*c0+0.5*c1,aresample=44100"
Invoke-Ffmpeg @("-i", (Join-Path $unpacked "stream\stream-waterfall\stream1.ogg"), "-filter_complex", $loop,
    "-c:a", "libvorbis", "-q:a", "4", (Get-Place "brook.ogg"))
foreach ($n in 1..4) {
    Invoke-Ffmpeg @("-i", (Join-Path $Source "wave_0${n}_cc0-18363__jasinski__alkaibeach.flac"), "-ac", "1", "-ar", "44100",
        "-c:a", "libvorbis", "-q:a", "4", (Get-Place "wave_$n.ogg"))
}
foreach ($n in 1..2) {
    Invoke-Ffmpeg @("-i", (Join-Path $Source "bubbles-loop$n-amp.wav"), "-c:a", "libvorbis", "-q:a", "4",
        (Get-Place "bubbles_$n.ogg"))
}

# ---------------------------------------------------------------- sizes

$total = 0
foreach ($sub in $folders.Values | Sort-Object -Unique) {
    $files = Get-ChildItem (Join-Path $Media $sub) -File
    $bytes = ($files | Measure-Object Length -Sum).Sum
    $total += $bytes
    "{0,-16} {1,4} files {2,8:N0} KB" -f $sub, $files.Count, ($bytes / 1KB)
}
"total                       {0,8:N0} KB" -f ($total / 1KB)
