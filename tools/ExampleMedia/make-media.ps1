# Draws the textures of the examples that Bolt's own rendering commands have into docs/help/media, for the code on the help pages; the
# examples that load one have a copy in their own media folder (a test compares them: copy a changed picture there too).
# (Run with Windows PowerShell 5.1 from any directory:
#   powershell -ExecutionPolicy Bypass -File tools/ExampleMedia/make-media.ps1
# ). The PNG files are committed; this script documents and reproduces them. Everything is computed here, nothing is
# downloaded. Every texture tiles: its patterns repeat a whole number of times across it.
#
# A normal map is made from a height function h(x, y) (0 low, 1 high): the surface's slope at each pixel gives the
# direction its normal leans, away from the uphill side. Bolt reads red as the lean towards the texture's right, green
# towards its top ("green up") and blue as away from the surface, each channel as (value - 128) / 127.
Add-Type -AssemblyName System.Drawing
$ErrorActionPreference = 'Stop'
$dir = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..\docs\help\media'))

function Clamp([double] $v) { [int][Math]::Max(0, [Math]::Min(255, [Math]::Round($v))) }

# Writes a size x size PNG whose pixel (x, y) is the colour the script block gives, as @(red, green, blue).
function Save-Picture([string] $name, [int] $size, [scriptblock] $colour) {
    $bmp = New-Object System.Drawing.Bitmap $size, $size, ([System.Drawing.Imaging.PixelFormat]::Format24bppRgb)
    for ($y = 0; $y -lt $size; $y++) {
        for ($x = 0; $x -lt $size; $x++) {
            $c = & $colour $x $y
            $bmp.SetPixel($x, $y, [System.Drawing.Color]::FromArgb((Clamp $c[0]), (Clamp $c[1]), (Clamp $c[2])))
        }
    }
    $bmp.Save((Join-Path $dir $name), [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
}

# Writes the normal map of the height function $height over a size x size tile; $depth is how deep the relief is
# (larger leans the normals further).
function Save-NormalMap([string] $name, [int] $size, [scriptblock] $height, [double] $depth) {
    Save-Picture $name $size {
        param($x, $y)
        # the slope by central differences, wrapping round the edges so the map tiles
        $dx = ((& $height (($x + 1) % $size) $y) - (& $height (($x + $size - 1) % $size) $y)) / 2 * $depth
        $dy = ((& $height $x (($y + 1) % $size)) - (& $height $x (($y + $size - 1) % $size))) / 2 * $depth
        # leaning away from uphill: right when the height falls to the right; up (towards row 0) when it rises downwards
        $nx = -$dx; $ny = $dy; $nz = 1.0
        $len = [Math]::Sqrt($nx * $nx + $ny * $ny + $nz * $nz)
        @((128 + 127 * $nx / $len), (128 + 127 * $ny / $len), (128 + 127 * $nz / $len))
    }.GetNewClosure()
}

# A whole number from 0 to 255 for a cell, the same every run (for the stones' shades).
function Cell-Shade([int] $cx, [int] $cy) { ($cx * 73 + $cy * 151 + $cx * $cy * 31 + 17) % 256 }

# checker.png, 64x64: a grey and white floor checker of 8x8 squares (mirror, monitor, shadows, effects).
Save-Picture 'checker.png' 64 {
    param($x, $y)
    if ((([int][Math]::Floor($x / 8)) + ([int][Math]::Floor($y / 8))) % 2 -eq 0) { @(220, 220, 215) } else { @(110, 115, 125) }
}

# sand.png, 64x64: a sandy lake bed with fine ripples (lake).
Save-Picture 'sand.png' 64 {
    param($x, $y)
    $w = 12 * [Math]::Sin(2 * [Math]::PI * ($x / 64 * 3 + [Math]::Sin(2 * [Math]::PI * $y / 64) * 0.3))
    $grain = (($x * 37 + $y * 91 + $x * $y * 13) % 17) - 8
    @((196 + $w + $grain), (170 + $w + $grain), (120 + $w / 2 + $grain))
}

# The stones' height: a 4x4 grid of cobbles, each a rounded dome, with grooves between them.
$stoneHeight = {
    param($x, $y)
    $fx = ($x % 32) / 32.0; $fy = ($y % 32) / 32.0
    [Math]::Pow([Math]::Sin([Math]::PI * $fx) * [Math]::Sin([Math]::PI * $fy), 0.6)
}

# stones.png, 128x128: the cobbles' colour, each a slightly different grey-brown, darker in the grooves (bumps).
Save-Picture 'stones.png' 128 {
    param($x, $y)
    $h = & $stoneHeight $x $y
    $s = (Cell-Shade ([int][Math]::Floor($x / 32)) ([int][Math]::Floor($y / 32))) / 255.0
    $base = 0.35 + 0.65 * $h
    @(((150 + 40 * $s) * $base), ((135 + 30 * $s) * $base), ((115 + 20 * $s) * $base))
}.GetNewClosure()

# stones-normal.png, 128x128: the normal map of the same cobbles (bumps).
Save-NormalMap 'stones-normal.png' 128 $stoneHeight 8

# ripples-normal.png, 128x128: the normal map of small crossing waves (lake). Its red and green are centred on 128 as
# a distortion texture's are, so the lake uses the same picture to bend what is seen through and in the water.
$rippleHeight = {
    param($x, $y)
    $u = 2 * [Math]::PI * $x / 128; $v = 2 * [Math]::PI * $y / 128
    0.5 + 0.12 * [Math]::Sin(3 * $u + 2 * $v) + 0.1 * [Math]::Sin(5 * $v - 2 * $u + 2) + 0.07 * [Math]::Sin(7 * $u - 3 * $v + 1) +
        0.05 * [Math]::Sin(11 * $u + 6 * $v + 4) + 0.04 * [Math]::Sin(4 * $u + 13 * $v + 3)
}
Save-NormalMap 'ripples-normal.png' 128 $rippleHeight 6

# panel.png, 96x96 with alpha, for Tutorial 8 (samples/blitz/tutorials/08-your-own-theme/media/meadow): a cream panel
# with a dark green frame and round corners, drawn as a theme's 9-slice (`panel.image = panel.png 32`): the 32 pixels at
# each edge keep their size and the middle stretches. Not used by the help pages, so it is written to the tutorial only.
$panelFile = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..\samples\blitz\tutorials\08-your-own-theme\media\meadow\panel.png'))
$panel = New-Object System.Drawing.Bitmap 96, 96, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
function Mix($a, $b, [double] $t) { $t = [Math]::Max(0, [Math]::Min(1, $t)); @(($a[0] + ($b[0] - $a[0]) * $t), ($a[1] + ($b[1] - $a[1]) * $t), ($a[2] + ($b[2] - $a[2]) * $t)) }
for ($y = 0; $y -lt 96; $y++) {
    for ($x = 0; $x -lt 96; $x++) {
        # how far the pixel's middle is inside the rounded square (corner radius 24): negative outside
        $px = $x + 0.5; $py = $y + 0.5
        $qx = [Math]::Max(0, [Math]::Abs($px - 48) - 24); $qy = [Math]::Max(0, [Math]::Abs($py - 48) - 24)
        $inside = 24 - [Math]::Sqrt($qx * $qx + $qy * $qy)
        $alpha = Clamp (255 * ($inside + 0.5))
        $cream = @((243 - $py / 12), (234 - $py / 12), (210 - $py / 10))   # a shade darker at the bottom
        # the frame (5 pixels), a light line (2 pixels), then cream, each edge softened over a pixel
        $c = Mix (Mix @(47, 93, 58) @(255, 250, 238) ($inside - 4.5)) $cream ($inside - 6.5)
        $panel.SetPixel($x, $y, [System.Drawing.Color]::FromArgb($alpha, (Clamp $c[0]), (Clamp $c[1]), (Clamp $c[2])))
    }
}
[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($panelFile)) | Out-Null
$panel.Save($panelFile, [System.Drawing.Imaging.ImageFormat]::Png)
$panel.Dispose()
